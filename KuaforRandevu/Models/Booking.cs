namespace KuaforRandevu.Models;

/// <summary>Müşterinin randevu seçimi: çalışan, başlangıç ve hizmetler.</summary>
public sealed record AppointmentSelection(
    int EmployeeId,
    DateTime StartAt,
    IReadOnlyList<int> ServiceIds);

/// <summary>
/// Onay isteği. Ekranda gösterilen toplam süre ve ücret de gönderilir; sunucu bunları veritabanındaki
/// güncel değerlerle karşılaştırır.
/// </summary>
public sealed record BookingRequest(
    AppointmentSelection Selection,
    CustomerInfo Customer,
    int ExpectedTotalMinutes,
    decimal ExpectedTotalPrice);

public enum BookingOutcome
{
    Success,
    NotAllowed,
    InvalidCustomer,
    InvalidSelection,
    ServicesChanged,
    TotalsChanged,
    EmployeeNotEligible,
    SlotUnavailable,
    CustomerConflict,
    Busy
}

public sealed record BookingResult(BookingOutcome Outcome, string Message, string? Code = null, IReadOnlyList<string>? Errors = null)
{
    public bool Succeeded => Outcome == BookingOutcome.Success;
}
