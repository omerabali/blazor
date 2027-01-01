using System.ComponentModel.DataAnnotations;
using System.Data;
using KuaforRandevu.Data;
using KuaforRandevu.Models;
using Microsoft.EntityFrameworkCore;

namespace KuaforRandevu.Services;

/// <summary>
/// Randevu onayı. Ekrandan gelen seçim sunucuda baştan doğrulanır: hizmetler, çalışan yetkinliği, süre, ücret,
/// çalışma saati, çalışanın ve müşterinin başka randevusuyla çakışma. Kayıt, aynı çalışana eşzamanlı gelen iki isteğin birden onaylanmasını engelleyecek
/// şekilde yapılır:
/// 1) Uygunluk kontrolü ve kayıt tek bir serializable veritabanı işleminde (SQLite'ta BEGIN IMMEDIATE) yürür.
/// 2) Çalışanın ScheduleVersion alanı eşzamanlılık belirtecidir; araya başka bir kayıt girerse
///    DbUpdateConcurrencyException alınır, işlem geri alınır ve kontrol güncel veriyle tekrarlanır.
/// </summary>
public sealed class BookingService(
    IDbContextFactory<AppDbContext> dbFactory,
    AvailabilityService availability,
    ICurrentUser currentUser,
    SalonClock clock,
    ILogger<BookingService> logger)
{
    private const int MaxAttempts = 3;
    public const int MaxServicesPerAppointment = 8;

    public async Task<BookingResult> BookAsync(BookingRequest request, CancellationToken cancellationToken = default)
    {
        var user = await currentUser.GetAsync();
        if (!user.IsCustomer || user.UserId is null)
            return new BookingResult(BookingOutcome.NotAllowed, "Randevu almak için müşteri hesabıyla oturum açın.");

        var errors = Validate(request.Customer);
        if (errors.Count > 0)
            return new BookingResult(BookingOutcome.InvalidCustomer, "Bilgilerinizi kontrol edin.", Errors: errors);

        var serviceIds = request.Selection.ServiceIds.Distinct().ToList();
        if (serviceIds.Count == 0 || serviceIds.Count > MaxServicesPerAppointment || serviceIds.Count != request.Selection.ServiceIds.Count)
            return new BookingResult(BookingOutcome.InvalidSelection, "En az bir, en çok sekiz farklı hizmet seçin.");

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                return await TryBookAsync(request, serviceIds, user.UserId, cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Aynı çalışanın takvimi bu işlem sürerken değişti. Güncel veriyle yeniden denetlenir.
                logger.LogInformation("Çalışan {EmployeeId} takvimi eşzamanlı değişti, deneme {Attempt}.",
                    request.Selection.EmployeeId, attempt);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                logger.LogInformation("Randevu kodu çakıştı, yeni kod üretilecek.");
            }
        }

        return new BookingResult(BookingOutcome.Busy, "Takvim şu anda yoğun. Lütfen birkaç saniye sonra tekrar deneyin.");
    }

    private async Task<BookingResult> TryBookAsync(
        BookingRequest request, IReadOnlyList<int> serviceIds, string customerId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        var selection = request.Selection;
        var employee = await db.Employees
            .Include(e => e.Skills)
            .SingleOrDefaultAsync(e => e.Id == selection.EmployeeId, cancellationToken);
        if (employee is null)
            return new BookingResult(BookingOutcome.InvalidSelection, "Seçilen çalışan bulunamadı.");

        var services = await db.Services.AsNoTracking()
            .Where(service => serviceIds.Contains(service.Id))
            .ToListAsync(cancellationToken);
        if (services.Count != serviceIds.Count || services.Any(service => !service.IsActive))
            return new BookingResult(BookingOutcome.ServicesChanged,
                "Seçtiğiniz hizmetlerden biri artık sunulmuyor. Hizmet seçiminizi güncelleyin.");

        var offered = employee.Skills.Select(skill => skill.ServiceId).ToHashSet();
        if (!serviceIds.All(offered.Contains))
            return new BookingResult(BookingOutcome.EmployeeNotEligible,
                $"{employee.FullName} seçtiğiniz hizmetlerin tümünü vermiyor. Başka bir çalışan seçin.");

        // Süre ve ücret istemciden alınmaz; güncel hizmet kayıtlarından yeniden hesaplanır.
        var ordered = serviceIds.Select(id => services.Single(service => service.Id == id)).ToList();
        var totalMinutes = ordered.Sum(service => service.DurationMinutes);
        var totalPrice = ordered.Sum(service => service.Price);
        if (totalMinutes != request.ExpectedTotalMinutes || totalPrice != request.ExpectedTotalPrice)
            return new BookingResult(BookingOutcome.TotalsChanged,
                $"Hizmet bilgileri güncellendi. Yeni toplam {SalonFormat.Duration(totalMinutes)} · {SalonFormat.Money(totalPrice)}. Özeti kontrol edip yeniden onaylayın.");

        var start = selection.StartAt;
        var day = await ScheduleService.LoadDayAsync(db, employee.Id, DateOnly.FromDateTime(start), cancellationToken);
        var check = availability.Check(start, totalMinutes, day.Ranges, day.Blocks, clock.Now);
        if (check != SlotCheck.Ok)
            return new BookingResult(BookingOutcome.SlotUnavailable,
                check == SlotCheck.Conflict
                    ? "Bu saat az önce doldu. Takvim güncellendi; başka bir saat seçin."
                    : AvailabilityService.Describe(check));

        // Müşteri aynı anda iki koltukta olamaz: kendi randevularıyla da çakışma aranır.
        var end = start.AddMinutes(totalMinutes);
        var own = await db.Appointments.AsNoTracking()
            .Where(other => other.CustomerId == customerId
                            && other.Status != AppointmentStatus.Cancelled
                            && other.StartAt < end
                            && other.EndAt > start)
            .OrderBy(other => other.StartAt)
            .Select(other => new { other.StartAt, other.EndAt, Employee = other.Employee.FullName })
            .FirstOrDefaultAsync(cancellationToken);
        if (own is not null)
            return new BookingResult(BookingOutcome.CustomerConflict,
                $"{SalonFormat.ClockRange(own.StartAt, own.EndAt)} arasında {own.Employee} ile başka bir randevunuz var. Başka bir saat seçin.");

        var code = await NewCodeAsync(db, cancellationToken);
        var customer = request.Customer;
        var appointment = new Appointment
        {
            Code = code,
            CustomerId = customerId,
            EmployeeId = employee.Id,
            StartAt = start,
            EndAt = end,
            TotalMinutes = totalMinutes,
            TotalPrice = totalPrice,
            Status = AppointmentStatus.Active,
            CustomerName = customer.FullName.Trim(),
            CustomerEmail = customer.Email.Trim(),
            CustomerPhone = customer.Phone.Trim(),
            CreatedAt = clock.Now,
            Lines = ordered.Select(service => new AppointmentLine
            {
                ServiceId = service.Id,
                ServiceName = service.Name,
                DurationMinutes = service.DurationMinutes,
                Price = service.Price
            }).ToList()
        };

        db.Appointments.Add(appointment);
        employee.ScheduleVersion++;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("Randevu {Code} oluşturuldu: çalışan {EmployeeId}, {Start:yyyy-MM-dd HH:mm}, {Minutes} dk.",
            code, employee.Id, start, totalMinutes);
        return new BookingResult(BookingOutcome.Success, "Randevunuz oluşturuldu.", code);
    }

    private static async Task<string> NewCodeAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var code = AppointmentCodes.Create();
            if (!await db.Appointments.AnyAsync(appointment => appointment.Code == code, cancellationToken))
                return code;
        }

        throw new InvalidOperationException("Benzersiz randevu kodu üretilemedi.");
    }

    internal static List<string> Validate(CustomerInfo customer)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(customer, new ValidationContext(customer), results, validateAllProperties: true);
        return results.Select(result => result.ErrorMessage ?? "Geçersiz bilgi.").Distinct().ToList();
    }

    private static bool IsUniqueViolation(DbUpdateException ex)
        => ex.InnerException?.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase) == true;
}
