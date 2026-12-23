using System.ComponentModel.DataAnnotations;

namespace KuaforRandevu.Data;

public enum AppointmentStatus
{
    Active = 0,
    Cancelled = 1,
    Completed = 2
}

/// <summary>Müşteriye ait randevu. Süre ve ücret onay anındaki değerlerle saklanır.</summary>
public sealed class Appointment
{
    public int Id { get; set; }

    /// <summary>Benzersiz randevu kodu (ör. KFR-7KQ2MX).</summary>
    [MaxLength(20)]
    public string Code { get; set; } = "";

    /// <summary>Kaydın sahibi olan müşteri hesabı.</summary>
    public string CustomerId { get; set; } = "";
    public ApplicationUser Customer { get; set; } = null!;

    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }

    /// <summary>Onay anındaki toplam süre (dakika).</summary>
    public int TotalMinutes { get; set; }

    /// <summary>Onay anındaki toplam ücret.</summary>
    public decimal TotalPrice { get; set; }

    public AppointmentStatus Status { get; set; } = AppointmentStatus.Active;

    [MaxLength(80)]
    public string CustomerName { get; set; } = "";

    [MaxLength(120)]
    public string CustomerEmail { get; set; } = "";

    [MaxLength(10)]
    public string CustomerPhone { get; set; } = "";

    public DateTime CreatedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public List<AppointmentLine> Lines { get; set; } = [];
}

/// <summary>Randevunun hizmet satırı. Hizmetin adı, süresi ve ücreti onay anındaki haliyle kopyalanır.</summary>
public sealed class AppointmentLine
{
    public int Id { get; set; }

    public int AppointmentId { get; set; }
    public Appointment Appointment { get; set; } = null!;

    public int ServiceId { get; set; }
    public SalonService Service { get; set; } = null!;

    [MaxLength(80)]
    public string ServiceName { get; set; } = "";

    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }
}
