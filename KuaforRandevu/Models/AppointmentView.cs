using KuaforRandevu.Data;

namespace KuaforRandevu.Models;

public sealed record AppointmentLineView(int ServiceId, string Name, int DurationMinutes, decimal Price);

/// <summary>Randevunun ekranlarda gösterilen hali.</summary>
public sealed record AppointmentView(
    string Code,
    int EmployeeId,
    string EmployeeName,
    string EmployeeTitle,
    string EmployeeImage,
    DateTime StartAt,
    DateTime EndAt,
    int TotalMinutes,
    decimal TotalPrice,
    AppointmentStatus Status,
    string CustomerName,
    string CustomerEmail,
    string CustomerPhone,
    DateTime CreatedAt,
    DateTime? CancelledAt,
    DateTime? CompletedAt,
    IReadOnlyList<AppointmentLineView> Lines)
{
    public string ServiceNames => Lines.Count == 0 ? "Salon randevusu" : string.Join(", ", Lines.Select(line => line.Name));

    public bool IsCancelled => Status == AppointmentStatus.Cancelled;
    public bool IsCompleted => Status == AppointmentStatus.Completed;
    public bool IsActive => Status == AppointmentStatus.Active;
}

public enum AccessStatus
{
    Ok,
    NotFound,
    Forbidden
}

/// <summary>Bir kaydı okuma denemesinin sonucu. Sahibi olmayan kullanıcı <see cref="AccessStatus.Forbidden"/> alır.</summary>
public sealed record Access<T>(AccessStatus Status, T? Value)
{
    public static Access<T> Ok(T value) => new(AccessStatus.Ok, value);
    public static Access<T> NotFound() => new(AccessStatus.NotFound, default);
    public static Access<T> Forbidden() => new(AccessStatus.Forbidden, default);
}

public enum OperationStatus
{
    Ok,
    NotFound,
    Forbidden,
    Rejected
}

/// <summary>Bir kaydı değiştirme denemesinin sonucu.</summary>
public sealed record OperationResult(OperationStatus Status, string Message)
{
    public bool Succeeded => Status == OperationStatus.Ok;

    public static OperationResult Ok(string message) => new(OperationStatus.Ok, message);
    public static OperationResult NotFound(string message = "Kayıt bulunamadı.") => new(OperationStatus.NotFound, message);
    public static OperationResult Forbidden(string message = "Bu kayıt üzerinde işlem yetkiniz yok. Kayıt değiştirilmedi.") => new(OperationStatus.Forbidden, message);
    public static OperationResult Rejected(string message) => new(OperationStatus.Rejected, message);
}
