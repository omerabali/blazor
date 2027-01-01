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
    /// <summary>Ekranda gösterilecek fotoğraf; hizmetin kendi görseli yoksa türünün fotoğrafı.</summary>
    public string Photo => string.IsNullOrWhiteSpace(Image) ? ServiceCategories.PhotoOf(Category) : Image;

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

    private static readonly Dictionary<string, string> Photos = new()
    {
        ["Saç"] = "images/gallery/g02.jpg",
        ["Renk"] = "images/gallery/g05.jpg",
        ["Bakım"] = "images/gallery/g08.jpg",
        ["Sakal"] = "images/services/s19.jpg",
        ["El ve cilt"] = "images/gallery/g06.jpg"
    };

    /// <summary>Hizmet türünün fotoğrafı: ana sayfadaki türlerde ve görseli girilmemiş hizmetlerde görünür.</summary>
    public static string PhotoOf(string category) => Photos.GetValueOrDefault(category, Photos["Saç"]);
}
