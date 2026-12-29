using KuaforRandevu.Models;
using KuaforRandevu.Services;
using static KuaforRandevu.Tests.TestDatabase;

namespace KuaforRandevu.Tests;

/// <summary>Randevu ekranındaki yedi günlük boş saat tablosu ve "Fark etmez" seçeneğinin bulduğu çalışan.</summary>
public class ScheduleTests
{
    private static readonly DateOnly Monday = DateOnly.FromDateTime(DefaultNow);

    [Fact]
    public async Task Hafta_yedi_gunu_kendi_durumuyla_verir()
    {
        await using var database = await CreateAsync();
        Assert.True((await database.Booking(TestUser.Customer(CustomerA)).BookAsync(Request(Ayse, At(Tuesday, 10), Color))).Succeeded); // 10:00–11:30

        var week = await database.Schedule().GetWeekAsync(Ayse, Monday, 30);

        Assert.Equal(Enumerable.Range(0, 7).Select(Monday.AddDays), week.Select(day => day.Date));
        Assert.Equal(20, week[0].Free.Count());

        // Dolu aralık yalnızca kendi gününde kapanır; bitişte başlayan saat boştur.
        Assert.Equal(["09:00", "09:30", "11:30", "12:00"], week[1].Free.Take(4).Select(slot => SalonFormat.Clock(slot.Start)));
        Assert.Equal(20, week[2].Free.Count());

        var sunday = week.Single(day => day.Date.DayOfWeek == DayOfWeek.Sunday);
        Assert.False(sunday.Works);
        Assert.Empty(sunday.Free);
        Assert.Equal("İzinli", sunday.EmptyText);
    }

    [Fact]
    public async Task Randevu_yalnizca_o_calisanin_saatini_kapatir()
    {
        await using var database = await CreateAsync();
        Assert.True((await database.Booking(TestUser.Customer(CustomerA)).BookAsync(Request(Ayse, At(Tuesday, 10), Cut))).Succeeded);

        var other = await database.Schedule().GetWeekAsync(Mehmet, Tuesday, 30);

        Assert.Contains(other[0].Free, slot => slot.Start == new TimeOnly(10, 0));
    }

    [Theory]
    [InlineData(18, 45, "Saatler geçti")]
    [InlineData(8, 0, "Dolu")]
    public async Task Bos_saat_kalmayan_gunun_nedeni_yazilir(int hour, int minute, string expected)
    {
        await using var database = await CreateAsync();
        var admin = database.Admin(TestUser.Admin());
        if (expected == "Dolu")
            Assert.True((await admin.AddBusySlotAsync(Ayse, new BusySlotForm { Date = Tuesday, Start = new(9, 0), End = new(19, 0) })).Succeeded);

        database.Clock.Now = At(Tuesday, hour, minute);
        var today = (await database.Schedule().GetWeekAsync(Ayse, Tuesday, 30))[0];

        Assert.Empty(today.Free);
        Assert.Equal(expected, today.EmptyText);
    }

    [Fact]
    public async Task Fark_etmez_en_erken_bosu_olan_calisani_bulur()
    {
        await using var database = await CreateAsync();
        async Task<int?> EarliestAsync(int[] employeeIds, int minutes) => ScheduleService.FindEarliestEmployee(
            employeeIds, await database.Schedule().GetDaysAsync(employeeIds, Monday, ScheduleService.DaysPerWeek, minutes));

        // Ayşe 09:00'da, Mehmet 10:00'da başlar.
        Assert.Equal(Ayse, await EarliestAsync([Mehmet, Ayse], 30));

        var closed = await database.Admin(TestUser.Admin())
            .AddBusySlotAsync(Ayse, new BusySlotForm { Date = Monday, Start = new(9, 0), End = new(12, 0) });
        Assert.True(closed.Succeeded, closed.Message);
        Assert.Equal(Mehmet, await EarliestAsync([Ayse, Mehmet], 30));

        // Mehmet'in en uzun aralığı 5 saattir; daha uzun iş hiçbir gün sığmaz.
        Assert.Null(await EarliestAsync([Mehmet], 330));
    }

    [Fact]
    public async Task Birden_cok_calisanin_gunleri_tek_tek_okunanla_aynidir()
    {
        await using var database = await CreateAsync();
        Assert.True((await database.Booking(TestUser.Customer(CustomerA)).BookAsync(Request(Ayse, At(Tuesday, 10), Color))).Succeeded);

        var together = await database.Schedule().GetDaysAsync([Ayse, Mehmet], Monday, 7, 30);

        foreach (var id in new[] { Ayse, Mehmet })
        {
            var alone = await database.Schedule().GetWeekAsync(id, Monday, 30);
            Assert.Equal(alone.SelectMany(day => day.Slots), together[id].SelectMany(day => day.Slots));
        }
    }

    [Fact]
    public async Task Ilk_bos_saat_gecmis_ve_dolu_saatleri_atlar()
    {
        await using var database = await CreateAsync();
        Assert.True((await database.Booking(TestUser.Customer(CustomerA)).BookAsync(Request(Ayse, At(Tuesday, 14), Cut))).Succeeded); // 14:00–14:30
        database.Clock.Now = At(Tuesday, 13, 40);

        Assert.Equal(At(Tuesday, 14, 30), ScheduleService.FirstFree(await database.Schedule().GetWeekAsync(Ayse, Tuesday, 30)));
        Assert.Null(ScheduleService.FirstFree([]));
    }

    [Theory]
    [InlineData(9, 0, 0)]
    [InlineData(18, 29, 0)]
    [InlineData(18, 30, 1)]
    [InlineData(23, 59, 1)]
    public void Son_baslangic_gecince_ilk_gun_yarindir(int hour, int minute, int daysAhead) =>
        Assert.Equal(Tuesday.AddDays(daysAhead), AvailabilityService.FirstDay(At(Tuesday, hour, minute)));

    [Theory]
    [InlineData("5551112233", "0555 111 22 33")]
    [InlineData("", "")]
    public void Telefon_okunur_bicimde_yazilir(string digits, string expected) =>
        Assert.Equal(expected, SalonFormat.Phone(digits));

    [Theory]
    [InlineData(0, "bugün 14:30", "Bugün")]
    [InlineData(1, "yarın 14:30", "Yarın")]
    [InlineData(6, "Pazar 14:30", "27 Aralık Pazar")]
    [InlineData(7, "28 Aralık 14:30", "28 Aralık Pazartesi")]
    public void Yakin_gun_adiyla_uzak_gun_tarihiyle_yazilir(int daysAhead, string soon, string day)
    {
        var date = new DateOnly(2026, 12, 21).AddDays(daysAhead); // 21 Aralık Pazartesi
        Assert.Equal(soon, SalonFormat.Soon(date.ToDateTime(new TimeOnly(14, 30)), new DateOnly(2026, 12, 21)));
        Assert.Equal(day, SalonFormat.RelativeDay(date, new DateOnly(2026, 12, 21)));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("  saç ", true)]
    [InlineData("SAC BAKIMI", true)]
    [InlineData("bakim", true)]
    [InlineData("SAÇ BAKIMI", true)]
    [InlineData("sakal", false)]
    public void Arama_buyuk_kucuk_harfe_ve_turkce_karaktere_takilmaz(string query, bool found) =>
        Assert.Equal(found, SalonFormat.Matches("Saç Bakımı", query));
}
