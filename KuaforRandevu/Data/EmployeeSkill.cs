namespace KuaforRandevu.Data;

/// <summary>Çalışan-hizmet eşleşmesi: çalışanın verebildiği bir hizmet (çoktan çoğa ilişki).</summary>
public sealed class EmployeeSkill
{
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public int ServiceId { get; set; }
    public SalonService Service { get; set; } = null!;
}
