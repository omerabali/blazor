using KuaforRandevu.Data;
using KuaforRandevu.Models;
using Microsoft.EntityFrameworkCore;

namespace KuaforRandevu.Services;

/// <summary>Bir çalışanın belirli bir gündeki çalışma aralıklarını ve dolu saatlerini okuyup uygun saatleri hesaplar.</summary>
public sealed class ScheduleService(IDbContextFactory<AppDbContext> dbFactory, AvailabilityService availability, SalonClock clock)
{
    public async Task<IReadOnlySet<DayOfWeek>> GetWorkingDaysAsync(int employeeId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var days = await db.WorkingHours.AsNoTracking()
            .Where(hour => hour.EmployeeId == employeeId)
            .Select(hour => hour.Day)
            .Distinct()
            .ToListAsync(cancellationToken);
        return days.ToHashSet();
    }

    public async Task<IReadOnlyList<TimeSlotOption>> GetSlotsAsync(
        int employeeId, DateOnly date, int durationMinutes, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var day = await LoadDayAsync(db, employeeId, date, cancellationToken);
        return availability.GetSlots(date, durationMinutes, day.Ranges, day.Blocks, clock.Now);
    }

    /// <summary>
    /// Günün 09:00'dan başlayan her yarım saatinde kaç çalışanın boş olduğunu sayar (ana sayfadaki tarak).
    /// Geçmiş saatler de sayılır; geçip geçmediğine ekran karar verir.
    /// </summary>
    public async Task<IReadOnlyList<int>> GetFreeStaffCountsAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var weekday = date.DayOfWeek;
        var dayStart = date.ToDateTime(TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);

        var hours = await db.WorkingHours.AsNoTracking()
            .Where(hour => hour.Day == weekday)
            .ToListAsync(cancellationToken);
        var busy = await db.BusySlots.AsNoTracking()
            .Where(slot => slot.StartAt < dayEnd && slot.EndAt > dayStart)
            .Select(slot => new { slot.EmployeeId, slot.StartAt, slot.EndAt })
            .ToListAsync(cancellationToken);
        var taken = await db.Appointments.AsNoTracking()
            .Where(appointment => appointment.Status != AppointmentStatus.Cancelled
                                  && appointment.StartAt < dayEnd
                                  && appointment.EndAt > dayStart)
            .Select(appointment => new { appointment.EmployeeId, appointment.StartAt, appointment.EndAt })
            .ToListAsync(cancellationToken);
        var blocks = busy.Concat(taken).ToLookup(item => item.EmployeeId, item => new Block(item.StartAt, item.EndAt));

        var counts = new int[AvailabilityService.MaxDurationMinutes / AvailabilityService.StepMinutes];
        foreach (var employee in hours.GroupBy(hour => hour.EmployeeId))
        {
            var ranges = employee.Select(hour => new TimeRange(hour.Start, hour.End)).ToList();
            var slots = availability.GetSlots(date, AvailabilityService.StepMinutes, ranges, blocks[employee.Key].ToList(), dayStart);
            for (var index = 0; index < slots.Count; index++)
            {
                if (slots[index].IsSelectable)
                    counts[index]++;
            }
        }

        return counts;
    }

    /// <summary>Uygunluk kontrolü için gereken günlük veriyi okur. Rezervasyon işlemi de aynı sorguyu kullanır.</summary>
    internal static async Task<(IReadOnlyList<TimeRange> Ranges, IReadOnlyList<Block> Blocks)> LoadDayAsync(
        AppDbContext db, int employeeId, DateOnly date, CancellationToken cancellationToken)
    {
        var day = date.DayOfWeek;
        var ranges = await db.WorkingHours.AsNoTracking()
            .Where(hour => hour.EmployeeId == employeeId && hour.Day == day)
            .OrderBy(hour => hour.Start)
            .Select(hour => new TimeRange(hour.Start, hour.End))
            .ToListAsync(cancellationToken);

        var dayStart = date.ToDateTime(TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);
        var busy = await db.BusySlots.AsNoTracking()
            .Where(slot => slot.EmployeeId == employeeId && slot.StartAt < dayEnd && slot.EndAt > dayStart)
            .Select(slot => new Block(slot.StartAt, slot.EndAt))
            .ToListAsync(cancellationToken);
        var taken = await db.Appointments.AsNoTracking()
            .Where(appointment => appointment.EmployeeId == employeeId
                                  && appointment.Status != AppointmentStatus.Cancelled
                                  && appointment.StartAt < dayEnd
                                  && appointment.EndAt > dayStart)
            .Select(appointment => new Block(appointment.StartAt, appointment.EndAt))
            .ToListAsync(cancellationToken);

        return (ranges, busy.Concat(taken).ToList());
    }
}
