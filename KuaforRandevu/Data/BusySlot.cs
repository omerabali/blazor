using System.ComponentModel.DataAnnotations;

namespace KuaforRandevu.Data;

/// <summary>Çalışanın takviminde kapatılan zaman dilimi (izin, eğitim, dışarıdan alınmış iş vb.).</summary>
public sealed class BusySlot
{
    public int Id { get; set; }

    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }

    [MaxLength(120)]
    public string Reason { get; set; } = "";
}
