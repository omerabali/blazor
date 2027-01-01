using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace KuaforRandevu.Services;

/// <summary>
/// Müşterinin henüz onaylanmamış seçimleri (hizmetler, çalışan, gün, saat). Kalıcı bir iş kaydı değildir:
/// devre (circuit) boyunca scoped serviste, sayfa yenilenince veya oturum açma yönlendirmesinde kaybolmaması için
/// de tarayıcının sessionStorage alanında şifreli olarak tutulur. Taslak onu hazırlayan hesaba aittir: aynı sekmede
/// başka biri oturum açarsa gösterilmez. Ziyaretçinin taslağı, giriş yapan hesaba geçer.
/// </summary>
public sealed class BookingStateService(
    ProtectedSessionStorage storage, ICurrentUser currentUser, SalonClock clock, ILogger<BookingStateService> logger)
{
    private const string StorageKey = "kuafor.taslak";
    private readonly List<int> _serviceIds = [];
    private Task? _restore;
    private bool _touched;

    public IReadOnlyList<int> SelectedServiceIds => _serviceIds;
    public bool CanAddService => _serviceIds.Count < BookingService.MaxServicesPerAppointment;
    public int? EmployeeId { get; private set; }
    public DateOnly? Date { get; private set; }
    public TimeOnly? StartTime { get; private set; }
    public string? LastCreatedCode { get; private set; }
    public bool IsRestored { get; private set; }

    public event Action? Changed;

    /// <summary>Kaydedilmiş taslağı bir kez okur. Yalnızca etkileşimli işlemeden sonra (OnAfterRender) çağrılmalıdır.</summary>
    public Task RestoreAsync() => _restore ??= RestoreCoreAsync();

    private async Task RestoreCoreAsync()
    {
        try
        {
            var stored = await storage.GetAsync<BookingDraft>(StorageKey);
            if (!_touched && stored.Success && stored.Value is { } draft)
            {
                var userId = (await currentUser.GetAsync()).UserId;
                if (draft.OwnerId is null || draft.OwnerId == userId)
                    Apply(draft);

                // Ziyaretçinin taslağı hesaba bağlanır, başkasının taslağı ise silinir.
                if (draft.OwnerId != userId)
                    await SaveAsync();
            }
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Randevu taslağı okunamadı; boş taslakla devam ediliyor.");
        }
        finally
        {
            IsRestored = true;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Ana sayfadaki defterden seçilen saatle yeni bir taslak başlatır. Ziyaretçi giriş sayfasına yönlendirileceği için
    /// sayfa değişmeden önce kaydın bitmesi beklenmelidir.
    /// </summary>
    public Task StartAsync(int serviceId, int? employeeId, DateOnly date, TimeOnly? startTime = null)
    {
        _serviceIds.Clear();
        _serviceIds.Add(serviceId);
        EmployeeId = employeeId;
        Date = date;
        StartTime = employeeId is null ? null : startTime;
        return CommitAsync();
    }

    /// <summary>
    /// Hizmeti seçime ekler veya çıkarır. Çalışan ve saat burada silinmez: yeni süreye hâlâ uyuyorlarsa kalırlar,
    /// uymuyorlarsa randevu ekranı ikisini de temizler. Sınır doluyken yeni hizmet eklenmez.
    /// </summary>
    public void ToggleService(int serviceId)
    {
        if (!_serviceIds.Remove(serviceId))
        {
            if (!CanAddService)
                return;
            _serviceIds.Add(serviceId);
        }

        Commit();
    }

    public void SetEmployee(int employeeId)
    {
        if (EmployeeId == employeeId)
            return;

        EmployeeId = employeeId;
        StartTime = null;
        Commit();
    }

    public void SetStart(DateOnly date, TimeOnly startTime)
    {
        if (Date == date && StartTime == startTime)
            return;

        Date = date;
        StartTime = startTime;
        Commit();
    }

    public void ClearStart()
    {
        if (StartTime is null)
            return;

        StartTime = null;
        Commit();
    }

    /// <summary>Artık sunulmayan hizmetleri seçimden çıkarır. Değişiklik olduysa true döner.</summary>
    public bool RetainServices(IReadOnlyCollection<int> availableIds)
    {
        if (_serviceIds.RemoveAll(id => !availableIds.Contains(id)) == 0)
            return false;

        Commit();
        return true;
    }

    public void ClearEmployeeIfMissing(IEnumerable<int> eligibleIds)
    {
        if (EmployeeId is not { } employeeId || eligibleIds.Contains(employeeId))
            return;

        EmployeeId = null;
        StartTime = null;
        Commit();
    }

    /// <summary>Randevu kaydedildikten sonra taslağı temizler ve oluşan kodu bir sonraki sayfa için saklar.</summary>
    public void CompleteBooking(string code)
    {
        _serviceIds.Clear();
        EmployeeId = null;
        Date = null;
        StartTime = null;
        LastCreatedCode = code;
        Commit();
    }

    public string? TakeCreatedCode()
    {
        var code = LastCreatedCode;
        LastCreatedCode = null;
        return code;
    }

    private void Apply(BookingDraft draft)
    {
        _serviceIds.Clear();
        _serviceIds.AddRange(draft.ServiceIds.Distinct().Take(BookingService.MaxServicesPerAppointment));
        EmployeeId = draft.EmployeeId;
        Date = draft.Date;
        StartTime = draft.StartTime;

        if (Date is { } date && date < clock.Today)
        {
            Date = null;
            StartTime = null;
        }
    }

    private void Commit() => _ = CommitAsync();

    private Task CommitAsync()
    {
        _touched = true;
        Changed?.Invoke();
        return SaveAsync();
    }

    private async Task SaveAsync()
    {
        try
        {
            var ownerId = (await currentUser.GetAsync()).UserId;
            await storage.SetAsync(StorageKey, new BookingDraft([.. _serviceIds], EmployeeId, Date, StartTime, ownerId));
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Randevu taslağı kaydedilemedi.");
        }
    }

    public sealed record BookingDraft(List<int> ServiceIds, int? EmployeeId, DateOnly? Date, TimeOnly? StartTime, string? OwnerId = null);
}
