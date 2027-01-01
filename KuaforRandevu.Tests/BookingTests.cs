using KuaforRandevu.Data;
using KuaforRandevu.Models;
using KuaforRandevu.Services;
using Microsoft.EntityFrameworkCore;
using static KuaforRandevu.Tests.TestDatabase;

namespace KuaforRandevu.Tests;

public class BookingTests
{
    [Fact]
    public async Task Gecerli_randevu_benzersiz_kod_ve_onay_anindaki_sure_ucretle_kaydedilir()
    {
        await using var database = await CreateAsync();
        var booking = database.Booking(TestUser.Customer(CustomerA));

        var result = await booking.BookAsync(Request(Ayse, At(Tuesday, 10), Cut, Color));

        Assert.True(result.Succeeded, result.Message);
        Assert.Matches("^KFR-[A-Z2-9]{6}$", result.Code);
        var saved = await database.GetAppointmentAsync(result.Code!);
        Assert.Equal(CustomerA, saved.CustomerId);
        Assert.Equal(AppointmentStatus.Active, saved.Status);
        Assert.Equal(At(Tuesday, 10), saved.StartAt);
        Assert.Equal(At(Tuesday, 12), saved.EndAt);
        Assert.Equal(120, saved.TotalMinutes);
        Assert.Equal(1850m, saved.TotalPrice);
        var lines = saved.Lines.OrderBy(line => line.Id).ToList();
        Assert.Equal(["Saç Kesimi", "Saç Boyama"], lines.Select(line => line.ServiceName));
        Assert.Equal([30, 90], lines.Select(line => line.DurationMinutes));
        Assert.Equal([450m, 1400m], lines.Select(line => line.Price));
    }

    [Fact]
    public async Task Mevcut_10_00_11_30_randevusu_varken_11_00_reddedilir_11_30_kabul_edilir()
    {
        await using var database = await CreateAsync();
        var customerA = database.Booking(TestUser.Customer(CustomerA));
        var customerB = database.Booking(TestUser.Customer(CustomerB));

        var first = await customerA.BookAsync(Request(Ayse, At(Tuesday, 10), Color)); // 10:00–11:30
        var overlapping = await customerB.BookAsync(Request(Ayse, At(Tuesday, 11), Cut));
        var adjacent = await customerB.BookAsync(Request(Ayse, At(Tuesday, 11, 30), Cut));

        Assert.True(first.Succeeded, first.Message);
        Assert.Equal(BookingOutcome.SlotUnavailable, overlapping.Outcome);
        Assert.True(adjacent.Succeeded, adjacent.Message);
    }

    [Fact]
    public async Task Ayni_musteri_ayni_saatte_baska_calisandan_da_randevu_alamaz()
    {
        await using var database = await CreateAsync();
        var customer = database.Booking(TestUser.Customer(CustomerA));

        var first = await customer.BookAsync(Request(Ayse, At(Tuesday, 10), Color)); // 10:00–11:30
        var overlapping = await customer.BookAsync(Request(Mehmet, At(Tuesday, 11), Beard));
        var other = await database.Booking(TestUser.Customer(CustomerB)).BookAsync(Request(Mehmet, At(Tuesday, 11), Beard));
        var adjacent = await customer.BookAsync(Request(Mehmet, At(Tuesday, 11, 30), Beard));

        Assert.True(first.Succeeded, first.Message);
        Assert.Equal(BookingOutcome.CustomerConflict, overlapping.Outcome);
        Assert.Contains("10:00–11:30 arasında Ayşe Yılmaz", overlapping.Message);
        Assert.True(other.Succeeded, other.Message);
        Assert.True(adjacent.Succeeded, adjacent.Message);
    }

    [Fact]
    public async Task Iptal_edilen_randevu_musterinin_ayni_saatini_engellemez()
    {
        await using var database = await CreateAsync();
        var user = TestUser.Customer(CustomerA);
        var first = await database.Booking(user).BookAsync(Request(Ayse, At(Tuesday, 10), Cut));
        await using (var db = database.Factory.CreateDbContext())
            await db.Appointments.Where(item => item.Code == first.Code)
                .ExecuteUpdateAsync(set => set.SetProperty(item => item.Status, AppointmentStatus.Cancelled));

        var second = await database.Booking(user).BookAsync(Request(Mehmet, At(Tuesday, 10), Beard));

        Assert.True(second.Succeeded, second.Message);
    }

    [Fact]
    public async Task Ayni_musterinin_iki_oturumundan_ayni_saate_yalnizca_biri_kaydedilir()
    {
        await using var database = await CreateAsync();

        for (var hour = 14; hour < 18; hour++)
        {
            var start = At(Tuesday, hour);
            var results = await Task.WhenAll(
                Task.Run(() => database.Booking(TestUser.Customer(CustomerA)).BookAsync(Request(Ayse, start, Cut))),
                Task.Run(() => database.Booking(TestUser.Customer(CustomerA)).BookAsync(Request(Mehmet, start, Beard))));

            Assert.Single(results, result => result.Succeeded);
        }
    }

    [Fact]
    public async Task Bir_yildan_sonrasina_randevu_alinamaz()
    {
        await using var database = await CreateAsync();
        var booking = database.Booking(TestUser.Customer(CustomerA));
        var lastDay = AvailabilityService.LastDay(DateOnly.FromDateTime(DefaultNow));

        var last = await booking.BookAsync(Request(Mehmet, At(lastDay, 10), Beard));
        var tooFar = await booking.BookAsync(Request(Mehmet, At(lastDay.AddDays(1), 10), Beard));

        Assert.True(last.Succeeded, last.Message);
        Assert.Equal(BookingOutcome.SlotUnavailable, tooFar.Outcome);
        Assert.Contains("bir yıl", tooFar.Message);
    }

    [Theory]
    [InlineData("Deniz Tunç", "DENIZ@GMAIL.COM", true)]
    [InlineData("Işıl Çağrı-Öz", "Isil@Hotmail.com", true)]
    [InlineData("12345", "deniz@gmail.com", false)]
    [InlineData("!!!", "deniz@gmail.com", false)]
    [InlineData("Deniz Tunç", "deniz@gmail.com.tr", false)]
    public void Ad_ve_eposta_kurallari_turkce_kulturde_de_dogru_calisir(string name, string email, bool valid)
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new("tr-TR");
            var errors = BookingService.Validate(new CustomerInfo { FullName = name, Email = email, Phone = "5551112233" });
            Assert.Equal(valid, errors.Count == 0);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public async Task Ayni_saate_eszamanli_iki_onaydan_yalnizca_biri_basarili_olur()
    {
        await using var database = await CreateAsync();

        for (var hour = 10; hour < 15; hour++)
        {
            // İki ayrı oturum (iki müşteri) aynı çalışanın aynı saatini aynı anda onaylıyor.
            var sessionA = database.Booking(TestUser.Customer(CustomerA));
            var sessionB = database.Booking(TestUser.Customer(CustomerB));
            var start = At(Tuesday, hour);

            var results = await Task.WhenAll(
                Task.Run(() => sessionA.BookAsync(Request(Ayse, start, Cut))),
                Task.Run(() => sessionB.BookAsync(Request(Ayse, start, Cut))));

            Assert.Single(results, result => result.Succeeded);
            Assert.Single(results, result => result.Outcome is BookingOutcome.SlotUnavailable or BookingOutcome.Busy);
        }

        await using var db = database.Factory.CreateDbContext();
        Assert.Equal(5, await db.Appointments.CountAsync(item => item.EmployeeId == Ayse && item.Status == AppointmentStatus.Active));
    }

    [Fact]
    public async Task Sunucu_onay_aninda_fiyat_ve_sureyi_yeniden_denetler()
    {
        await using var database = await CreateAsync();
        var booking = database.Booking(TestUser.Customer(CustomerA));

        // Müşteri seçim yaptıktan sonra yönetici ücreti değiştirdi.
        await using (var db = database.Factory.CreateDbContext())
        {
            var service = await db.Services.SingleAsync(item => item.Id == Cut);
            service.Price = 500m;
            await db.SaveChangesAsync();
        }

        var stale = await booking.BookAsync(Request(Ayse, At(Tuesday, 10), Cut));
        Assert.Equal(BookingOutcome.TotalsChanged, stale.Outcome);

        var fresh = Request(Ayse, At(Tuesday, 10), Cut) with { ExpectedTotalPrice = 500m };
        var accepted = await booking.BookAsync(fresh);
        Assert.True(accepted.Succeeded, accepted.Message);
        Assert.Equal(500m, (await database.GetAppointmentAsync(accepted.Code!)).TotalPrice);
    }

    [Fact]
    public async Task Pasif_hizmet_ve_hizmeti_vermeyen_calisan_reddedilir()
    {
        await using var database = await CreateAsync();
        var booking = database.Booking(TestUser.Customer(CustomerA));

        var notOffered = await booking.BookAsync(Request(Ayse, At(Tuesday, 10), Beard));
        Assert.Equal(BookingOutcome.EmployeeNotEligible, notOffered.Outcome);

        await using (var db = database.Factory.CreateDbContext())
        {
            (await db.Services.SingleAsync(item => item.Id == Color)).IsActive = false;
            await db.SaveChangesAsync();
        }

        var inactive = await booking.BookAsync(Request(Ayse, At(Tuesday, 10), Color));
        Assert.Equal(BookingOutcome.ServicesChanged, inactive.Outcome);
    }

    [Fact]
    public async Task Calisma_saati_disi_mola_ve_kapali_saat_reddedilir()
    {
        await using var database = await CreateAsync();
        var booking = database.Booking(TestUser.Customer(CustomerA));

        Assert.Equal(BookingOutcome.SlotUnavailable, (await booking.BookAsync(Request(Mehmet, At(Tuesday, 9, 30), Cut))).Outcome);
        Assert.Equal(BookingOutcome.SlotUnavailable, (await booking.BookAsync(Request(Mehmet, At(Tuesday, 13), Cut))).Outcome);
        Assert.Equal(BookingOutcome.SlotUnavailable, (await booking.BookAsync(Request(Mehmet, At(Tuesday, 12, 45), Cut))).Outcome);
        Assert.Equal(BookingOutcome.SlotUnavailable, (await booking.BookAsync(Request(Ayse, At(new DateOnly(2027, 1, 10), 10), Cut))).Outcome); // Pazar izinli

        await using (var db = database.Factory.CreateDbContext())
        {
            db.BusySlots.Add(new BusySlot { EmployeeId = Mehmet, StartAt = At(Tuesday, 15), EndAt = At(Tuesday, 16), Reason = "Eğitim" });
            await db.SaveChangesAsync();
        }

        Assert.Equal(BookingOutcome.SlotUnavailable, (await booking.BookAsync(Request(Mehmet, At(Tuesday, 15, 30), Cut))).Outcome);
        Assert.True((await booking.BookAsync(Request(Mehmet, At(Tuesday, 16), Cut))).Succeeded);
    }

    [Fact]
    public async Task Gecmis_saate_randevu_alinamaz()
    {
        await using var database = await CreateAsync(new DateTime(2027, 1, 5, 12, 10, 0));
        var booking = database.Booking(TestUser.Customer(CustomerA));

        var past = await booking.BookAsync(Request(Ayse, At(Tuesday, 12), Cut));
        var future = await booking.BookAsync(Request(Ayse, At(Tuesday, 12, 30), Cut));

        Assert.Equal(BookingOutcome.SlotUnavailable, past.Outcome);
        Assert.True(future.Succeeded, future.Message);
    }

    [Fact]
    public async Task Yalnizca_musteri_rolu_randevu_alabilir()
    {
        await using var database = await CreateAsync();
        var request = Request(Ayse, At(Tuesday, 10), Cut);

        Assert.Equal(BookingOutcome.NotAllowed, (await database.Booking(TestUser.Anonymous()).BookAsync(request)).Outcome);
        Assert.Equal(BookingOutcome.NotAllowed, (await database.Booking(TestUser.Employee(EmployeeUser1)).BookAsync(request)).Outcome);
        Assert.Equal(BookingOutcome.NotAllowed, (await database.Booking(TestUser.Admin()).BookAsync(request)).Outcome);
    }

    [Theory]
    [InlineData("De", "deniztunc.atolye@gmail.com", "5551112233")]
    [InlineData("Deniz Tunç", "deniz@ornek.com", "5551112233")]
    [InlineData("Deniz Tunç", "deniztunc.atolye@gmail.com", "05551112233")]
    [InlineData("Deniz Tunç", "deniztunc.atolye@gmail.com", "4551112233")]
    public async Task Musteri_bilgileri_sunucuda_dogrulanir(string name, string email, string phone)
    {
        await using var database = await CreateAsync();
        var request = Request(Ayse, At(Tuesday, 10), Cut) with
        {
            Customer = new CustomerInfo { FullName = name, Email = email, Phone = phone }
        };

        var result = await database.Booking(TestUser.Customer(CustomerA)).BookAsync(request);

        Assert.Equal(BookingOutcome.InvalidCustomer, result.Outcome);
        Assert.NotEmpty(result.Errors!);
    }

    [Fact]
    public async Task Ayni_hizmet_iki_kez_veya_hizmetsiz_secim_reddedilir()
    {
        await using var database = await CreateAsync();
        var booking = database.Booking(TestUser.Customer(CustomerA));

        var duplicate = new BookingRequest(new AppointmentSelection(Ayse, At(Tuesday, 10), [Cut, Cut]), ValidCustomer(), 60, 900m);
        var empty = new BookingRequest(new AppointmentSelection(Ayse, At(Tuesday, 10), []), ValidCustomer(), 0, 0m);

        Assert.Equal(BookingOutcome.InvalidSelection, (await booking.BookAsync(duplicate)).Outcome);
        Assert.Equal(BookingOutcome.InvalidSelection, (await booking.BookAsync(empty)).Outcome);
    }
}
