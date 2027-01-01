namespace KuaforRandevu.Models;

public enum SlotState
{
    Available,
    Busy,
    Past,
    TooFar,
    Closed
}

public sealed record TimeSlotOption(TimeOnly Start, DateTime StartAt, DateTime EndAt, SlotState State)
{
    public bool IsSelectable => State == SlotState.Available;

    public string StatusText => State switch
    {
        SlotState.Busy => "Dolu",
        SlotState.Past => "Geçti",
        SlotState.TooFar => "Henüz açılmadı",
        SlotState.Closed => "Kapalı",
        _ => "Uygun"
    };
}

/// <summary>Randevu takviminin bir günü: çalışanın o gün çalışıp çalışmadığı ve başlangıç saatleri.</summary>
public sealed record DayAvailability(DateOnly Date, bool Works, IReadOnlyList<TimeSlotOption> Slots)
{
    public IEnumerable<TimeSlotOption> Free => Slots.Where(slot => slot.IsSelectable);

    /// <summary>Boş saat yoksa nedeni; ekranda o günün sütununa yazılır.</summary>
    public string EmptyText =>
        !Works ? "İzinli"
        : Slots.Any(slot => slot.State == SlotState.Busy) ? "Dolu"
        : Slots.Any(slot => slot.State == SlotState.Past) ? "Saatler geçti"
        : Slots.Any(slot => slot.State == SlotState.TooFar) ? "Henüz açılmadı"
        : "Süre sığmıyor";
}

/// <summary>Günün defterinde bir satır: çalışan ve o günkü saatleri.</summary>
public sealed record BoardRow(EmployeeItem Employee, DayAvailability Day);

/// <summary>Defterden seçilen saat. Saat yoksa yalnızca çalışan seçilmiştir.</summary>
public sealed record BoardPick(int EmployeeId, TimeOnly? Start);

/// <summary>Çalışanın bir gündeki çalışma aralığı.</summary>
public sealed record TimeRange(TimeOnly Start, TimeOnly End);

/// <summary>Takvimde dolu olan aralık: kapatılmış saat veya iptal edilmemiş randevu.</summary>
public sealed record Block(DateTime Start, DateTime End);
