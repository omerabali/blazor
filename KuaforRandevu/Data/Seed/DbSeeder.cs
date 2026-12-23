using System.Text.Json;
using KuaforRandevu.Models;
using KuaforRandevu.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KuaforRandevu.Data.Seed;

/// <summary>Deneme hesabı. Şifreler yalnızca yerel deneme verisidir.</summary>
public sealed record DemoAccount(
    string UserName,
    string Password,
    string Role,
    string FullName,
    string Email,
    string Phone,
    int? EmployeeId);

/// <summary>
/// Veritabanını oluşturur (migration) ve boşsa örnek verileri yükler. Uygulama her açıldığında çalışır;
/// veri zaten varsa hiçbir şeyi değiştirmez, böylece yeniden başlatmada kayıtlar korunur.
/// </summary>
public static class DbSeeder
{
    public static readonly DemoAccount[] Accounts =
    [
        new("yonetici", "Yonetici123!", Roles.Admin, "Gizem Ateş", "yonetici@atolye.test", "5550000001", null),
        new("calisan1", "Calisan123!", Roles.Employee, "Ayşe Yılmaz", "ayse.yilmaz@atolye.test", "5550000002", 1),
        new("calisan2", "Calisan123!", Roles.Employee, "Mehmet Demir", "mehmet.demir@atolye.test", "5550000003", 2),
        new("musteri1", "Musteri123!", Roles.Customer, "Deniz Tunç", "deniz.tunc.demo@gmail.com", "5551112233", null),
        new("musteri2", "Musteri123!", Roles.Customer, "Ozan Ekinci", "ozan.ekinci.demo@hotmail.com", "5554445566", null)
    ];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task InitializeAsync(IServiceProvider services, string connectionString, bool reset, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DbSeeder));

        if (reset)
        {
            DeleteDatabaseFiles(connectionString);
            logger.LogWarning("--reset-db: veritabanı silindi, örnek verilerle yeniden oluşturulacak.");
        }

        var db = provider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", cancellationToken);

        if (await db.Services.AnyAsync(cancellationToken))
            return;

        var environment = provider.GetRequiredService<IWebHostEnvironment>();
        var clock = provider.GetRequiredService<SalonClock>();
        var availability = provider.GetRequiredService<AvailabilityService>();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = provider.GetRequiredService<RoleManager<IdentityRole>>();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await SeedAsync(db, userManager, roleManager, availability, clock.Now, Path.Combine(environment.ContentRootPath, "Data", "Seed"), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Örnek veriler yüklendi: {Services} hizmet, {Employees} çalışan, {Accounts} hesap.",
            await db.Services.CountAsync(cancellationToken), await db.Employees.CountAsync(cancellationToken), Accounts.Length);
    }

    internal static async Task SeedAsync(
        AppDbContext db,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        AvailabilityService availability,
        DateTime now,
        string seedFolder,
        CancellationToken cancellationToken)
    {
        var services = await ReadAsync<List<SeedService>>(Path.Combine(seedFolder, "services.json"), cancellationToken);
        var employees = await ReadAsync<List<SeedEmployee>>(Path.Combine(seedFolder, "employees.json"), cancellationToken);
        var busySlots = await ReadAsync<List<SeedBusySlot>>(Path.Combine(seedFolder, "busy-slots.json"), cancellationToken);

        // 1) Hizmetler ve çalışanlar (S01 → 1, E01 → 1)
        foreach (var service in services)
        {
            db.Services.Add(new SalonService
            {
                Id = Number(service.Id),
                Name = service.Name,
                Category = service.Category,
                Description = service.Description,
                DurationMinutes = service.DurationMinutes,
                Price = service.Price,
                Image = service.Image,
                Tag = service.Tag,
                IsActive = true
            });
        }

        foreach (var employee in employees)
        {
            var id = Number(employee.Id);
            db.Employees.Add(new Employee
            {
                Id = id,
                FullName = employee.FullName,
                Title = employee.Title,
                Image = employee.Image,
                Bio = employee.Bio,
                Years = employee.Years,
                Skills = employee.ServiceIds.Select(serviceId => new EmployeeSkill { EmployeeId = id, ServiceId = Number(serviceId) }).ToList(),
                WorkingHours = HoursFor(id).ToList()
            });
        }

        // 2) Dolu saatler. JSON tarihleri, haftanın günleri korunarak bugüne göre kaydırılır; demo her zaman güncel kalır.
        var shift = ShiftDays(busySlots.Min(slot => slot.StartAt), now);
        foreach (var slot in busySlots)
        {
            db.BusySlots.Add(new BusySlot
            {
                EmployeeId = Number(slot.EmployeeId),
                StartAt = slot.StartAt.AddDays(shift),
                EndAt = slot.EndAt.AddDays(shift),
                Reason = "Dolu"
            });
        }

        await db.SaveChangesAsync(cancellationToken);

        // 3) Roller ve deneme hesapları
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
                Ensure(await roleManager.CreateAsync(new IdentityRole(role)), role);
        }

        var users = new Dictionary<string, ApplicationUser>();
        foreach (var account in Accounts)
        {
            var user = new ApplicationUser
            {
                UserName = account.UserName,
                Email = account.Email,
                EmailConfirmed = true,
                FullName = account.FullName,
                PhoneNumber = account.Phone,
                PhoneNumberConfirmed = true
            };
            Ensure(await userManager.CreateAsync(user, account.Password), account.UserName);
            Ensure(await userManager.AddToRoleAsync(user, account.Role), account.UserName);
            users[account.UserName] = user;

            if (account.EmployeeId is { } employeeId)
            {
                var employee = await db.Employees.SingleAsync(item => item.Id == employeeId, cancellationToken);
                employee.UserId = user.Id;
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        // 4) İki müşteri ve çalışanlar için örnek takvim kayıtları
        await SeedAppointmentsAsync(db, availability, users, now, cancellationToken);
    }

    private static async Task SeedAppointmentsAsync(
        AppDbContext db, AvailabilityService availability, IReadOnlyDictionary<string, ApplicationUser> users,
        DateTime now, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(now);
        var plans = new[]
        {
            new SamplePlan("KFR-DEMO01", "musteri1", 1, today.AddDays(-7), new TimeOnly(10, 0), [1, 2], AppointmentStatus.Completed, Past: true),
            new SamplePlan("KFR-DEMO02", "musteri2", 1, today.AddDays(-1), new TimeOnly(14, 0), [1], AppointmentStatus.Active, Past: true),
            new SamplePlan("KFR-DEMO03", "musteri1", 1, today.AddDays(2), new TimeOnly(11, 0), [3, 2], AppointmentStatus.Active, Past: false),
            new SamplePlan("KFR-DEMO04", "musteri2", 1, today.AddDays(3), new TimeOnly(15, 0), [17], AppointmentStatus.Cancelled, Past: false),
            new SamplePlan("KFR-DEMO05", "musteri1", 2, today.AddDays(-1), new TimeOnly(16, 0), [1], AppointmentStatus.Active, Past: true),
            new SamplePlan("KFR-DEMO06", "musteri2", 2, today.AddDays(4), new TimeOnly(10, 0), [19], AppointmentStatus.Active, Past: false)
        };

        var services = await db.Services.AsNoTracking().ToDictionaryAsync(service => service.Id, cancellationToken);
        var seeded = new List<Appointment>();
        foreach (var plan in plans)
        {
            var customer = users[plan.Customer];
            var lines = plan.ServiceIds.Select(id => services[id]).ToList();
            var minutes = lines.Sum(service => service.DurationMinutes);
            var start = await FindStartAsync(db, availability, plan, minutes, seeded, now, cancellationToken);

            var appointment = new Appointment
            {
                Code = plan.Code,
                CustomerId = customer.Id,
                EmployeeId = plan.EmployeeId,
                StartAt = start,
                EndAt = start.AddMinutes(minutes),
                TotalMinutes = minutes,
                TotalPrice = lines.Sum(service => service.Price),
                Status = plan.Status,
                CustomerName = customer.FullName,
                CustomerEmail = customer.Email ?? "",
                CustomerPhone = customer.PhoneNumber ?? "",
                CreatedAt = plan.Past ? start.AddDays(-2) : now.AddDays(-1),
                Lines = lines.Select(service => new AppointmentLine
                {
                    ServiceId = service.Id,
                    ServiceName = service.Name,
                    DurationMinutes = service.DurationMinutes,
                    Price = service.Price
                }).ToList()
            };

            if (plan.Status == AppointmentStatus.Completed)
                appointment.CompletedAt = appointment.EndAt;
            if (plan.Status == AppointmentStatus.Cancelled)
                appointment.CancelledAt = now.AddHours(-3);

            seeded.Add(appointment);
            db.Appointments.Add(appointment);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Örnek randevu için çalışanın çalıştığı, dolu olmayan en yakın saati bulur.</summary>
    private static async Task<DateTime> FindStartAsync(
        AppDbContext db, AvailabilityService availability, SamplePlan plan, int minutes,
        IReadOnlyList<Appointment> seeded, DateTime now, CancellationToken cancellationToken)
    {
        var step = plan.Past ? -1 : 1;
        for (var offset = 0; offset < 21; offset++)
        {
            var date = plan.Date.AddDays(offset * step);
            if (plan.Past && date >= DateOnly.FromDateTime(now))
                continue;

            var day = await ScheduleService.LoadDayAsync(db, plan.EmployeeId, date, cancellationToken);
            var blocks = day.Blocks
                .Concat(seeded.Where(item => item.EmployeeId == plan.EmployeeId && item.Status != AppointmentStatus.Cancelled)
                    .Select(item => new Block(item.StartAt, item.EndAt)))
                .ToList();
            var clock = plan.Past ? DateTime.MinValue : now;

            foreach (var time in CandidateTimes(plan.Time))
            {
                var start = date.ToDateTime(time);
                if (availability.Check(start, minutes, day.Ranges, blocks, clock) == SlotCheck.Ok)
                    return start;
            }
        }

        throw new InvalidOperationException($"{plan.Code} için boş saat bulunamadı.");
    }

    private static IEnumerable<TimeOnly> CandidateTimes(TimeOnly preferred)
    {
        var all = new List<TimeOnly>();
        for (var time = AvailabilityService.Opens; time < AvailabilityService.Closes; time = time.AddMinutes(AvailabilityService.StepMinutes))
            all.Add(time);
        return all.OrderBy(time => Math.Abs(time.ToTimeSpan().TotalMinutes - preferred.ToTimeSpan().TotalMinutes));
    }

    /// <summary>
    /// Haftalık çalışma düzeni. Çalışan 1 (Ayşe) Pazar, çalışan 2 (Mehmet) Pazartesi izinlidir; diğerlerinde farklı
    /// vardiyalar ve öğle arası örnekleri vardır.
    /// </summary>
    internal static IEnumerable<WorkingHour> HoursFor(int employeeId)
    {
        var dayOff = employeeId switch
        {
            1 => DayOfWeek.Sunday,
            2 => DayOfWeek.Monday,
            _ => (DayOfWeek)(employeeId % 7)
        };

        TimeRange[] ranges = employeeId switch
        {
            1 or 2 => [new(new(9, 0), new(19, 0))],
            _ when employeeId % 3 == 0 => [new(new(9, 0), new(13, 0)), new(new(14, 0), new(19, 0))],
            _ when employeeId % 3 == 1 => [new(new(10, 0), new(19, 0))],
            _ => [new(new(9, 0), new(17, 0))]
        };

        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            if (day == dayOff)
                continue;
            foreach (var range in ranges)
                yield return new WorkingHour { EmployeeId = employeeId, Day = day, Start = range.Start, End = range.End };
        }
    }

    /// <summary>JSON'daki ilk haftayı, bugünden üç hafta önceki haftaya taşıyacak gün sayısı (7'nin katı).</summary>
    internal static int ShiftDays(DateTime firstSlot, DateTime now)
    {
        static DateOnly Monday(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
        var source = Monday(DateOnly.FromDateTime(firstSlot));
        var target = Monday(DateOnly.FromDateTime(now)).AddDays(-21);
        return target.DayNumber - source.DayNumber;
    }

    private static void DeleteDatabaseFiles(string connectionString)
    {
        var path = DatabasePaths.FilePath(connectionString);
        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { path, path + "-wal", path + "-shm" })
        {
            if (File.Exists(file))
                File.Delete(file);
        }
    }

    private static int Number(string code) => int.Parse(new string(code.Where(char.IsDigit).ToArray()));

    private static void Ensure(IdentityResult result, string subject)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException($"{subject} oluşturulamadı: {string.Join(", ", result.Errors.Select(error => error.Description))}");
    }

    private static async Task<T> ReadAsync<T>(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<T>(stream, Json, cancellationToken)
               ?? throw new InvalidDataException($"{Path.GetFileName(path)} okunamadı.");
    }

    private sealed record SamplePlan(
        string Code, string Customer, int EmployeeId, DateOnly Date, TimeOnly Time, int[] ServiceIds,
        AppointmentStatus Status, bool Past);

    private sealed record SeedService(string Id, string Name, string Category, string Description, int DurationMinutes, decimal Price, string Image, string Tag);

    private sealed record SeedEmployee(string Id, string FullName, string Title, string Image, string Bio, int Years, List<string> ServiceIds);

    private sealed record SeedBusySlot(string EmployeeId, DateTime StartAt, DateTime EndAt);
}
