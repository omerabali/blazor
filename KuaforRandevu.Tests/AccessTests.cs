using KuaforRandevu.Data;
using KuaforRandevu.Models;
using Microsoft.EntityFrameworkCore;
using static KuaforRandevu.Tests.TestDatabase;

namespace KuaforRandevu.Tests;

public class AccessTests
{
    [Fact]
    public async Task Iptal_kaydi_gecmiste_tutar_ve_saati_bosaltir()
    {
        await using var database = await CreateAsync();
        var customerA = TestUser.Customer(CustomerA);
        var booked = await database.Booking(customerA).BookAsync(Request(Ayse, At(Tuesday, 10), Cut));

        var cancel = await database.Customers(customerA).CancelAsync(booked.Code!);
        Assert.True(cancel.Succeeded, cancel.Message);

        var record = await database.GetAppointmentAsync(booked.Code!);
        Assert.Equal(AppointmentStatus.Cancelled, record.Status);
        Assert.NotNull(record.CancelledAt);
        Assert.Contains(await database.Customers(customerA).GetMineAsync(), item => item.Code == booked.Code && item.IsCancelled);

        var slots = await database.Schedule().GetSlotsAsync(Ayse, Tuesday, 30);
        Assert.Equal(SlotState.Available, slots.Single(slot => slot.Start == new TimeOnly(10, 0)).State);
        var rebooked = await database.Booking(TestUser.Customer(CustomerB)).BookAsync(Request(Ayse, At(Tuesday, 10), Cut));
        Assert.True(rebooked.Succeeded, rebooked.Message);
    }

    [Fact]
    public async Task Musteri_baskasinin_kaydini_okuyamaz_ve_iptal_edemez()
    {
        await using var database = await CreateAsync();
        var booked = await database.Booking(TestUser.Customer(CustomerA)).BookAsync(Request(Ayse, At(Tuesday, 10), Cut));
        var intruder = database.Customers(TestUser.Customer(CustomerB));

        var read = await intruder.GetMineAsync(booked.Code!);
        var cancel = await intruder.CancelAsync(booked.Code!);

        Assert.Equal(AccessStatus.Forbidden, read.Status);
        Assert.Null(read.Value);
        Assert.Equal(OperationStatus.Forbidden, cancel.Status);
        Assert.Equal(AppointmentStatus.Active, (await database.GetAppointmentAsync(booked.Code!)).Status);
        Assert.DoesNotContain(await intruder.GetMineAsync(), item => item.Code == booked.Code);
        Assert.Equal(AccessStatus.NotFound, (await intruder.GetMineAsync("KFR-YOK000")).Status);

        // Çalışan hesabı müşteri kayıt servisini kullanamaz.
        Assert.Equal(AccessStatus.Forbidden, (await database.Customers(TestUser.Employee(EmployeeUser1)).GetMineAsync(booked.Code!)).Status);
    }

    [Fact]
    public async Task Baslamis_randevu_iptal_edilemez()
    {
        await using var database = await CreateAsync();
        var customer = TestUser.Customer(CustomerA);
        var booked = await database.Booking(customer).BookAsync(Request(Ayse, At(Tuesday, 10), Cut));

        database.Clock.Now = At(Tuesday, 10);
        var cancel = await database.Customers(customer).CancelAsync(booked.Code!);

        Assert.Equal(OperationStatus.Rejected, cancel.Status);
        Assert.Equal(AppointmentStatus.Active, (await database.GetAppointmentAsync(booked.Code!)).Status);
    }

    [Fact]
    public async Task Calisan_yalnizca_kendi_takvimini_gorur()
    {
        await using var database = await CreateAsync();
        var mine = await database.Booking(TestUser.Customer(CustomerA)).BookAsync(Request(Ayse, At(Tuesday, 10), Cut));
        var other = await database.Booking(TestUser.Customer(CustomerB)).BookAsync(Request(Mehmet, At(Tuesday, 10), Cut));
        var ayse = database.Staff(TestUser.Employee(EmployeeUser1));

        var week = await ayse.GetWeekAsync(new DateOnly(2027, 1, 4));

        Assert.NotNull(week);
        Assert.Equal(Ayse, week.EmployeeId);
        var codes = week.Days.SelectMany(day => day.Appointments).Select(item => item.Code).ToList();
        Assert.Contains(mine.Code!, codes);
        Assert.DoesNotContain(other.Code!, codes);
        Assert.Equal(AccessStatus.Forbidden, (await ayse.GetAppointmentAsync(other.Code!)).Status);
        Assert.Equal(AccessStatus.Ok, (await ayse.GetAppointmentAsync(mine.Code!)).Status);
        Assert.Null(await database.Staff(TestUser.Customer(CustomerA)).GetWeekAsync(new DateOnly(2027, 1, 4)));
    }

    [Fact]
    public async Task Calisan_zamani_gelmis_aktif_kendi_randevusunu_tamamlar()
    {
        await using var database = await CreateAsync();
        var customer = TestUser.Customer(CustomerA);
        var ayse = database.Staff(TestUser.Employee(EmployeeUser1));
        var mehmet = database.Staff(TestUser.Employee(EmployeeUser2));
        var booked = await database.Booking(customer).BookAsync(Request(Ayse, At(Tuesday, 10), Cut));
        var cancelled = await database.Booking(customer).BookAsync(Request(Ayse, At(Tuesday, 11), Cut));
        await database.Customers(customer).CancelAsync(cancelled.Code!);

        Assert.Equal(OperationStatus.Rejected, (await ayse.CompleteAsync(booked.Code!)).Status); // zamanı gelmedi

        database.Clock.Now = At(Tuesday, 10, 5);
        Assert.Equal(OperationStatus.Forbidden, (await mehmet.CompleteAsync(booked.Code!)).Status); // başkasının kaydı
        Assert.Equal(AppointmentStatus.Active, (await database.GetAppointmentAsync(booked.Code!)).Status);

        var done = await ayse.CompleteAsync(booked.Code!);
        Assert.True(done.Succeeded, done.Message);
        var record = await database.GetAppointmentAsync(booked.Code!);
        Assert.Equal(AppointmentStatus.Completed, record.Status);
        Assert.NotNull(record.CompletedAt);

        database.Clock.Now = At(Tuesday, 12);
        Assert.Equal(OperationStatus.Rejected, (await ayse.CompleteAsync(cancelled.Code!)).Status); // iptal edilmiş
        Assert.Equal(AppointmentStatus.Cancelled, (await database.GetAppointmentAsync(cancelled.Code!)).Status);
        Assert.Equal(OperationStatus.Rejected, (await ayse.CompleteAsync(booked.Code!)).Status); // zaten tamamlandı
    }

    [Fact]
    public async Task Ayni_anda_gelen_iptal_ve_tamamlamadan_yalnizca_biri_islenir()
    {
        await using var database = await CreateAsync();
        var customer = TestUser.Customer(CustomerA);

        for (var hour = 9; hour < 19; hour++)
        {
            var start = At(Tuesday, hour);
            var booked = await database.Booking(customer).BookAsync(Request(Ayse, start, Cut));

            // Tam başlangıç anı: iptal hemen öncesinde, tamamlama hemen sonrasında denetlenir; ikisi de saat kuralını geçer.
            var cancelling = database.Customers(customer, start.AddSeconds(-1));
            var completing = database.Staff(TestUser.Employee(EmployeeUser1), start.AddSeconds(1));
            var results = await Task.WhenAll(
                Task.Run(() => cancelling.CancelAsync(booked.Code!)),
                Task.Run(() => completing.CompleteAsync(booked.Code!)));

            Assert.Single(results, result => result.Succeeded);
            var record = await database.GetAppointmentAsync(booked.Code!);
            Assert.Equal(record.Status == AppointmentStatus.Cancelled, record.CancelledAt is not null);
            Assert.Equal(record.Status == AppointmentStatus.Completed, record.CompletedAt is not null);
        }
    }

    [Fact]
    public async Task Yonetici_olmayan_salon_ayarlarini_degistiremez()
    {
        await using var database = await CreateAsync();
        var form = new ServiceForm { Name = "Yeni Hizmet", Category = "Saç", DurationMinutes = 30, Price = 300m };

        foreach (var user in new[] { TestUser.Customer(CustomerA), TestUser.Employee(EmployeeUser1), TestUser.Anonymous() })
        {
            var admin = database.Admin(user);
            Assert.Equal(OperationStatus.Forbidden, (await admin.SaveServiceAsync(form)).Status);
            Assert.Equal(OperationStatus.Forbidden, (await admin.SetServiceActiveAsync(Cut, false)).Status);
            Assert.Equal(OperationStatus.Forbidden, (await admin.SaveSkillsAsync(Ayse, [Cut])).Status);
            Assert.Equal(OperationStatus.Forbidden, (await admin.AddBusySlotAsync(Ayse, new BusySlotForm { Date = Tuesday })).Status);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => admin.GetServicesAsync());
        }

        await using var db = database.Factory.CreateDbContext();
        Assert.Equal(3, await db.Services.CountAsync());
        Assert.True((await db.Services.SingleAsync(item => item.Id == Cut)).IsActive);
    }
}
