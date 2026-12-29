namespace KuaforRandevu.Models;

/// <summary>Müşteri ekranlarında gösterilen hizmet bilgisi.</summary>
public sealed record ServiceItem(
    int Id,
    string Name,
    string Category,
    string Description,
    int DurationMinutes,
    decimal Price,
    string Image,
    string Tag,
    bool IsActive)
{
    /// <summary>Öne çıkanlar: önce "Popüler" etiketliler, yetmezse sıradaki hizmetler.</summary>
    public static IEnumerable<ServiceItem> Featured(IEnumerable<ServiceItem> services, int count) =>
        services.OrderByDescending(service => service.Tag == "Popüler").Take(count);
}

/// <summary>Müşteri ekranlarında gösterilen çalışan bilgisi ve verebildiği aktif hizmetler.</summary>
public sealed record EmployeeItem(
    int Id,
    string FullName,
    string Title,
    string Image,
    string Bio,
    int Years,
    IReadOnlySet<int> ServiceIds);

public static class ServiceCategories
{
    public static readonly string[] All = ["Saç", "Renk", "Bakım", "Sakal", "El ve cilt"];
}
