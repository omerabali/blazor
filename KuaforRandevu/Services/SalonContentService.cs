using System.Text.Json;
using KuaforRandevu.Models;

namespace KuaforRandevu.Services;

/// <summary>Salon tanıtım metni, yorumlar ve galeri. Bunlar iş kaydı değildir; Data/Content altındaki JSON dosyalarından okunur.</summary>
public sealed class SalonContentService(IWebHostEnvironment environment, ILogger<SalonContentService> logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly Lazy<Task<ContentSet>> _content = new(() => LoadAsync(environment.ContentRootPath, logger));

    public async Task<SalonProfile> GetSalonAsync() => (await _content.Value).Salon;

    public async Task<IReadOnlyList<Testimonial>> GetTestimonialsAsync() => (await _content.Value).Testimonials;

    public async Task<IReadOnlyList<GalleryShot>> GetGalleryAsync() => (await _content.Value).Gallery;

    private static async Task<ContentSet> LoadAsync(string contentRoot, ILogger logger)
    {
        var folder = Path.Combine(contentRoot, "Data", "Content");
        var salon = await ReadAsync<SalonProfile>(Path.Combine(folder, "salon.json"), logger) ?? new SalonProfile();
        var quotes = await ReadAsync<List<Testimonial>>(Path.Combine(folder, "testimonials.json"), logger) ?? [];
        var gallery = await ReadAsync<List<GalleryShot>>(Path.Combine(folder, "gallery.json"), logger) ?? [];
        return new ContentSet(salon, quotes, gallery);
    }

    private static async Task<T?> ReadAsync<T>(string path, ILogger logger)
    {
        try
        {
            await using var stream = File.OpenRead(path);
            return await JsonSerializer.DeserializeAsync<T>(stream, Json);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "İçerik dosyası okunamadı: {Path}", path);
            return default;
        }
    }

    private sealed record ContentSet(SalonProfile Salon, IReadOnlyList<Testimonial> Testimonials, IReadOnlyList<GalleryShot> Gallery);
}
