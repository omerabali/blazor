using KuaforRandevu.Components;
using KuaforRandevu.Components.Account;
using KuaforRandevu.Data;
using KuaforRandevu.Data.Seed;
using KuaforRandevu.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

// "dotnet run -- --reset-db" veritabanını silip örnek verilerle yeniden oluşturur.
var resetDatabase = args.Contains("--reset-db");
// "dotnet run -- --fill-calendar" var olan kayıtlara dokunmadan takvime müşteri ve randevu ekler.
var fillCalendar = args.Contains("--fill-calendar");
args = args.Where(arg => arg is not ("--reset-db" or "--fill-calendar")).ToArray();

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Oturum ve rol bazlı erişim (ASP.NET Core Identity, çerez tabanlı)
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<IdentityRedirectManager>();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();
builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = IdentityConstants.ApplicationScheme;
        options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
    })
    .AddIdentityCookies();
builder.Services.AddAuthorization();

// EF Core + SQLite: bütün kullanıcıların paylaştığı ortak veritabanı
var connectionString = DatabasePaths.Resolve(
    builder.Configuration.GetConnectionString("Kuafor") ?? DatabasePaths.DefaultConnection,
    builder.Environment.ContentRootPath);
builder.Services.AddDbContextFactory<AppDbContext>(options => options.UseSqlite(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        // Kaba kuvvet denemelerine karşı: 5 hatalı şifreden sonra hesap 5 dakika kilitlenir.
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager()
    .AddClaimsPrincipalFactory<AppClaimsPrincipalFactory>()
    .AddErrorDescriber<TurkishIdentityErrorDescriber>()
    .AddDefaultTokenProviders();

// Oturum çerezi dakikada bir veritabanıyla doğrulanır: silinen kullanıcının veya --reset-db öncesinden kalan çerez geçersiz olur.
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(1));

// Uygulama servisleri
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<SalonClock>();
builder.Services.AddSingleton<AvailabilityService>();
builder.Services.AddSingleton<SalonContentService>();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<ScheduleService>();
builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<CustomerAppointmentService>();
builder.Services.AddScoped<StaffCalendarService>();
builder.Services.AddScoped<AdminSalonService>();
builder.Services.AddScoped<BookingStateService>();

var app = builder.Build();

// Migration'ları uygula, veritabanı boşsa örnek verileri yükle.
await DbSeeder.InitializeAsync(app.Services, connectionString, resetDatabase, fillCalendar);

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
    app.UseHttpsRedirection();
}

// Doğrudan açılan bilinmeyen adreslerde boş 404 yerine Türkçe "sayfa bulunamadı" sayfası gösterilir.
app.UseStatusCodePagesWithReExecute("/not-found");
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.MapAdditionalIdentityEndpoints();

app.Run();
