using System.ComponentModel.DataAnnotations;

namespace KuaforRandevu.Data;

/// <summary>Salon çalışanı. Personel hesabı (UserId) ile oturum açar ve yalnızca kendi takvimini görür.</summary>
public sealed class Employee
{
    public int Id { get; set; }

    [MaxLength(80)]
    public string FullName { get; set; } = "";

    [MaxLength(60)]
    public string Title { get; set; } = "";

    [MaxLength(200)]
    public string Image { get; set; } = "";

    [MaxLength(400)]
    public string Bio { get; set; } = "";

    public int Years { get; set; }

    /// <summary>Personel hesabı. Hesabı olmayan çalışan da randevu alabilir ama takvime giriş yapamaz.</summary>
    public string? UserId { get; set; }

    public ApplicationUser? User { get; set; }

    /// <summary>
    /// Takvim sürümü. Randevu, dolu saat veya çalışma saati değiştiğinde artırılır ve eşzamanlılık belirteci olarak
    /// kullanılır: aynı çalışana aynı anda gelen iki kayıttan yalnızca biri bu değeri güncelleyebilir.
    /// </summary>
    [ConcurrencyCheck]
    public int ScheduleVersion { get; set; }

    public List<EmployeeSkill> Skills { get; set; } = [];
    public List<WorkingHour> WorkingHours { get; set; } = [];
    public List<BusySlot> BusySlots { get; set; } = [];
    public List<Appointment> Appointments { get; set; } = [];
}
