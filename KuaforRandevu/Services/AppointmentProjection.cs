using KuaforRandevu.Data;
using KuaforRandevu.Models;

namespace KuaforRandevu.Services;

internal static class AppointmentProjection
{
    public static IQueryable<AppointmentView> ToView(this IQueryable<Appointment> query) =>
        query.Select(appointment => new AppointmentView(
            appointment.Code,
            appointment.EmployeeId,
            appointment.Employee.FullName,
            appointment.Employee.Title,
            appointment.Employee.Image,
            appointment.StartAt,
            appointment.EndAt,
            appointment.TotalMinutes,
            appointment.TotalPrice,
            appointment.Status,
            appointment.CustomerName,
            appointment.CustomerEmail,
            appointment.CustomerPhone,
            appointment.CreatedAt,
            appointment.CancelledAt,
            appointment.CompletedAt,
            appointment.Lines
                .OrderBy(line => line.Id)
                .Select(line => new AppointmentLineView(line.ServiceId, line.ServiceName, line.DurationMinutes, line.Price))
                .ToList()));
}
