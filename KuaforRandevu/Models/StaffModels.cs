namespace KuaforRandevu.Models;

/// <summary>Çalışan takviminin bir günü: çalışma aralıkları, kapatılan saatler ve randevular.</summary>
public sealed record StaffDay(
    DateOnly Date,
    IReadOnlyList<TimeRange> WorkingRanges,
    IReadOnlyList<BusySlotView> BusySlots,
    IReadOnlyList<AppointmentView> Appointments);

public sealed record BusySlotView(int Id, int EmployeeId, DateTime StartAt, DateTime EndAt, string Reason);

public sealed record StaffCalendar(
    int EmployeeId,
    string EmployeeName,
    string EmployeeTitle,
    string EmployeeImage,
    IReadOnlyList<StaffDay> Days);
