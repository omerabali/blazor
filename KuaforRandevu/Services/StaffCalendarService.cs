using System.Data;
using KuaforRandevu.Data;
using KuaforRandevu.Models;
using Microsoft.EntityFrameworkCore;

namespace KuaforRandevu.Services;

/// <summary>
/// Çalışan takvimi. Çalışan, personel hesabına bağlı çalışan kaydı üzerinden yalnızca kendi randevularını görür
/// ve zamanı gelmiş aktif randevularını tamamlar.
/// </summary>
public sealed class StaffCalendarService(
    IDbContextFactory<AppDbContext> dbFactory,
    ICurrentUser currentUser,
    SalonClock clock,
    ILogger<StaffCalendarService> logger)
{
    public async Task<StaffCalendar?> GetWeekAsync(DateOnly weekStart, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var (_, employeeId) = await ResolveAsync(db, cancellationToken);
        if (employeeId is not { } id)
            return null;

        var employee = await db.Employees.AsNoTracking()
            .Where(e => e.Id == id)
            .Select(e => new { e.Id, e.FullName, e.Title, e.Image })
            .SingleAsync(cancellationToken);

        var from = weekStart.ToDateTime(TimeOnly.MinValue);
        var to = from.AddDays(7);
        var hours = await db.WorkingHours.AsNoTracking()
            .Where(hour => hour.EmployeeId == id)
            .ToListAsync(cancellationToken);
        var busy = await db.BusySlots.AsNoTracking()
            .Where(slot => slot.EmployeeId == id && slot.StartAt < to && slot.EndAt > from)
            .OrderBy(slot => slot.StartAt)
            .Select(slot => new BusySlotView(slot.Id, slot.EmployeeId, slot.StartAt, slot.EndAt, slot.Reason))
            .ToListAsync(cancellationToken);
        var appointments = await db.Appointments.AsNoTracking()
            .Where(appointment => appointment.EmployeeId == id && appointment.StartAt < to && appointment.EndAt > from)
            .OrderBy(appointment => appointment.StartAt)
            .ToView()
            .ToListAsync(cancellationToken);

        var days = Enumerable.Range(0, 7)
            .Select(offset => weekStart.AddDays(offset))
            .Select(date => new StaffDay(
                date,
                hours.Where(hour => hour.Day == date.DayOfWeek)
                    .OrderBy(hour => hour.Start)
                    .Select(hour => new TimeRange(hour.Start, hour.End))
                    .ToList(),
                busy.Where(slot => DateOnly.FromDateTime(slot.StartAt) == date).ToList(),
                appointments.Where(appointment => DateOnly.FromDateTime(appointment.StartAt) == date).ToList()))
            .ToList();

        return new StaffCalendar(employee.Id, employee.FullName, employee.Title, employee.Image, days);
    }

    public async Task<Access<AppointmentView>> GetAppointmentAsync(string code, CancellationToken cancellationToken = default)
    {
        code = AppointmentCodes.Normalize(code);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var (user, employeeId) = await ResolveAsync(db, cancellationToken);
        if (employeeId is null)
            return Access<AppointmentView>.Forbidden();

        var owner = await db.Appointments.AsNoTracking()
            .Where(appointment => appointment.Code == code)
            .Select(appointment => (int?)appointment.EmployeeId)
            .SingleOrDefaultAsync(cancellationToken);
        if (owner is null)
            return Access<AppointmentView>.NotFound();

        if (owner != employeeId)
        {
            logger.LogWarning("Yetkisiz erişim engellendi: {User} çalışanı başka bir çalışanın {Code} randevusunu açmak istedi.",
                user.UserName, code);
            return Access<AppointmentView>.Forbidden();
        }

        var view = await db.Appointments.AsNoTracking()
            .Where(appointment => appointment.Code == code)
            .ToView()
            .SingleAsync(cancellationToken);
        return Access<AppointmentView>.Ok(view);
    }

    /// <summary>Zamanı gelmiş (başlangıcı geçmiş) aktif randevuyu tamamlandı olarak işaretler.</summary>
    public async Task<OperationResult> CompleteAsync(string code, CancellationToken cancellationToken = default)
    {
        code = AppointmentCodes.Normalize(code);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var (user, employeeId) = await ResolveAsync(db, cancellationToken);
        if (employeeId is null)
            return OperationResult.Forbidden("Bu işlem için personel hesabıyla oturum açın.");

        // Okuma, kural denetimi ve yazma tek işlemdedir; müşteri aynı anda iptal ederse yalnızca biri geçer.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var appointment = await db.Appointments.SingleOrDefaultAsync(item => item.Code == code, cancellationToken);
        if (appointment is null)
            return OperationResult.NotFound("Randevu bulunamadı.");

        if (appointment.EmployeeId != employeeId)
        {
            logger.LogWarning("Yetkisiz işlem engellendi: {User} çalışanı başka bir çalışanın {Code} randevusunu tamamlamak istedi.",
                user.UserName, code);
            return OperationResult.Forbidden("Bu randevu başka bir çalışana ait. İşlem yapılamaz, kayıt değiştirilmedi.");
        }

        if (appointment.Status == AppointmentStatus.Cancelled)
            return OperationResult.Rejected("İptal edilmiş randevu tamamlanamaz.");
        if (appointment.Status == AppointmentStatus.Completed)
            return OperationResult.Rejected("Randevu zaten tamamlandı olarak işaretli.");
        if (appointment.StartAt > clock.Now)
            return OperationResult.Rejected("Randevunun zamanı henüz gelmedi. Başlangıç saatinden sonra tamamlanabilir.");

        appointment.Status = AppointmentStatus.Completed;
        appointment.CompletedAt = clock.Now;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("Randevu {Code} çalışan tarafından tamamlandı.", code);
        return OperationResult.Ok("Randevu tamamlandı olarak işaretlendi.");
    }

    public static bool CanComplete(AppointmentView appointment, DateTime now) =>
        appointment.IsActive && appointment.StartAt <= now;

    private async Task<(UserContext User, int? EmployeeId)> ResolveAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var user = await currentUser.GetAsync();
        if (!user.IsEmployee || user.UserId is null)
            return (user, null);

        var employeeId = await db.Employees.AsNoTracking()
            .Where(employee => employee.UserId == user.UserId)
            .Select(employee => (int?)employee.Id)
            .SingleOrDefaultAsync(cancellationToken);
        return (user, employeeId);
    }
}
