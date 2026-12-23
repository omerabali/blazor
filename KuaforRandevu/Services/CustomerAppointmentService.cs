using System.Data;
using KuaforRandevu.Data;
using KuaforRandevu.Models;
using Microsoft.EntityFrameworkCore;

namespace KuaforRandevu.Services;

/// <summary>
/// Müşterinin kendi randevuları. Her sorgu oturumdaki kullanıcı kimliğiyle süzülür; başka bir müşterinin kaydı
/// kod bilinse bile okunamaz ve değiştirilemez.
/// </summary>
public sealed class CustomerAppointmentService(
    IDbContextFactory<AppDbContext> dbFactory,
    ICurrentUser currentUser,
    SalonClock clock,
    ILogger<CustomerAppointmentService> logger)
{
    public async Task<IReadOnlyList<AppointmentView>> GetMineAsync(CancellationToken cancellationToken = default)
    {
        var user = await currentUser.GetAsync();
        if (!user.IsCustomer || user.UserId is null)
            return [];

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Appointments.AsNoTracking()
            .Where(appointment => appointment.CustomerId == user.UserId)
            .OrderByDescending(appointment => appointment.StartAt)
            .ToView()
            .ToListAsync(cancellationToken);
    }

    public async Task<Access<AppointmentView>> GetMineAsync(string code, CancellationToken cancellationToken = default)
    {
        var user = await currentUser.GetAsync();
        if (!user.IsCustomer || user.UserId is null)
            return Access<AppointmentView>.Forbidden();

        code = AppointmentCodes.Normalize(code);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var owner = await db.Appointments.AsNoTracking()
            .Where(appointment => appointment.Code == code)
            .Select(appointment => appointment.CustomerId)
            .SingleOrDefaultAsync(cancellationToken);

        if (owner is null)
            return Access<AppointmentView>.NotFound();

        if (owner != user.UserId)
        {
            logger.LogWarning("Yetkisiz erişim engellendi: {User} kullanıcısı başka bir müşterinin {Code} randevusunu açmak istedi.",
                user.UserName, code);
            return Access<AppointmentView>.Forbidden();
        }

        var view = await db.Appointments.AsNoTracking()
            .Where(appointment => appointment.Code == code)
            .ToView()
            .SingleAsync(cancellationToken);
        return Access<AppointmentView>.Ok(view);
    }

    /// <summary>Müşteri yalnızca kendi, henüz başlamamış ve aktif randevusunu iptal edebilir.</summary>
    public async Task<OperationResult> CancelAsync(string code, CancellationToken cancellationToken = default)
    {
        var user = await currentUser.GetAsync();
        if (!user.IsCustomer || user.UserId is null)
            return OperationResult.Forbidden("Randevu iptali için müşteri hesabıyla oturum açın.");

        code = AppointmentCodes.Normalize(code);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // Okuma, kural denetimi ve yazma tek işlemdedir; çalışan aynı kaydı aynı anda tamamlarsa yalnızca biri geçer.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var appointment = await db.Appointments.SingleOrDefaultAsync(item => item.Code == code, cancellationToken);
        if (appointment is null)
            return OperationResult.NotFound("Randevu bulunamadı.");

        if (appointment.CustomerId != user.UserId)
        {
            logger.LogWarning("Yetkisiz işlem engellendi: {User} kullanıcısı başka bir müşterinin {Code} randevusunu iptal etmek istedi.",
                user.UserName, code);
            return OperationResult.Forbidden();
        }

        if (appointment.Status == AppointmentStatus.Cancelled)
            return OperationResult.Rejected("Randevu zaten iptal edilmiş.");
        if (appointment.Status == AppointmentStatus.Completed)
            return OperationResult.Rejected("Tamamlanmış randevu iptal edilemez.");
        if (appointment.StartAt <= clock.Now)
            return OperationResult.Rejected("Başlamış veya saati geçmiş randevu iptal edilemez.");

        appointment.Status = AppointmentStatus.Cancelled;
        appointment.CancelledAt = clock.Now;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("Randevu {Code} müşteri tarafından iptal edildi.", code);
        return OperationResult.Ok("Randevu iptal edildi. Bu saat yeniden seçilebilir.");
    }

    /// <summary>Randevu formunu doldurmak için oturumdaki müşterinin profil bilgileri.</summary>
    public async Task<CustomerInfo> GetProfileAsync(CancellationToken cancellationToken = default)
    {
        var user = await currentUser.GetAsync();
        if (user.UserId is null)
            return new CustomerInfo();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var profile = await db.Users.AsNoTracking()
            .Where(account => account.Id == user.UserId)
            .Select(account => new { account.FullName, account.Email, account.PhoneNumber })
            .SingleOrDefaultAsync(cancellationToken);

        return profile is null
            ? new CustomerInfo()
            : new CustomerInfo { FullName = profile.FullName, Email = profile.Email ?? "", Phone = profile.PhoneNumber ?? "" };
    }

    public static bool CanCancel(AppointmentView appointment, DateTime now) =>
        appointment.IsActive && appointment.StartAt > now;
}
