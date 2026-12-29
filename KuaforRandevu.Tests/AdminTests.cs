using System.Globalization;
using KuaforRandevu.Components.Shared;
using KuaforRandevu.Data;
using KuaforRandevu.Models;
using KuaforRandevu.Services;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using static KuaforRandevu.Tests.TestDatabase;

namespace KuaforRandevu.Tests;

public class AdminTests
{
    [Fact]
    public async Task Fiyat_degisikligi_mevcut_randevuyu_etkilemez()
    {
        await using var database = await CreateAsync();
        var booked = await database.Booking(TestUser.Customer(CustomerA)).BookAsync(Request(Ayse, At(Tuesday, 10), Cut));
        var admin = database.Admin(TestUser.Admin());

        var result = await admin.SaveServiceAsync(new ServiceForm
        {
            Id = Cut, Name = "Saç Kesimi", Category = "Saç", DurationMinutes = 45, Price = 520m, IsActive = true
        });

        Assert.True(result.Succeeded, result.Message);
        var record = await database.GetAppointmentAsync(booked.Code!);
        Assert.Equal(450m, record.TotalPrice);
        Assert.Equal(30, record.TotalMinutes);
        Assert.Equal(450m, record.Lines.Single().Price);
        Assert.Contains(await admin.GetServicesAsync(), item => item.Id == Cut && item.Price == 520m && item.DurationMinutes == 45);
    }

    [Fact]
    public async Task Hizmet_formu_dogrulanir_ve_ad_benzersiz_olmali()
    {
        await using var database = await CreateAsync();
        var admin = database.Admin(TestUser.Admin());

        Assert.Equal(OperationStatus.Rejected, (await admin.SaveServiceAsync(new ServiceForm { Name = "saç kesimi", Category = "Saç", DurationMinutes = 30, Price = 100m })).Status);
        Assert.Equal(OperationStatus.Rejected, (await admin.SaveServiceAsync(new ServiceForm { Name = "Kısa İş", Category = "Saç", DurationMinutes = 20, Price = 100m })).Status);
        Assert.Equal(OperationStatus.Rejected, (await admin.SaveServiceAsync(new ServiceForm { Name = "Ücretsiz", Category = "Saç", DurationMinutes = 30, Price = 0m })).Status);
        Assert.Equal(OperationStatus.Rejected, (await admin.SaveServiceAsync(new ServiceForm { Name = "Bilinmeyen", Category = "Diğer", DurationMinutes = 30, Price = 100m })).Status);

        var created = await admin.SaveServiceAsync(new ServiceForm { Name = "Keratin Bakımı", Category = "Bakım", DurationMinutes = 120, Price = 2200m });
        Assert.True(created.Succeeded, created.Message);
        Assert.Equal(4, (await admin.GetServicesAsync()).Count);
    }

    [Fact]
    public async Task Pasif_hizmet_musteri_katalogunda_gorunmez()
    {
        await using var database = await CreateAsync();
        var admin = database.Admin(TestUser.Admin());
        var catalog = new CatalogService(database.Factory);

        await admin.SetServiceActiveAsync(Color, false);

        Assert.DoesNotContain(await catalog.GetActiveServicesAsync(), item => item.Id == Color);
        Assert.DoesNotContain(Color, (await catalog.GetEmployeesAsync()).Single(item => item.Id == Ayse).ServiceIds);
    }

    [Fact]
    public async Task Calisan_hizmetleri_guncellenince_uygunluk_degisir()
    {
        await using var database = await CreateAsync();
        var admin = database.Admin(TestUser.Admin());
        var booking = database.Booking(TestUser.Customer(CustomerA));

        Assert.Equal(BookingOutcome.EmployeeNotEligible, (await booking.BookAsync(Request(Ayse, At(Tuesday, 10), Beard))).Outcome);
        Assert.True((await admin.SaveSkillsAsync(Ayse, [Cut, Color, Beard])).Succeeded);
        Assert.True((await booking.BookAsync(Request(Ayse, At(Tuesday, 10), Beard))).Succeeded);
    }

    [Fact]
    public async Task Kapali_saat_aktif_randevuyla_cakisamaz()
    {
        await using var database = await CreateAsync();
        var customer = TestUser.Customer(CustomerA);
        var admin = database.Admin(TestUser.Admin());
        var booked = await database.Booking(customer).BookAsync(Request(Ayse, At(Tuesday, 10), Color)); // 10:00–11:30

        var overlapping = await admin.AddBusySlotAsync(Ayse, new BusySlotForm { Date = Tuesday, Start = new(11, 0), End = new(12, 0) });
        Assert.Equal(OperationStatus.Rejected, overlapping.Status);

        var free = await admin.AddBusySlotAsync(Ayse, new BusySlotForm { Date = Tuesday, Start = new(11, 30), End = new(12, 30), Reason = "Toplantı" });
        Assert.True(free.Succeeded, free.Message);
        Assert.Equal(OperationStatus.Rejected, (await admin.AddBusySlotAsync(Ayse, new BusySlotForm { Date = Tuesday, Start = new(12, 0), End = new(13, 0) })).Status);

        // Kapalı saat müşterinin takviminde çıkmaz ve randevu alınamaz.
        var week = await database.Schedule().GetWeekAsync(Ayse, Tuesday, 30);
        Assert.DoesNotContain(week[0].Free, slot => slot.Start == new TimeOnly(12, 0));
        Assert.Equal(BookingOutcome.SlotUnavailable, (await database.Booking(customer).BookAsync(Request(Ayse, At(Tuesday, 12), Cut))).Outcome);

        // İptal edilen randevunun saati kapatılabilir.
        await database.Customers(customer).CancelAsync(booked.Code!);
        Assert.True((await admin.AddBusySlotAsync(Ayse, new BusySlotForm { Date = Tuesday, Start = new(10, 0), End = new(11, 0) })).Succeeded);

        // Geçmiş zaman ve ters aralık kapatılamaz.
        Assert.Equal(OperationStatus.Rejected, (await admin.AddBusySlotAsync(Ayse, new BusySlotForm { Date = new DateOnly(2027, 1, 3), Start = new(10, 0), End = new(11, 0) })).Status);
        Assert.Equal(OperationStatus.Rejected, (await admin.AddBusySlotAsync(Ayse, new BusySlotForm { Date = Tuesday, Start = new(15, 0), End = new(14, 0) })).Status);
    }

    [Theory]
    [InlineData("450", "450 ₺")]
    [InlineData("250.0", "250 ₺")]
    [InlineData("1400", "1.400 ₺")]
    [InlineData("249.5", "249,50 ₺")]
    [InlineData("1249.05", "1.249,05 ₺")]
    public void Ucret_kurusu_gizlemeden_gosterilir(string price, string expected) =>
        Assert.Equal(expected, SalonFormat.Money(decimal.Parse(price, CultureInfo.InvariantCulture)));

    [Fact]
    public async Task Yonetici_kaydi_ayni_anda_alinan_randevuyla_carpismaz()
    {
        await using var database = await CreateAsync();
        var admin = database.Admin(TestUser.Admin());
        var booking = database.Booking(TestUser.Customer(CustomerA));

        for (var hour = 9; hour < 19; hour++)
        {
            var start = At(Tuesday, hour);
            var closed = new BusySlot { EmployeeId = Ayse, StartAt = start.AddDays(1), EndAt = start.AddDays(1).AddHours(1), Reason = "Toplantı" };
            await using (var db = database.Factory.CreateDbContext())
            {
                db.BusySlots.Add(closed);
                await db.SaveChangesAsync();
            }

            var booked = Task.Run(() => booking.BookAsync(Request(Ayse, start, Cut)));
            var skills = Task.Run(() => admin.SaveSkillsAsync(Ayse, [Cut, Color]));
            var reopened = Task.Run(() => admin.DeleteBusySlotAsync(Ayse, closed.Id));

            Assert.True((await booked).Succeeded);
            Assert.True((await skills).Succeeded);
            Assert.True((await reopened).Succeeded);
        }
    }

    [Fact]
    public async Task Calisma_saatleri_salon_saatleri_icinde_ve_tutarli_olmali()
    {
        await using var database = await CreateAsync();
        var admin = database.Admin(TestUser.Admin());

        static List<WorkingDayForm> Week(Action<WorkingDayForm> changeTuesday)
        {
            var days = AdminSalonService.WeekDays.Select(day => new WorkingDayForm { Day = day, Works = day != DayOfWeek.Sunday }).ToList();
            changeTuesday(days.Single(day => day.Day == DayOfWeek.Tuesday));
            return days;
        }

        Assert.Equal(OperationStatus.Rejected, (await admin.SaveWorkingHoursAsync(Ayse, Week(day => day.Start = new(8, 0)))).Status);
        Assert.Equal(OperationStatus.Rejected, (await admin.SaveWorkingHoursAsync(Ayse, Week(day => day.End = new(19, 30)))).Status);
        var reversed = await admin.SaveWorkingHoursAsync(Ayse, Week(day => { day.Start = new(12, 0); day.End = new(11, 0); }));
        Assert.Equal(OperationStatus.Rejected, reversed.Status);
        Assert.Equal("Salı: Bitiş, başlangıçtan sonra olmalı.", reversed.Message);
        Assert.Equal(OperationStatus.Rejected, (await admin.SaveWorkingHoursAsync(Ayse, Week(day => day.Start = new(9, 15)))).Status);
        Assert.Equal(OperationStatus.Rejected, (await admin.SaveWorkingHoursAsync(Ayse, Week(day =>
        {
            day.HasBreak = true;
            day.BreakStart = new(18, 0);
            day.BreakEnd = new(20, 0);
        }))).Status);

        // Salı 12:00–13:00 molalı, Pazar izinli.
        var saved = await admin.SaveWorkingHoursAsync(Ayse, Week(day =>
        {
            day.HasBreak = true;
            day.BreakStart = new(12, 0);
            day.BreakEnd = new(13, 0);
        }));
        Assert.True(saved.Succeeded, saved.Message);

        var booking = database.Booking(TestUser.Customer(CustomerA));
        Assert.Equal(BookingOutcome.SlotUnavailable, (await booking.BookAsync(Request(Ayse, At(Tuesday, 12), Cut))).Outcome);
        Assert.True((await booking.BookAsync(Request(Ayse, At(Tuesday, 13), Cut))).Succeeded);
        var week = await database.Schedule().GetWeekAsync(Ayse, Tuesday, 30);
        Assert.False(week.Single(day => day.Date.DayOfWeek == DayOfWeek.Sunday).Works);

        var detail = await admin.GetEmployeeAsync(Ayse);
        var tuesday = detail!.WorkingDays.Single(day => day.Day == DayOfWeek.Tuesday);
        Assert.True(tuesday.HasBreak);
        Assert.Equal(new TimeOnly(12, 0), tuesday.BreakStart);
        Assert.Equal(new TimeOnly(13, 0), tuesday.BreakEnd);
    }

    [Theory]
    [InlineData("12:00", "11:00", null, null, nameof(WorkingDayForm.End))]
    [InlineData("08:00", "17:00", null, null, nameof(WorkingDayForm.Start))]
    [InlineData("09:00", "19:30", null, null, nameof(WorkingDayForm.End))]
    [InlineData("09:15", "17:00", null, null, nameof(WorkingDayForm.Start))]
    [InlineData("10:00", "17:00", "10:00", "11:00", nameof(WorkingDayForm.BreakStart))]
    [InlineData("10:00", "17:00", "13:00", "12:30", nameof(WorkingDayForm.BreakEnd))]
    [InlineData("10:00", "17:00", "16:00", "17:00", nameof(WorkingDayForm.BreakEnd))]
    public void Calisma_saati_hatasi_yalnizca_ilgili_alanda_gosterilir(string start, string end, string? breakStart, string? breakEnd, string invalidField)
    {
        var day = new WorkingDayForm { Day = DayOfWeek.Wednesday, Works = true, Start = Time(start), End = Time(end) };
        if (breakStart is not null && breakEnd is not null)
        {
            day.HasBreak = true;
            day.BreakStart = Time(breakStart);
            day.BreakEnd = Time(breakEnd);
        }

        // Ekrandaki DataAnnotationsValidator bileşeninin açtığı doğrulama.
        var form = new EditContext(new List<WorkingDayForm> { day });
        using var validation = form.EnableDataAnnotationsValidation(new ServiceCollection().BuildServiceProvider());

        Assert.False(form.ValidateFields(day, WorkingDayForm.TimeFields));
        Assert.Equal([invalidField], WorkingDayForm.TimeFields.Where(name => form.GetValidationMessages(new FieldIdentifier(day, name)).Any()));

        // İzinli günün saatleri denetlenmez; görünen hata da kalkar.
        day.Works = false;
        form.RefreshErrors(day, WorkingDayForm.TimeFields);
        Assert.Empty(form.GetValidationMessages());
    }

    [Fact]
    public void Kapali_saat_formunda_ters_aralik_bitis_alaninda_gosterilir()
    {
        var slot = new BusySlotForm { Date = Tuesday, Start = new(15, 0), End = new(14, 0) };
        var form = new EditContext(slot);
        using var validation = form.EnableDataAnnotationsValidation(new ServiceCollection().BuildServiceProvider());

        Assert.False(form.Validate());
        Assert.Equal(["Bitiş, başlangıçtan sonra olmalı."], form.GetValidationMessages(() => slot.End));

        slot.Start = new(13, 0);
        form.RefreshErrors(slot, [nameof(BusySlotForm.End)]);
        Assert.Empty(form.GetValidationMessages());
    }

    private static TimeOnly Time(string text) => TimeOnly.ParseExact(text, "HH:mm", CultureInfo.InvariantCulture);
}
