using KuaforRandevu.Data;
using KuaforRandevu.Models;
using KuaforRandevu.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace KuaforRandevu.Tests;

/// <summary>Testte saati elle yöneten zaman sağlayıcı (yerel saat = UTC).</summary>
public sealed class TestClock(DateTime now) : TimeProvider
{
    public DateTime Now { get; set; } = now;
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(Now, DateTimeKind.Utc));
}

/// <summary>Oturumdaki kullanıcıyı taklit eder; her "tarayıcı oturumu" kendi örneğini kullanır.</summary>
public sealed class TestUser(UserContext user) : ICurrentUser
{
    public UserContext Current { get; set; } = user;
    public Task<UserContext> GetAsync() => Task.FromResult(Current);

    public static TestUser Customer(string id) => new(new UserContext(id, id, new HashSet<string> { Roles.Customer }));
    public static TestUser Employee(string id) => new(new UserContext(id, id, new HashSet<string> { Roles.Employee }));
    public static TestUser Admin() => new(new UserContext(TestDatabase.AdminUser, "admin", new HashSet<string> { Roles.Admin }));
    public static TestUser Anonymous() => new(UserContext.Anonymous);
}

/// <summary>Her test için ayrı, geçici bir SQLite dosyası. Gerçek migration uygulanır.</summary>
public sealed class TestDatabase : IAsyncDisposable
{
    public const int Cut = 1;      // Saç Kesimi, 30 dk, 450 ₺
    public const int Color = 2;    // Saç Boyama, 90 dk, 1400 ₺
    public const int Beard = 3;    // Sakal, 30 dk, 200 ₺
    public const int Ayse = 1;     // Pzt–Cmt 09:00–19:00, Kesim + Boyama
    public const int Mehmet = 2;   // Her gün 10:00–13:00 ve 14:00–19:00, Kesim + Sakal

    public const string CustomerA = "musteri-a";
    public const string CustomerB = "musteri-b";
    public const string EmployeeUser1 = "calisan-1";
    public const string EmployeeUser2 = "calisan-2";
    public const string AdminUser = "yonetici";

    /// <summary>Testlerdeki "bugün": 4 Ocak 2027 Pazartesi 08:00. Randevular ertesi gün (Salı) alınır.</summary>
    public static readonly DateTime DefaultNow = new(2027, 1, 4, 8, 0, 0);
    public static readonly DateOnly Tuesday = new(2027, 1, 5);

    private static readonly Dictionary<int, (int Minutes, decimal Price)> Prices = new()
    {
        [Cut] = (30, 450m),
        [Color] = (90, 1400m),
        [Beard] = (30, 200m)
    };

    private readonly string _path;

    private TestDatabase(string path, DateTime now)
    {
        _path = path;
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={path};Pooling=False")
            .Options;
        Factory = new ContextFactory(options);
        Clock = new TestClock(now);
        SalonClock = new SalonClock(Clock);
    }

    public IDbContextFactory<AppDbContext> Factory { get; }
    public TestClock Clock { get; }
    public SalonClock SalonClock { get; }
    public AvailabilityService Availability { get; } = new();

    public static async Task<TestDatabase> CreateAsync(DateTime? now = null)
    {
        var path = Path.Combine(Path.GetTempPath(), $"kuafor-test-{Guid.NewGuid():N}.db");
        var database = new TestDatabase(path, now ?? DefaultNow);
        await using var db = database.Factory.CreateDbContext();
        await db.Database.MigrateAsync();
        await SeedAsync(db);
        return database;
    }

    private static async Task SeedAsync(AppDbContext db)
    {
        db.Users.AddRange(
            User(CustomerA, "Deniz Tunç", "deniztunc.atolye@gmail.com"),
            User(CustomerB, "Ozan Ekinci", "ozanekinci.atolye@hotmail.com"),
            User(EmployeeUser1, "Ayşe Yılmaz", "ayse@atolye.test"),
            User(EmployeeUser2, "Mehmet Demir", "mehmet@atolye.test"),
            User(AdminUser, "Gizem Ateş", "yonetici@atolye.test"));

        db.Services.AddRange(
            new SalonService { Id = Cut, Name = "Saç Kesimi", Category = "Saç", DurationMinutes = 30, Price = 450m },
            new SalonService { Id = Color, Name = "Saç Boyama", Category = "Renk", DurationMinutes = 90, Price = 1400m },
            new SalonService { Id = Beard, Name = "Sakal Şekillendirme", Category = "Sakal", DurationMinutes = 30, Price = 200m });

        db.Employees.AddRange(
            new Employee
            {
                Id = Ayse, FullName = "Ayşe Yılmaz", Title = "Kıdemli stilist", UserId = EmployeeUser1,
                Skills = [new EmployeeSkill { ServiceId = Cut }, new EmployeeSkill { ServiceId = Color }],
                WorkingHours = Enum.GetValues<DayOfWeek>().Where(day => day != DayOfWeek.Sunday)
                    .Select(day => new WorkingHour { Day = day, Start = new(9, 0), End = new(19, 0) }).ToList()
            },
            new Employee
            {
                Id = Mehmet, FullName = "Mehmet Demir", Title = "Berber", UserId = EmployeeUser2,
                Skills = [new EmployeeSkill { ServiceId = Cut }, new EmployeeSkill { ServiceId = Beard }],
                WorkingHours = Enum.GetValues<DayOfWeek>()
                    .SelectMany(day => new[]
                    {
                        new WorkingHour { Day = day, Start = new(10, 0), End = new(13, 0) },
                        new WorkingHour { Day = day, Start = new(14, 0), End = new(19, 0) }
                    }).ToList()
            });

        await db.SaveChangesAsync();
    }

    private static ApplicationUser User(string id, string name, string email) => new()
    {
        Id = id,
        UserName = id,
        NormalizedUserName = id.ToUpperInvariant(),
        Email = email,
        NormalizedEmail = email.ToUpperInvariant(),
        FullName = name,
        PhoneNumber = "5551112233"
    };

    public BookingService Booking(ICurrentUser user) =>
        new(Factory, Availability, user, SalonClock, NullLogger<BookingService>.Instance);

    public CustomerAppointmentService Customers(ICurrentUser user, DateTime? now = null) =>
        new(Factory, user, ClockAt(now), NullLogger<CustomerAppointmentService>.Instance);

    public StaffCalendarService Staff(ICurrentUser user, DateTime? now = null) =>
        new(Factory, user, ClockAt(now), NullLogger<StaffCalendarService>.Instance);

    public AdminSalonService Admin(ICurrentUser user) =>
        new(Factory, user, SalonClock, NullLogger<AdminSalonService>.Instance);

    public ScheduleService Schedule() => new(Factory, Availability, SalonClock);

    /// <summary>Verilen an için ayrı bir saat; verilmezse testin ortak saati kullanılır.</summary>
    private SalonClock ClockAt(DateTime? now) => now is { } value ? new SalonClock(new TestClock(value)) : SalonClock;

    public static CustomerInfo ValidCustomer() => new()
    {
        FullName = "Deniz Tunç",
        Email = "deniztunc.atolye@gmail.com",
        Phone = "5551112233"
    };

    /// <summary>Ekranda gösterilen toplamlarla (istemcinin beklediği değerler) bir onay isteği oluşturur.</summary>
    public static BookingRequest Request(int employeeId, DateTime start, params int[] serviceIds)
    {
        var minutes = serviceIds.Sum(id => Prices[id].Minutes);
        var price = serviceIds.Sum(id => Prices[id].Price);
        return new BookingRequest(new AppointmentSelection(employeeId, start, serviceIds), ValidCustomer(), minutes, price);
    }

    public static DateTime At(DateOnly date, int hour, int minute = 0) => date.ToDateTime(new TimeOnly(hour, minute));

    public async Task<Appointment> GetAppointmentAsync(string code)
    {
        await using var db = Factory.CreateDbContext();
        return await db.Appointments.Include(appointment => appointment.Lines).AsNoTracking().SingleAsync(item => item.Code == code);
    }

    public async ValueTask DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _path, _path + "-wal", _path + "-shm", _path + "-journal" })
        {
            try
            {
                if (File.Exists(file))
                    File.Delete(file);
            }
            catch (IOException)
            {
            }
        }

        await Task.CompletedTask;
    }

    private sealed class ContextFactory(DbContextOptions<AppDbContext> options) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options);
    }
}
