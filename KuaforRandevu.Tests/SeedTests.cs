using System.Globalization;
using KuaforRandevu.Data;
using KuaforRandevu.Data.Seed;
using KuaforRandevu.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace KuaforRandevu.Tests;

public class SeedTests
{
    /// <summary>
    /// Örnek veriler kurulum gününe göre yerleşir ve tam hafta kaydırılır; bu yüzden haftanın yedi günü bütün durumları kapsar.
    /// </summary>
    [Theory]
    [InlineData("2027-01-04")] // Pazartesi
    [InlineData("2027-01-05")]
    [InlineData("2027-01-06")]
    [InlineData("2027-01-07")]
    [InlineData("2027-01-08")]
    [InlineData("2027-01-09")]
    [InlineData("2027-01-10")] // Pazar
    public async Task Ornek_veriler_hangi_gun_kurulursa_kurulsun_odev_gereksinimlerini_karsilar(string installDay)
    {
        var path = Path.Combine(Path.GetTempPath(), $"kuafor-seed-{Guid.NewGuid():N}.db");
        var now = DateTime.Parse(installDay, CultureInfo.InvariantCulture).AddHours(12);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options => options.UseSqlite($"Data Source={path};Pooling=False"));
        services.AddIdentityCore<ApplicationUser>(options => options.User.RequireUniqueEmail = true)
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<AppDbContext>();

        try
        {
            await using var provider = services.BuildServiceProvider();
            await using var scope = provider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            await db.Database.MigrateAsync();
            await using var transaction = await db.Database.BeginTransactionAsync();
            await DbSeeder.SeedAsync(db, users, scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>(),
                new AvailabilityService(), now, Path.Combine(AppContext.BaseDirectory, "Data", "Seed"), CancellationToken.None);
            await transaction.CommitAsync();

            Assert.True(await db.Services.CountAsync() >= 10);
            Assert.True(await db.Employees.CountAsync() >= 4);
            Assert.All(await db.Employees.Include(e => e.WorkingHours).Include(e => e.Skills).ToListAsync(), employee =>
            {
                Assert.NotEmpty(employee.WorkingHours);
                Assert.NotEmpty(employee.Skills);
            });

            // Dolu saatler birden fazla güne ve çalışana yayılmış; bugünden sonrasında da var.
            var busy = await db.BusySlots.ToListAsync();
            Assert.True(busy.Select(slot => slot.StartAt.Date).Distinct().Count() >= 10);
            Assert.True(busy.Select(slot => slot.EmployeeId).Distinct().Count() >= 4);
            Assert.Contains(busy, slot => slot.StartAt > now);

            // En az 2 müşteri, 1 çalışan, 1 yönetici hesabı; çalışan hesabı bir çalışan kaydına bağlı.
            var customers = await users.GetUsersInRoleAsync(Roles.Customer);
            Assert.True(customers.Count >= 2);
            Assert.True((await users.GetUsersInRoleAsync(Roles.Employee)).Count >= 1);
            Assert.True((await users.GetUsersInRoleAsync(Roles.Admin)).Count >= 1);
            Assert.True(await db.Employees.AnyAsync(e => e.Id == 1 && e.UserId != null));

            // Hesaplara bağlı takvim kayıtları: her müşterinin randevusu var, kodlar benzersiz, her durum örneklenmiş.
            var appointments = await db.Appointments.Include(a => a.Lines).ToListAsync();
            Assert.Equal(appointments.Count, appointments.Select(a => a.Code).Distinct().Count());
            Assert.All(customers, customer => Assert.Contains(appointments, a => a.CustomerId == customer.Id));
            Assert.Contains(appointments, a => a.EmployeeId == 1);
            Assert.Contains(appointments, a => a.EmployeeId == 2);
            Assert.Contains(appointments, a => a.Status == AppointmentStatus.Completed);
            Assert.Contains(appointments, a => a.Status == AppointmentStatus.Cancelled);
            Assert.Contains(appointments, a => a.Status == AppointmentStatus.Active && a.StartAt > now);
            Assert.Contains(appointments, a => a.Status == AppointmentStatus.Active && a.StartAt <= now);

            // Takvim bütün ekipte doludur; ikinci kez doldurulmak istenirse kayıt eklenmez.
            Assert.True(appointments.Count >= 100);
            Assert.Equal(16, appointments.Select(a => a.EmployeeId).Distinct().Count());
            Assert.Equal(0, await DbSeeder.FillCalendarAsync(db, users, new AvailabilityService(), now, Path.Combine(AppContext.BaseDirectory, "Data", "Seed"), CancellationToken.None));

            // Örnek randevular kurallara uyar: toplamlar satırlarla tutarlı, çalışma saati içinde, çakışma yok.
            var availability = new AvailabilityService();
            foreach (var appointment in appointments)
            {
                Assert.Equal(appointment.TotalMinutes, appointment.Lines.Sum(line => line.DurationMinutes));
                Assert.Equal(appointment.TotalPrice, appointment.Lines.Sum(line => line.Price));
                var day = await ScheduleService.LoadDayAsync(db, appointment.EmployeeId, DateOnly.FromDateTime(appointment.StartAt), CancellationToken.None);
                var others = day.Blocks.Where(block => block.Start != appointment.StartAt || block.End != appointment.EndAt).ToList();
                if (appointment.Status != AppointmentStatus.Cancelled)
                    Assert.Equal(SlotCheck.Ok, availability.Check(appointment.StartAt, appointment.TotalMinutes, day.Ranges, others, appointment.StartAt.Date));
                Assert.DoesNotContain(appointments, other => other != appointment
                    && other.CustomerId == appointment.CustomerId
                    && other.Status != AppointmentStatus.Cancelled && appointment.Status != AppointmentStatus.Cancelled
                    && other.StartAt < appointment.EndAt && other.EndAt > appointment.StartAt);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void Dolu_saatler_haftanin_gunleri_korunarak_kaydirilir()
    {
        var shift = DbSeeder.ShiftDays(new DateTime(2026, 10, 27, 10, 0, 0), new DateTime(2027, 1, 6, 12, 0, 0));
        Assert.Equal(0, shift % 7);
        Assert.Equal(DayOfWeek.Tuesday, new DateTime(2026, 10, 27).AddDays(shift).DayOfWeek);
    }
}
