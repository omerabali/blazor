using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace KuaforRandevu.Data;

/// <summary>Oturum açan kişi. Müşteri, çalışan veya yönetici olabilir; rolü Identity rolleriyle belirlenir.</summary>
public sealed class ApplicationUser : IdentityUser
{
    [PersonalData]
    [MaxLength(80)]
    public string FullName { get; set; } = "";

    /// <summary>Kullanıcı bir personel hesabıysa bağlı olduğu çalışan kaydı.</summary>
    public Employee? Employee { get; set; }

    /// <summary>Müşterinin aldığı randevular.</summary>
    public List<Appointment> Appointments { get; set; } = [];
}
