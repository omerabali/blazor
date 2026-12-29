using System.ComponentModel.DataAnnotations;
using System.Data;
using KuaforRandevu.Data;
using KuaforRandevu.Models;
using Microsoft.EntityFrameworkCore;

namespace KuaforRandevu.Services;

/// <summary>
/// Yönetici işlemleri: hizmetler, çalışan-hizmet eşleşmeleri, çalışma aralıkları ve kapalı saatler.
/// Her işlem sunucuda yönetici rolünü yeniden denetler. Çalışan takvimini değiştiren işlemler, randevu onayıyla
/// aynı kilidi (serializable işlem) kullanır; aynı anda alınan bir randevuyla çarpışmaz.
/// </summary>
public sealed class AdminSalonService(
    IDbContextFactory<AppDbContext> dbFactory,
    ICurrentUser currentUser,
    SalonClock clock,
    ILogger<AdminSalonService> logger)
{
    public async Task<IReadOnlyList<ServiceItem>> GetServicesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureAdminAsync();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var services = await db.Services.AsNoTracking().ToListAsync(cancellationToken);
        return services
            .OrderBy(service => CategoryIndex(service.Category))
            .ThenBy(service => service.Name, StringComparer.Create(new System.Globalization.CultureInfo("tr-TR"), true))
            .Select(CatalogService.ToItem)
            .ToList();
    }

    public async Task<OperationResult> SaveServiceAsync(ServiceForm form, CancellationToken cancellationToken = default)
    {
        if (!await IsAdminAsync())
            return OperationResult.Forbidden("Bu işlem için yönetici yetkisi gerekir.");

        var errors = Validate(form);
        if (!ServiceCategories.All.Contains(form.Category))
            errors.Add("Geçerli bir kategori seçin.");
        if (errors.Count > 0)
            return OperationResult.Rejected(string.Join(" ", errors));

        var name = form.Name.Trim();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var duplicate = (await db.Services.AsNoTracking()
                .Where(service => service.Id != form.Id)
                .Select(service => service.Name)
                .ToListAsync(cancellationToken))
            .Any(existing => string.Equals(existing, name, StringComparison.CurrentCultureIgnoreCase));
        if (duplicate)
            return OperationResult.Rejected("Bu adla başka bir hizmet var.");

        SalonService? entity;
        if (form.Id is { } id)
        {
            entity = await db.Services.SingleOrDefaultAsync(service => service.Id == id, cancellationToken);
            if (entity is null)
                return OperationResult.NotFound("Hizmet bulunamadı.");
        }
        else
        {
            entity = new SalonService();
            db.Services.Add(entity);
        }

        entity.Name = name;
        entity.Category = form.Category;
        entity.Description = form.Description.Trim();
        entity.DurationMinutes = form.DurationMinutes;
        entity.Price = decimal.Round(form.Price, 2);
        entity.Tag = form.Tag.Trim();
        entity.Image = form.Image.Trim();
        entity.IsActive = form.IsActive;
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Hizmet {ServiceId} kaydedildi: {Name}, {Minutes} dk, {Price}.", entity.Id, entity.Name, entity.DurationMinutes, entity.Price);
        return OperationResult.Ok(form.Id is null
            ? $"\"{entity.Name}\" eklendi."
            : $"\"{entity.Name}\" güncellendi. Mevcut randevular onay anındaki süre ve ücretle kalır.");
    }

    public async Task<OperationResult> SetServiceActiveAsync(int serviceId, bool isActive, CancellationToken cancellationToken = default)
    {
        if (!await IsAdminAsync())
            return OperationResult.Forbidden("Bu işlem için yönetici yetkisi gerekir.");

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var service = await db.Services.SingleOrDefaultAsync(item => item.Id == serviceId, cancellationToken);
        if (service is null)
            return OperationResult.NotFound("Hizmet bulunamadı.");

        service.IsActive = isActive;
        await db.SaveChangesAsync(cancellationToken);
        return OperationResult.Ok(isActive
            ? $"\"{service.Name}\" yeniden müşterilere açıldı."
            : $"\"{service.Name}\" pasife alındı; yeni randevularda seçilemez.");
    }

    public async Task<IReadOnlyList<AdminEmployeeSummary>> GetEmployeesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureAdminAsync();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Employees.AsNoTracking()
            .OrderBy(employee => employee.Id)
            .Select(employee => new AdminEmployeeSummary(
                employee.Id,
                employee.FullName,
                employee.Title,
                employee.Image,
                employee.Skills.Count,
                employee.UserId != null))
            .ToListAsync(cancellationToken);
    }

    public async Task<AdminEmployeeDetail?> GetEmployeeAsync(int employeeId, CancellationToken cancellationToken = default)
    {
        await EnsureAdminAsync();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var employee = await db.Employees.AsNoTracking()
            .Where(item => item.Id == employeeId)
            .Select(item => new
            {
                item.Id,
                item.FullName,
                item.Title,
                item.Image,
                Account = item.User == null ? null : item.User.UserName,
                ServiceIds = item.Skills.Select(skill => skill.ServiceId).ToList(),
                Hours = item.WorkingHours.Select(hour => new { hour.Day, hour.Start, hour.End }).ToList()
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (employee is null)
            return null;

        var now = clock.Now;
        var busy = await db.BusySlots.AsNoTracking()
            .Where(slot => slot.EmployeeId == employeeId && slot.EndAt > now)
            .OrderBy(slot => slot.StartAt)
            .Select(slot => new BusySlotView(slot.Id, slot.EmployeeId, slot.StartAt, slot.EndAt, slot.Reason))
            .ToListAsync(cancellationToken);

        var days = WeekDays
            .Select(day => WorkingDayForm.FromRanges(day, employee.Hours
                .Where(hour => hour.Day == day)
                .Select(hour => new TimeRange(hour.Start, hour.End))
                .ToList()))
            .ToList();

        return new AdminEmployeeDetail(employee.Id, employee.FullName, employee.Title, employee.Image, employee.Account,
            employee.ServiceIds.ToHashSet(), days, busy);
    }

    public async Task<OperationResult> SaveSkillsAsync(int employeeId, IReadOnlyCollection<int> serviceIds, CancellationToken cancellationToken = default)
    {
        if (!await IsAdminAsync())
            return OperationResult.Forbidden("Bu işlem için yönetici yetkisi gerekir.");

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var employee = await db.Employees.Include(item => item.Skills)
            .SingleOrDefaultAsync(item => item.Id == employeeId, cancellationToken);
        if (employee is null)
            return OperationResult.NotFound("Çalışan bulunamadı.");

        var wanted = serviceIds.Distinct().ToHashSet();
        var known = await db.Services.Where(service => wanted.Contains(service.Id)).Select(service => service.Id).ToListAsync(cancellationToken);
        if (known.Count != wanted.Count)
            return OperationResult.Rejected("Listede bulunmayan bir hizmet seçildi.");

        employee.Skills.RemoveAll(skill => !wanted.Contains(skill.ServiceId));
        foreach (var id in wanted.Where(id => employee.Skills.All(skill => skill.ServiceId != id)))
            employee.Skills.Add(new EmployeeSkill { EmployeeId = employeeId, ServiceId = id });
        employee.ScheduleVersion++;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return OperationResult.Ok($"{employee.FullName} için {wanted.Count} hizmet kaydedildi.");
    }

    public async Task<OperationResult> SaveWorkingHoursAsync(int employeeId, IReadOnlyList<WorkingDayForm> days, CancellationToken cancellationToken = default)
    {
        if (!await IsAdminAsync())
            return OperationResult.Forbidden("Bu işlem için yönetici yetkisi gerekir.");

        var errors = ValidateWorkingDays(days);
        if (errors.Count > 0)
            return OperationResult.Rejected(string.Join(" ", errors));

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var employee = await db.Employees.Include(item => item.WorkingHours)
            .SingleOrDefaultAsync(item => item.Id == employeeId, cancellationToken);
        if (employee is null)
            return OperationResult.NotFound("Çalışan bulunamadı.");

        db.WorkingHours.RemoveRange(employee.WorkingHours);
        foreach (var day in days)
        foreach (var range in day.ToRanges())
            db.WorkingHours.Add(new WorkingHour { EmployeeId = employeeId, Day = day.Day, Start = range.Start, End = range.End });
        employee.ScheduleVersion++;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // Bilgi amaçlı: yeni saatlerin dışında kalan ileri tarihli randevular geçerliliğini korur.
        var now = clock.Now;
        var upcoming = await db.Appointments.AsNoTracking()
            .Where(appointment => appointment.EmployeeId == employeeId
                                  && appointment.Status == AppointmentStatus.Active
                                  && appointment.StartAt > now)
            .Select(appointment => new { appointment.StartAt, appointment.EndAt })
            .ToListAsync(cancellationToken);
        var outside = upcoming.Count(appointment =>
        {
            var ranges = days.Where(day => day.Day == appointment.StartAt.DayOfWeek).SelectMany(day => day.ToRanges());
            var start = TimeOnly.FromDateTime(appointment.StartAt);
            var end = TimeOnly.FromDateTime(appointment.EndAt);
            return !ranges.Any(range => range.Start <= start && end <= range.End);
        });

        return OperationResult.Ok(outside == 0
            ? $"{employee.FullName} için çalışma saatleri kaydedildi."
            : $"{employee.FullName} için çalışma saatleri kaydedildi. {outside} ileri tarihli randevu yeni saatlerin dışında kalıyor; bu randevular geçerliliğini korur.");
    }

    public async Task<OperationResult> AddBusySlotAsync(int employeeId, BusySlotForm form, CancellationToken cancellationToken = default)
    {
        if (!await IsAdminAsync())
            return OperationResult.Forbidden("Bu işlem için yönetici yetkisi gerekir.");

        var errors = Validate(form);
        if (form.Date is not { } date)
            return OperationResult.Rejected(errors.Count > 0 ? string.Join(" ", errors) : "Tarih seçin.");

        var start = date.ToDateTime(form.Start);
        var end = date.ToDateTime(form.End);
        if (end <= clock.Now)
            errors.Add("Geçmiş bir zaman dilimi kapatılamaz.");
        if (errors.Count > 0)
            return OperationResult.Rejected(string.Join(" ", errors));

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var employee = await db.Employees.SingleOrDefaultAsync(item => item.Id == employeeId, cancellationToken);
        if (employee is null)
            return OperationResult.NotFound("Çalışan bulunamadı.");

        var conflicts = await db.Appointments.CountAsync(appointment =>
            appointment.EmployeeId == employeeId
            && appointment.Status == AppointmentStatus.Active
            && appointment.StartAt < end && appointment.EndAt > start, cancellationToken);
        if (conflicts > 0)
            return OperationResult.Rejected($"Bu aralıkta {conflicts} aktif randevu var. Kapalı saat randevuyla çakışamaz.");

        var overlaps = await db.BusySlots.AnyAsync(slot =>
            slot.EmployeeId == employeeId && slot.StartAt < end && slot.EndAt > start, cancellationToken);
        if (overlaps)
            return OperationResult.Rejected("Bu aralık mevcut bir kapalı saatle çakışıyor.");

        db.BusySlots.Add(new BusySlot { EmployeeId = employeeId, StartAt = start, EndAt = end, Reason = form.Reason.Trim() });
        employee.ScheduleVersion++;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return OperationResult.Ok($"{SalonFormat.Date(date)} {SalonFormat.Clock(form.Start)}–{SalonFormat.Clock(form.End)} kapatıldı. Bu saatler müşteri takviminde artık çıkmaz.");
    }

    public async Task<OperationResult> DeleteBusySlotAsync(int employeeId, int busySlotId, CancellationToken cancellationToken = default)
    {
        if (!await IsAdminAsync())
            return OperationResult.Forbidden("Bu işlem için yönetici yetkisi gerekir.");

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var slot = await db.BusySlots.Include(item => item.Employee)
            .SingleOrDefaultAsync(item => item.Id == busySlotId && item.EmployeeId == employeeId, cancellationToken);
        if (slot is null)
            return OperationResult.NotFound("Kapalı saat bulunamadı.");

        db.BusySlots.Remove(slot);
        slot.Employee.ScheduleVersion++;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return OperationResult.Ok($"{SalonFormat.Date(DateOnly.FromDateTime(slot.StartAt))} {SalonFormat.Clock(slot.StartAt)}–{SalonFormat.Clock(slot.EndAt)} yeniden açıldı.");
    }

    public static readonly DayOfWeek[] WeekDays =
    [
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
    ];

    internal static List<string> ValidateWorkingDays(IReadOnlyList<WorkingDayForm> days)
    {
        var errors = new List<string>();
        if (days.Select(day => day.Day).Distinct().Count() != days.Count)
            errors.Add("Her gün yalnızca bir kez girilmeli.");

        // Saat kuralları form modelindedir; ekrandaki DataAnnotationsValidator da aynılarını çalıştırır.
        foreach (var day in days)
            errors.AddRange(Validate(day).Select(error => $"{SalonFormat.DayName(day.Day)}: {error}"));

        return errors;
    }

    private static int CategoryIndex(string category)
    {
        var index = Array.IndexOf(ServiceCategories.All, category);
        return index < 0 ? ServiceCategories.All.Length : index;
    }

    private static List<string> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results.Select(result => result.ErrorMessage ?? "Geçersiz değer.").Distinct().ToList();
    }

    private async Task<bool> IsAdminAsync() => (await currentUser.GetAsync()).IsAdmin;

    private async Task EnsureAdminAsync()
    {
        if (!await IsAdminAsync())
            throw new UnauthorizedAccessException("Bu işlem için yönetici yetkisi gerekir.");
    }
}
