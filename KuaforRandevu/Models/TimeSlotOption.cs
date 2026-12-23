namespace KuaforRandevu.Models;

public enum SlotState
{
    Available,
    Busy,
    Past,
    Closed
}

public sealed record TimeSlotOption(TimeOnly Start, DateTime StartAt, DateTime EndAt, SlotState State)
{
    public bool IsSelectable => State == SlotState.Available;

    public string StatusText => State switch
    {
        SlotState.Busy => "Dolu",
        SlotState.Past => "Geçti",
        SlotState.Closed => "Kapalı",
        _ => "Uygun"
    };
}

/// <summary>Çalışanın bir gündeki çalışma aralığı.</summary>
public sealed record TimeRange(TimeOnly Start, TimeOnly End);

/// <summary>Takvimde dolu olan aralık: kapatılmış saat veya iptal edilmemiş randevu.</summary>
public sealed record Block(DateTime Start, DateTime End);
