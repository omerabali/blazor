using System.Net;
using System.Text.RegularExpressions;
using KuaforRandevu.Components.Shared;
using KuaforRandevu.Models;
using KuaforRandevu.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using static KuaforRandevu.Tests.TestDatabase;

namespace KuaforRandevu.Tests;

/// <summary>Ana sayfadaki ve randevu ekranlarındaki "tarak" çizimleri: dişler gerçek boş saatleri göstermeli.</summary>
public class DayCombTests
{
    // Testteki Salı günü Ayşe 09:00–19:00, Mehmet 10:00–13:00 ve 14:00–19:00 çalışır.
    private const int At0900 = 0;
    private const int At1000 = 2;
    private const int At1300 = 8;
    private const int At1400 = 10;
    private const int At1430 = 11;
    private const int At1500 = 12;
    private const int At1830 = 19;

    [Fact]
    public async Task Her_yarim_saatte_calisan_kisi_sayilir()
    {
        await using var database = await CreateAsync();

        var counts = await database.Schedule().GetFreeStaffCountsAsync(Tuesday);

        Assert.Equal(20, counts.Count);
        Assert.Equal(1, counts[At0900]);
        Assert.Equal(2, counts[At1000]);
        Assert.Equal(1, counts[At1300]); // Mehmet molada
        Assert.Equal(2, counts[At1400]);
        Assert.Equal(2, counts[At1830]);
    }

    [Fact]
    public async Task Izinli_calisan_sayilmaz()
    {
        await using var database = await CreateAsync();

        var sunday = await database.Schedule().GetFreeStaffCountsAsync(new DateOnly(2027, 1, 10));

        Assert.Equal(0, sunday[At0900]);
        Assert.Equal(1, sunday[At1000]);
    }

    [Fact]
    public async Task Randevu_ve_kapali_saat_duser_iptal_edilen_randevu_geri_gelir()
    {
        await using var database = await CreateAsync();
        var customer = TestUser.Customer(CustomerA);
        var booked = await database.Booking(customer).BookAsync(Request(Ayse, At(Tuesday, 10), Cut));
        var closed = await database.Admin(TestUser.Admin())
            .AddBusySlotAsync(Mehmet, new BusySlotForm { Date = Tuesday, Start = new(14, 0), End = new(15, 0) });
        Assert.True(closed.Succeeded);

        var counts = await database.Schedule().GetFreeStaffCountsAsync(Tuesday);
        Assert.Equal(1, counts[At1000]);
        Assert.Equal(1, counts[At1400]);
        Assert.Equal(1, counts[At1430]);
        Assert.Equal(2, counts[At1500]);

        await database.Customers(customer).CancelAsync(booked.Code!);
        counts = await database.Schedule().GetFreeStaffCountsAsync(Tuesday);
        Assert.Equal(2, counts[At1000]);
    }

    [Theory]
    [InlineData(8, 0, "Açılışta 1 çalışan boş", 0, 0)]
    [InlineData(13, 10, "Şu an 9 çalışan boş", 8, 1)]
    public async Task Gunun_taragi_simdiki_saati_gosterir(int hour, int minute, string caption, int past, int current)
    {
        var html = await RenderAsync<SalonDayComb>(new()
        {
            [nameof(SalonDayComb.Date)] = Tuesday,
            [nameof(SalonDayComb.Counts)] = Enumerable.Range(1, 20).ToArray(),
            [nameof(SalonDayComb.Now)] = At(Tuesday, hour, minute)
        });

        Assert.Contains("Bugün, 5 Ocak Salı.", html);
        Assert.Contains(caption, Regex.Replace(html, "<[^>]+>", ""));
        Assert.Equal(past, Count(html, "is-past"));
        Assert.Equal(current, Count(html, "is-now"));
    }

    [Fact]
    public async Task Salon_kapaninca_tarak_yarini_gosterir()
    {
        var html = await RenderAsync<SalonDayComb>(new()
        {
            [nameof(SalonDayComb.Date)] = Tuesday,
            [nameof(SalonDayComb.Counts)] = new int[20],
            [nameof(SalonDayComb.Now)] = At(Tuesday.AddDays(-1), 21)
        });

        Assert.Contains("Yarın, 5 Ocak Salı.", html);
        Assert.Equal(0, Count(html, "is-now"));
        Assert.Equal(20, Count(html, "is-none"));
    }

    [Fact]
    public async Task Calisanin_gununde_randevu_mola_ve_kapali_saat_ayri_gorunur()
    {
        var html = await RenderAsync<DayComb>(new()
        {
            [nameof(DayComb.Date)] = Tuesday,
            [nameof(DayComb.Working)] = new TimeRange[] { new(new(10, 0), new(13, 0)), new(new(14, 0), new(19, 0)) },
            [nameof(DayComb.Booked)] = new[] { Between(11, 13) },
            [nameof(DayComb.Closed)] = new[] { Between(16, 17) },
            [nameof(DayComb.Now)] = At(Tuesday, 11)
        });

        Assert.Equal(4, Count(html, "is-booked"));
        Assert.Equal(6, Count(html, "is-closed")); // 09:00–10:00, 13:00–14:00 ve 16:00–17:00
        Assert.Equal(2, Count(html, "is-past"));   // 10:00 ve 10:30
        Assert.Equal(8, Count(html, "is-free"));
    }

    private static Block Between(int from, int to) =>
        new(At(Tuesday, from), At(Tuesday, to));

    private static int Count(string html, string cssClass) => Regex.Matches(html, $@"class=""[^""]*\b{cssClass}\b").Count;

    /// <summary>Bileşeni tarayıcı olmadan HTML'e çevirir.</summary>
    private static async Task<string> RenderAsync<TComponent>(Dictionary<string, object?> parameters) where TComponent : IComponent
    {
        await using var services = new ServiceCollection().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<TComponent>(ParameterView.FromDictionary(parameters));
            return WebUtility.HtmlDecode(output.ToHtmlString());
        });
    }
}
