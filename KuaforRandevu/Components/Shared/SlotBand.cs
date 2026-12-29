using KuaforRandevu.Models;

namespace KuaforRandevu.Components.Shared;

/// <summary>Art arda gelen boş saatler ekranda tek bir bant olur. Bandın uçları yuvarlak, buçuklar daha hafif yazılır.</summary>
internal static class SlotBand
{
    public static string ClassOf(IReadOnlyList<TimeSlotOption> slots, int index)
    {
        var first = index == 0 || !slots[index - 1].IsSelectable;
        var last = index == slots.Count - 1 || !slots[index + 1].IsSelectable;
        return $"{(first ? " is-first" : null)}{(last ? " is-last" : null)}{(slots[index].Start.Minute == 0 ? null : " is-half")}";
    }

    /// <summary>Bu saatten başlayan randevunun kapladığı yarım saat sayısı.</summary>
    public static int LengthOf(TimeSlotOption slot) =>
        (int)Math.Ceiling((slot.EndAt - slot.StartAt).TotalMinutes / Services.AvailabilityService.StepMinutes);
}
