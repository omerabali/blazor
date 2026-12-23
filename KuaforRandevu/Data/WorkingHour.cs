namespace KuaforRandevu.Data;

/// <summary>Çalışanın haftalık çalışma aralığı. Bir güne birden fazla aralık verilebilir (ör. öğle arası).</summary>
public sealed class WorkingHour
{
    public int Id { get; set; }

    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public DayOfWeek Day { get; set; }
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
}
