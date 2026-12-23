using System.ComponentModel.DataAnnotations;

namespace KuaforRandevu.Data;

/// <summary>Salonun sunduğu hizmet (ör. saç kesimi). Pasif hizmetler müşteriye gösterilmez.</summary>
public sealed class SalonService
{
    public int Id { get; set; }

    [MaxLength(80)]
    public string Name { get; set; } = "";

    [MaxLength(40)]
    public string Category { get; set; } = "";

    [MaxLength(300)]
    public string Description { get; set; } = "";

    public int DurationMinutes { get; set; }

    public decimal Price { get; set; }

    [MaxLength(200)]
    public string Image { get; set; } = "";

    [MaxLength(30)]
    public string Tag { get; set; } = "";

    public bool IsActive { get; set; } = true;

    public List<EmployeeSkill> EmployeeSkills { get; set; } = [];
}
