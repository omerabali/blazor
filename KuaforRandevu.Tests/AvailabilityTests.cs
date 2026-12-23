using KuaforRandevu.Models;
using KuaforRandevu.Services;

namespace KuaforRandevu.Tests;

public class AvailabilityTests
{
    private static readonly DateOnly Day = new(2027, 1, 5);
    private static readonly DateTime Morning = new(2027, 1, 5, 7, 0, 0);
    private static readonly TimeRange[] FullDay = [new(new(9, 0), new(19, 0))];
    private readonly AvailabilityService _availability = new();

    private static DateTime At(int hour, int minute = 0) => Day.ToDateTime(new TimeOnly(hour, minute));

    [Fact]
    public void Mevcut_10_00_11_30_randevusu_11_00_baslangicini_reddeder_11_30u_kabul_eder()
    {
        Block[] existing = [new(At(10), At(11, 30))];

        Assert.Equal(SlotCheck.Conflict, _availability.Check(At(11), 30, FullDay, existing, Morning));
        Assert.Equal(SlotCheck.Ok, _availability.Check(At(11, 30), 30, FullDay, existing, Morning));
        // Bitişi tam başlangıca denk gelen randevu çakışmaz.
        Assert.Equal(SlotCheck.Ok, _availability.Check(At(9, 30), 30, FullDay, existing, Morning));
        Assert.Equal(SlotCheck.Conflict, _availability.Check(At(9, 30), 60, FullDay, existing, Morning));
    }

    [Theory]
    [InlineData(10, 15)]
    [InlineData(10, 45)]
    [InlineData(8, 30)]
    public void Baslangic_30_dakikalik_izgarada_olmali(int hour, int minute)
    {
        var result = _availability.Check(At(hour, minute), 30, FullDay, [], Morning);
        Assert.NotEqual(SlotCheck.Ok, result);
    }

    [Fact]
    public void Randevunun_tamami_salon_saatlerine_sigmali()
    {
        Assert.Equal(SlotCheck.Ok, _availability.Check(At(18, 30), 30, FullDay, [], Morning));
        Assert.Equal(SlotCheck.OutsideSalonHours, _availability.Check(At(18, 30), 60, FullDay, [], Morning));
        Assert.Equal(SlotCheck.InvalidDuration, _availability.Check(At(9), 11 * 60, FullDay, [], Morning));
    }

    [Fact]
    public void Randevu_calisanin_tek_bir_calisma_araligina_sigmali()
    {
        TimeRange[] withBreak = [new(new(10, 0), new(13, 0)), new(new(14, 0), new(19, 0))];

        Assert.Equal(SlotCheck.OutsideWorkingHours, _availability.Check(At(9, 30), 30, withBreak, [], Morning));
        Assert.Equal(SlotCheck.Ok, _availability.Check(At(12, 30), 30, withBreak, [], Morning));
        Assert.Equal(SlotCheck.OutsideWorkingHours, _availability.Check(At(12, 30), 60, withBreak, [], Morning));
        Assert.Equal(SlotCheck.OutsideWorkingHours, _availability.Check(At(13), 30, withBreak, [], Morning));
        Assert.Equal(SlotCheck.Ok, _availability.Check(At(14), 30, withBreak, [], Morning));
    }

    [Fact]
    public void Gecmis_saat_secilemez()
    {
        var noon = Day.ToDateTime(new TimeOnly(12, 0));
        Assert.Equal(SlotCheck.Past, _availability.Check(At(11, 30), 30, FullDay, [], noon));
        Assert.Equal(SlotCheck.Past, _availability.Check(At(12), 30, FullDay, [], noon));
        Assert.Equal(SlotCheck.Ok, _availability.Check(At(12, 30), 30, FullDay, [], noon));
    }

    [Fact]
    public void Saat_listesi_dolu_gecmis_ve_kapali_durumlarini_gosterir()
    {
        TimeRange[] afternoon = [new(new(12, 0), new(19, 0))];
        Block[] existing = [new(At(14), At(15))];
        var now = Day.ToDateTime(new TimeOnly(12, 10));

        var slots = _availability.GetSlots(Day, 60, afternoon, existing, now);

        Assert.Equal(new TimeOnly(9, 0), slots[0].Start);
        Assert.Equal(new TimeOnly(18, 0), slots[^1].Start); // 60 dakikalık son başlangıç 18:00
        Assert.All(slots, slot => Assert.Equal(0, slot.Start.Minute % 30));
        Assert.Equal(SlotState.Past, slots.Single(slot => slot.Start == new TimeOnly(12, 0)).State);
        Assert.Equal(SlotState.Busy, slots.Single(slot => slot.Start == new TimeOnly(13, 30)).State);
        Assert.Equal(SlotState.Busy, slots.Single(slot => slot.Start == new TimeOnly(14, 30)).State);
        Assert.Equal(SlotState.Available, slots.Single(slot => slot.Start == new TimeOnly(15, 0)).State);
        Assert.Equal(SlotState.Available, slots.Single(slot => slot.Start == new TimeOnly(13, 0)).State);

        // Henüz geçmemiş ama çalışanın mesaisi dışında kalan saatler "Kapalı" görünür.
        var early = _availability.GetSlots(Day, 60, afternoon, existing, Morning);
        Assert.Equal(SlotState.Closed, early.Single(slot => slot.Start == new TimeOnly(9, 0)).State);
        Assert.Equal(SlotState.Available, early.Single(slot => slot.Start == new TimeOnly(12, 0)).State);
    }

    [Fact]
    public void Calisan_secilen_hizmetlerin_tamamini_vermeli()
    {
        EmployeeItem[] employees =
        [
            new(1, "Ayşe", "", "", "", 1, new HashSet<int> { 1, 2 }),
            new(2, "Mehmet", "", "", "", 1, new HashSet<int> { 1, 3 })
        ];

        Assert.Equal([1, 2], AvailabilityService.Eligible(employees, [1]).Select(e => e.Id));
        Assert.Equal([1], AvailabilityService.Eligible(employees, [1, 2]).Select(e => e.Id));
        Assert.Empty(AvailabilityService.Eligible(employees, [2, 3]));
        Assert.Empty(AvailabilityService.Eligible(employees, []));
    }
}
