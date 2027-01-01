using KuaforRandevu.Models;

namespace KuaforRandevu.Services;

public enum SlotCheck
{
    Ok,
    InvalidDuration,
    NotOnGrid,
    Past,
    TooFar,
    OutsideSalonHours,
    OutsideWorkingHours,
    Conflict
}

/// <summary>
/// Uygun saat kuralları. Veritabanına dokunmaz; aynı kurallar hem saat listesinde hem de onay anındaki
/// sunucu kontrolünde kullanılır.
/// </summary>
public sealed class AvailabilityService
{
    public static readonly TimeOnly Opens = new(9, 0);
    public static readonly TimeOnly Closes = new(19, 0);
    public const int StepMinutes = 30;

    public static int MaxDurationMinutes => (int)(Closes - Opens).TotalMinutes;

    /// <summary>Randevu alınabilecek ilk gün: günün son başlangıç saati geçtiyse yarın.</summary>
    public static DateOnly FirstDay(DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        return TimeOnly.FromDateTime(now) < Closes.AddMinutes(-StepMinutes) ? today : today.AddDays(1);
    }

    /// <summary>Randevu alınabilecek son gün: ilk günden bir yıl sonrası. Takvim de onay da bu sınırı kullanır.</summary>
    public static DateOnly LastDay(DateOnly firstDay) => firstDay.AddYears(1);

    /// <summary>09:00'dan başlayarak 30 dakikalık başlangıç saatlerini ve her birinin durumunu üretir.</summary>
    public IReadOnlyList<TimeSlotOption> GetSlots(
        DateOnly date,
        int durationMinutes,
        IReadOnlyList<TimeRange> workingRanges,
        IReadOnlyCollection<Block> blocks,
        DateTime now)
    {
        var result = new List<TimeSlotOption>();
        if (durationMinutes <= 0 || durationMinutes > MaxDurationMinutes)
            return result;

        for (var cursor = Opens; cursor < Closes; cursor = cursor.AddMinutes(StepMinutes))
        {
            var start = date.ToDateTime(cursor);
            var end = start.AddMinutes(durationMinutes);
            var check = Check(start, durationMinutes, workingRanges, blocks, now);
            if (check == SlotCheck.OutsideSalonHours)
                break;

            var state = check switch
            {
                SlotCheck.Ok => SlotState.Available,
                SlotCheck.Past => SlotState.Past,
                SlotCheck.Conflict => SlotState.Busy,
                SlotCheck.TooFar => SlotState.TooFar,
                _ => SlotState.Closed
            };
            result.Add(new TimeSlotOption(cursor, start, end, state));
        }

        return result;
    }

    /// <summary>Tek bir başlangıç saatini bütün kurallara göre denetler.</summary>
    public SlotCheck Check(
        DateTime start,
        int durationMinutes,
        IReadOnlyList<TimeRange> workingRanges,
        IReadOnlyCollection<Block> blocks,
        DateTime now)
    {
        if (durationMinutes <= 0 || durationMinutes > MaxDurationMinutes)
            return SlotCheck.InvalidDuration;

        var startClock = TimeOnly.FromDateTime(start);
        var fromOpen = start.TimeOfDay - Opens.ToTimeSpan();
        if (start.Second != 0 || start.Millisecond != 0 || fromOpen.Ticks % TimeSpan.FromMinutes(StepMinutes).Ticks != 0)
            return SlotCheck.NotOnGrid;

        var end = start.AddMinutes(durationMinutes);
        var closesAt = start.Date + Closes.ToTimeSpan();
        if (startClock < Opens || end > closesAt)
            return SlotCheck.OutsideSalonHours;

        if (start <= now)
            return SlotCheck.Past;

        if (DateOnly.FromDateTime(start) > LastDay(FirstDay(now)))
            return SlotCheck.TooFar;

        var endClock = TimeOnly.FromDateTime(end);
        if (!workingRanges.Any(range => range.Start <= startClock && endClock <= range.End))
            return SlotCheck.OutsideWorkingHours;

        // Çakışma kuralı: yeniBaşlangıç < mevcutBitiş ve yeniBitiş > mevcutBaşlangıç
        if (blocks.Any(block => start < block.End && end > block.Start))
            return SlotCheck.Conflict;

        return SlotCheck.Ok;
    }

    public static string Describe(SlotCheck check) => check switch
    {
        SlotCheck.InvalidDuration => "Seçilen hizmetlerin toplam süresi salonun açık kaldığı süreyi aşıyor.",
        SlotCheck.NotOnGrid => "Başlangıç saati 30 dakikalık aralıklardan biri olmalı.",
        SlotCheck.Past => "Geçmiş bir saate randevu alınamaz.",
        SlotCheck.TooFar => "En fazla bir yıl sonrasına randevu alınabilir.",
        SlotCheck.OutsideSalonHours => "Randevu 09:00–19:00 salon saatleri içinde kalmalı.",
        SlotCheck.OutsideWorkingHours => "Randevunun tamamı çalışanın çalışma saatleri içinde kalmalı.",
        SlotCheck.Conflict => "Bu saat çalışanın başka bir randevusu veya kapalı saatiyle çakışıyor.",
        _ => "Saat uygun."
    };

    /// <summary>Seçili hizmetlerin tamamını verebilen çalışanlar.</summary>
    public static IEnumerable<EmployeeItem> Eligible(IEnumerable<EmployeeItem> employees, IReadOnlyCollection<int> serviceIds)
    {
        if (serviceIds.Count == 0)
            return [];

        return employees.Where(employee => serviceIds.All(employee.ServiceIds.Contains));
    }
}
