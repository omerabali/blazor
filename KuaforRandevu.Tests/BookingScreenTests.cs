using System.Net;
using System.Text.RegularExpressions;
using KuaforRandevu.Components.Shared;
using KuaforRandevu.Models;
using KuaforRandevu.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

namespace KuaforRandevu.Tests;

/// <summary>Randevu ekranının parçaları: yalnızca uygun olan seçilebilmeli, durumu yazıyla da okunmalı.</summary>
public class BookingScreenTests
{
    private static readonly DateOnly Today = new(2026, 12, 24); // Perşembe

    private static readonly EmployeeItem[] Employees =
    [
        new(1, "Ayşe Yılmaz", "Kıdemli stilist", "images/ayse.jpg", "", 8, new HashSet<int> { 1, 2 }),
        new(2, "Mehmet Demir", "Berber", "images/mehmet.jpg", "", 5, new HashSet<int> { 1, 3 })
    ];

    [Fact]
    public async Task Takvimde_yalnizca_bos_saatler_dugme_olur()
    {
        var html = await RenderWeekAsync(new TimeOnly(10, 0),
            Slot(9, 0, SlotState.Past), Slot(9, 30, SlotState.Busy), Slot(10, 0), Slot(10, 30), Slot(18, 30, SlotState.Closed));

        Assert.Equal(
        [
            new("24 Aralık Perşembe 10:00", Disabled: false, Pressed: true),
            new("24 Aralık Perşembe 10:30", Disabled: false, Pressed: false)
        ], Buttons(html, "slot"));
        Assert.Equal([new("Devam et", Disabled: false, Pressed: false)], Buttons(html, "continue"));
        Assert.Contains("24–30 Aralık 2026", html);
        Assert.Contains(">2 boş saat<", html);
    }

    [Fact]
    public async Task Bos_saati_olmayan_gunun_nedeni_yazilir()
    {
        var html = await RenderWeekAsync(null, Slot(9, 0, SlotState.Busy), Slot(9, 30, SlotState.Past));

        Assert.Empty(Buttons(html, "slot"));
        Assert.Contains("Bu yedi günde boş saat yok.", html);
        Assert.Contains(">Dolu<", html);
        Assert.Equal(6, Regex.Matches(html, ">İzinli<").Count);
    }

    [Fact]
    public async Task Secilen_randevu_bitisine_kadar_tek_blok_olur()
    {
        // 90 dakikalık iş 10:00'da başlar; 10:30 ve 11:00 onun altında kalır, 11:30 boştur.
        var html = await RenderWeekAsync(new TimeOnly(10, 0),
            Slot(9, 30, minutes: 90), Slot(10, 0, minutes: 90), Slot(10, 30, minutes: 90), Slot(11, 0, minutes: 90), Slot(11, 30, minutes: 90));

        Assert.Contains("– 11:30", html);
        Assert.Equal(["24 Aralık Perşembe 10:30", "24 Aralık Perşembe 11:00"], Buttons(html, "is-covered").Select(button => button.Label));
        Assert.Equal(["24 Aralık Perşembe 10:00"], Buttons(html, "slot").Where(button => button.Pressed).Select(button => button.Label));
    }

    [Fact]
    public async Task Ilk_haftadan_geriye_gidilemez()
    {
        Assert.Equal(
        [
            new("Önceki 7 gün", Disabled: true, Pressed: false),
            new("Sonraki 7 gün", Disabled: false, Pressed: false)
        ], Buttons(await RenderWeekAsync(null, Slot(9, 0)), "square"));
    }

    [Fact]
    public async Task Calisan_listesinde_yalnizca_hizmetlerin_tamamini_verenler_gorunur()
    {
        var both = await RenderEmployeesAsync(selectedId: 2, 1);
        Assert.Equal(
        [
            new("Ayşe Yılmaz Kıdemli stilist", Disabled: false, Pressed: false),
            new("Mehmet Demir Berber", Disabled: false, Pressed: true)
        ], Buttons(both, "person"));

        var none = await RenderEmployeesAsync(selectedId: null, 2, 3);
        Assert.Empty(Buttons(none, "person"));
        Assert.Contains("Seçilen hizmetlerin tümünü veren çalışan yok.", none);
    }

    [Fact]
    public async Task Calisan_kartinda_ilk_bos_saati_yazar()
    {
        var html = await RenderAsync<EmployeeSelector>(new()
        {
            [nameof(EmployeeSelector.Employees)] = Employees,
            [nameof(EmployeeSelector.RequiredServiceIds)] = new[] { 1 },
            [nameof(EmployeeSelector.FirstFree)] = new Dictionary<int, DateTime?> { [1] = Today.ToDateTime(new TimeOnly(14, 30)), [2] = null },
            [nameof(EmployeeSelector.Today)] = Today
        });

        Assert.Equal(["Ayşe Yılmaz ilk boş saati bugün 14:30", "Mehmet Demir Boş saati yok"], Buttons(html, "person").Select(button => button.Label));
    }

    [Fact]
    public async Task Gunun_defteri_bos_saatleri_kisi_kisi_gosterir()
    {
        var html = await RenderBoardAsync(new TimeOnly(10, 10),
            new BoardRow(Employees[0], new DayAvailability(Today, true, [Slot(9, 30, SlotState.Past), Slot(10, 30), Slot(11, 0, SlotState.Busy), Slot(11, 30)])),
            new BoardRow(Employees[1], new DayAvailability(Today, false, [])));

        Assert.Equal(["Ayşe Yılmaz, 10:30", "Ayşe Yılmaz, 11:30"], Buttons(html, "slot").Select(button => button.Label));
        Assert.Contains(">İzinli<", html);
        Assert.Contains(">Şimdi<", html);

        // Geçmiş saatler yer tutmaz: çizelge 10:00'dan başlar. "Şimdi" etiketinin altına düşen 10:00 ayrıca yazılmaz.
        Assert.Contains(">11:00<", html);
        Assert.DoesNotContain(">09:00<", html);
        Assert.DoesNotContain(">10:00<", html);
    }

    [Fact]
    public async Task Gunun_defteri_kalabalikta_ilk_alti_kisiyi_gosterir()
    {
        var rows = Enumerable.Range(1, 8)
            .Select(id => new BoardRow(Employees[0] with { Id = id }, new DayAvailability(Today, true, [Slot(10, 0)])))
            .ToArray();

        var html = await RenderBoardAsync(now: null, rows);

        Assert.Equal(6, Buttons(html, "slot").Count);
        Assert.Equal(["2 kişiyi daha göster"], Buttons(html, "all").Select(button => button.Label));
        Assert.DoesNotContain(">Şimdi<", html);
    }

    [Fact]
    public async Task Hizmet_listesi_secili_hizmetin_turuyle_acilir()
    {
        var html = await RenderServicesAsync([12], Service(1, "Saç"), Service(2, "Saç"), Service(12, "Renk"));

        Assert.Equal(["Saç", "Renk 1 seçili"], Buttons(html, "tab").Select(button => button.Label));
        Assert.Contains("Hizmet 12", html);
        Assert.DoesNotContain("Hizmet 1<", html);
        Assert.Single(Regex.Matches(html, "<input[^>]*checked"));
    }

    [Fact]
    public async Task Sekiz_hizmetten_sonra_yenisi_isaretlenemez()
    {
        var services = Enumerable.Range(1, 10).Select(id => Service(id, "Saç")).ToArray();

        var html = await RenderServicesAsync([1, 2, 3, 4, 5, 6, 7, 8], services);

        var boxes = Regex.Matches(html, "<input[^>]*>").Select(match => match.Value).ToList();
        Assert.Equal(10, boxes.Count);
        Assert.All(boxes.Take(8), box => Assert.DoesNotContain("disabled", box));
        Assert.All(boxes.Skip(8), box => Assert.Contains("disabled", box));
    }

    [Fact]
    public async Task Ozet_bitis_saatini_ve_toplami_yazar()
    {
        var html = await RenderAsync<AppointmentSummary>(new()
        {
            [nameof(AppointmentSummary.Services)] = new[] { Service(1, "Saç"), Service(2, "Saç") },
            [nameof(AppointmentSummary.Employee)] = Employees[0],
            [nameof(AppointmentSummary.Date)] = Today,
            [nameof(AppointmentSummary.Start)] = new TimeOnly(10, 30),
            [nameof(AppointmentSummary.TotalMinutes)] = 60,
            [nameof(AppointmentSummary.TotalPrice)] = 900m
        });

        Assert.Contains("24 Aralık Perşembe", html);
        Assert.Contains("10:30–11:30", html);
        Assert.Contains("Ayşe Yılmaz ile", html);
        Assert.Contains("900 ₺", html);
    }

    [Fact]
    public async Task Taslak_giris_sayfasina_gidip_donunce_kaybolmaz()
    {
        var browser = new FakeBrowser();
        await browser.NewState().StartAsync(serviceId: 7, employeeId: 3, Today.AddDays(2));

        // Girişten sonra yeni bir bağlantı kurulur; taslak tarayıcıdan okunur.
        var restored = browser.NewState();
        await restored.RestoreAsync();

        Assert.Equal([7], restored.SelectedServiceIds);
        Assert.Equal(3, restored.EmployeeId);
        Assert.Equal(Today.AddDays(2), restored.Date);
        Assert.Null(restored.StartTime);
    }

    [Fact]
    public async Task Defterden_secilen_saat_taslaga_yazilir()
    {
        var browser = new FakeBrowser();
        await browser.NewState().StartAsync(serviceId: 7, employeeId: 3, Today.AddDays(1), new TimeOnly(15, 30));

        var restored = browser.NewState();
        await restored.RestoreAsync();

        Assert.Equal(3, restored.EmployeeId);
        Assert.Equal(Today.AddDays(1), restored.Date);
        Assert.Equal(new TimeOnly(15, 30), restored.StartTime);
    }

    [Fact]
    public async Task Hizmet_eklenince_calisan_ve_saat_secili_kalir_calisan_degisince_saat_birakilir()
    {
        var state = new FakeBrowser().NewState();
        await state.StartAsync(serviceId: 1, employeeId: 1, Today);
        state.SetStart(Today, new TimeOnly(10, 0));

        state.ToggleService(2);
        Assert.Equal([1, 2], state.SelectedServiceIds);
        Assert.Equal(new TimeOnly(10, 0), state.StartTime);

        state.SetEmployee(2);
        Assert.Null(state.StartTime);
        Assert.Equal(Today, state.Date);
    }

    [Fact]
    public async Task Sekiz_hizmet_seciliyken_dokuzuncusu_eklenmez_ama_secim_kaldirilabilir()
    {
        var browser = new FakeBrowser();
        var state = browser.NewState();
        for (var id = 1; id <= BookingService.MaxServicesPerAppointment + 1; id++)
            state.ToggleService(id);

        Assert.Equal(Enumerable.Range(1, 8), state.SelectedServiceIds);
        Assert.False(state.CanAddService);

        state.ToggleService(1);
        state.ToggleService(9);
        Assert.Equal(Enumerable.Range(2, 8), state.SelectedServiceIds);

        var restored = browser.NewState();
        await restored.RestoreAsync();
        Assert.Equal(Enumerable.Range(2, 8), restored.SelectedServiceIds);
    }

    private static ServiceItem Service(int id, string category) =>
        new(id, $"Hizmet {id}", category, "", 30, 450m, "", "", true);

    private static TimeSlotOption Slot(int hour, int minute, SlotState state = SlotState.Available, int minutes = 30)
    {
        var start = Today.ToDateTime(new TimeOnly(hour, minute));
        return new TimeSlotOption(new TimeOnly(hour, minute), start, start.AddMinutes(minutes), state);
    }

    private static Task<string> RenderBoardAsync(TimeOnly? now, params BoardRow[] rows) =>
        RenderAsync<DayBoard>(new() { [nameof(DayBoard.Rows)] = rows, [nameof(DayBoard.Now)] = now });

    /// <summary>İlk gününde verilen saatler olan, kalan altı günü izinli bir hafta.</summary>
    private static Task<string> RenderWeekAsync(TimeOnly? selected, params TimeSlotOption[] slots) =>
        RenderAsync<AppointmentCalendar>(new()
        {
            [nameof(AppointmentCalendar.Days)] = Enumerable.Range(0, 7)
                .Select(index => new DayAvailability(Today.AddDays(index), index == 0, index == 0 ? slots : []))
                .ToList(),
            [nameof(AppointmentCalendar.FirstDay)] = Today,
            [nameof(AppointmentCalendar.Today)] = Today,
            [nameof(AppointmentCalendar.SelectedDate)] = Today,
            [nameof(AppointmentCalendar.SelectedStart)] = selected
        });

    private static Task<string> RenderEmployeesAsync(int? selectedId, params int[] serviceIds) =>
        RenderAsync<EmployeeSelector>(new()
        {
            [nameof(EmployeeSelector.Employees)] = Employees,
            [nameof(EmployeeSelector.RequiredServiceIds)] = serviceIds,
            [nameof(EmployeeSelector.SelectedId)] = selectedId
        });

    private static Task<string> RenderServicesAsync(int[] selectedIds, params ServiceItem[] services) =>
        RenderAsync<ServiceSelector>(new()
        {
            [nameof(ServiceSelector.Services)] = services,
            [nameof(ServiceSelector.SelectedIds)] = selectedIds,
            [nameof(ServiceSelector.Compact)] = true
        });

    [Fact]
    public async Task Taslak_ayni_sekmede_giris_yapan_baska_musteriye_gecmez()
    {
        var browser = new FakeBrowser();
        await browser.NewState().StartAsync(serviceId: 1, employeeId: 2, Today, new TimeOnly(10, 0));

        // Ziyaretçinin seçimi, giriş yapan ilk müşteriye geçer.
        var first = browser.NewState(TestUser.Customer("musteri-a"));
        await first.RestoreAsync();
        Assert.Equal([1], first.SelectedServiceIds);
        Assert.Equal(new TimeOnly(10, 0), first.StartTime);

        // O müşteri çıkınca seçim ne ziyaretçiye ne de sıradaki müşteriye görünür.
        foreach (var next in new ICurrentUser[] { TestUser.Anonymous(), TestUser.Customer("musteri-b") })
        {
            var state = browser.NewState(next);
            await state.RestoreAsync();
            Assert.Empty(state.SelectedServiceIds);
            Assert.Null(state.EmployeeId);
            Assert.Null(state.StartTime);
        }
    }

    [Fact]
    public async Task Gorselsiz_hizmette_turunun_fotografi_gosterilir()
    {
        var html = await RenderAsync<ServiceSelector>(new()
        {
            [nameof(ServiceSelector.Services)] = new[] { Service(1, "Renk") with { Image = "" } }
        });

        Assert.Contains($"src=\"{ServiceCategories.PhotoOf("Renk")}\"", html);
        Assert.DoesNotContain("src=\"\"", html);
    }

    private sealed record ButtonInfo(string Label, bool Disabled, bool Pressed);

    /// <summary>Verilen sınıftaki düğmeler; ekran okuyucunun okuyacağı adla birlikte.</summary>
    private static List<ButtonInfo> Buttons(string html, string cssClass) =>
        Regex.Matches(html, "<button(?<attributes>[^>]*)>(?<content>.*?)</button>", RegexOptions.Singleline)
            .Where(match => Regex.IsMatch(match.Groups["attributes"].Value, $@"class=""(?:[^""]*\s)?{cssClass}[\s""]"))
            .Select(match =>
            {
                var attributes = match.Groups["attributes"].Value;
                var label = Regex.Match(attributes, @"aria-label=""([^""]*)""");
                var text = Regex.Replace(match.Groups["content"].Value, @"<[^>]+>|\s+", " ");
                return new ButtonInfo(
                    label.Success ? label.Groups[1].Value : Regex.Replace(text, @"\s+(?=,)|(?<=\s)\s+", "").Trim(),
                    Regex.IsMatch(attributes, @"\sdisabled(?=[\s=]|$)"),
                    attributes.Contains(@"aria-pressed=""true""", StringComparison.Ordinal));
            })
            .ToList();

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

    /// <summary>Tek bir tarayıcı sekmesinin sessionStorage alanı; her NewState çağrısı yeni bir bağlantıdır.</summary>
    private sealed class FakeBrowser : IJSRuntime
    {
        private readonly Dictionary<string, string> _items = [];
        private readonly EphemeralDataProtectionProvider _protection = new();

        public BookingStateService NewState(ICurrentUser? user = null) =>
            new(new ProtectedSessionStorage(this, _protection), user ?? TestUser.Anonymous(), new SalonClock(new TestClock(Today.ToDateTime(new TimeOnly(9, 0)))),
                NullLogger<BookingStateService>.Instance);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            var key = (string)args![0]!;
            if (identifier == "sessionStorage.setItem")
                _items[key] = (string)args[1]!;
            return identifier == "sessionStorage.getItem" && _items.TryGetValue(key, out var value)
                ? ValueTask.FromResult((TValue)(object)value)
                : ValueTask.FromResult(default(TValue)!);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            InvokeAsync<TValue>(identifier, args);
    }
}
