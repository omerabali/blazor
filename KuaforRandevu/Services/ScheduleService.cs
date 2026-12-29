using KuaforRandevu.Data;
using KuaforRandevu.Models;
using Microsoft.EntityFrameworkCore;

namespace KuaforRandevu.Services;

/// <summary>Bir çalışanın belirli bir gündeki çalışma aralıklarını ve dolu saatlerini okuyup uygun saatleri hesaplar.</summary>
public sealed class ScheduleService(IDbContextFactory<AppDbContext> dbFactory, AvailabilityService availability, SalonClock clock)
{
    public const int DaysPerWeek = 7;

    /// <summary>Verilen günden başlayan yedi günün başlangıç saatlerini ve her birinin durumunu hesaplar.</summary>
    public async Task<IReadOnlyList<DayAvailability>> GetWeekAsync(
        int employeeId, DateOnly first, int durationMinutes, CancellationToken cancellationToken = default) =>
        (await GetDaysAsync([employeeId], first, DaysPerWeek, durationMinutes, cancellationToken))[employeeId];

    /// <summary>
    /// Birden çok çalışanın aynı günlerdeki saatlerini hesaplar. Çalışma saatleri ve dolu aralıklar bütün çalışanlar için
    /// bir kez okunur; ana sayfadaki günün defteri, randevu ekranı ve ekip sayfasındaki "ilk boş saat" bunu kullanır.
    /// </summary>
    public async Task<IReadOnlyDictionary<int, IReadOnlyList<DayAvailability>>> GetDaysAsync(
        IReadOnlyCollection<int> employeeIds, DateOnly first, int dayCount, int durationMinutes, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var hours = (await db.WorkingHours.AsNoTracking()
                .Where(hour => employeeIds.Contains(hour.EmployeeId))
                .OrderBy(hour => hour.Start)
                .ToListAsync(cancellationToken))
            .ToLookup(hour => (hour.EmployeeId, hour.Day), hour => new TimeRange(hour.Start, hour.End));
        var blocks = await LoadBlocksAsync(db, employeeIds, first, first.AddDays(dayCount), cancellationToken);
        var now = clock.Now;

        return employeeIds.Distinct().ToDictionary(employeeId => employeeId, employeeId =>
        {
            var taken = blocks[employeeId].ToList();
            return (IReadOnlyList<DayAvailability>)Enumerable.Range(0, dayCount)
                .Select(first.AddDays)
                .Select(date =>
                {
                    var ranges = hours[(employeeId, date.DayOfWeek)].ToList();
                    return new DayAvailability(date, ranges.Count > 0,
                        availability.GetSlots(date, durationMinutes, ranges, taken, now));
                })
                .ToList();
        });
    }

    /// <summary>"Fark etmez": verilen çalışanlar arasından en erken boş saati olan. Eşitlikte listedeki sıra korunur; boş saat yoksa null döner.</summary>
    public static int? FindEarliestEmployee(
        IEnumerable<int> employeeIds, IReadOnlyDictionary<int, IReadOnlyList<DayAvailability>> days) =>
        employeeIds
            .Select(id => (Id: id, First: FirstFree(days[id])))
            .Where(item => item.First is not null)
            .OrderBy(item => item.First)
            .Select(item => (int?)item.Id)
            .FirstOrDefault();

    /// <summary>Günler içindeki ilk boş başlangıç; yoksa null.</summary>
    public static DateTime? FirstFree(IEnumerable<DayAvailability> days) =>
        days.SelectMany(day => day.Free).FirstOrDefault()?.StartAt;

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

        var blocks = await LoadBlocksAsync(db, [employeeId], date, date.AddDays(1), cancellationToken);
        return (ranges, blocks[employeeId].ToList());
    }

    /// <summary>Çalışanların iki gün arasındaki dolu aralıkları: kapatılan saatler ve iptal edilmemiş randevular.</summary>
    private static async Task<ILookup<int, Block>> LoadBlocksAsync(
        AppDbContext db, IReadOnlyCollection<int> employeeIds, DateOnly first, DateOnly end, CancellationToken cancellationToken)
    {
        var from = first.ToDateTime(TimeOnly.MinValue);
        var to = end.ToDateTime(TimeOnly.MinValue);
        var busy = await db.BusySlots.AsNoTracking()
            .Where(slot => employeeIds.Contains(slot.EmployeeId) && slot.StartAt < to && slot.EndAt > from)
            .Select(slot => new { slot.EmployeeId, slot.StartAt, slot.EndAt })
            .ToListAsync(cancellationToken);
        var taken = await db.Appointments.AsNoTracking()
            .Where(appointment => employeeIds.Contains(appointment.EmployeeId)
                                  && appointment.Status != AppointmentStatus.Cancelled
                                  && appointment.StartAt < to
                                  && appointment.EndAt > from)
            .Select(appointment => new { appointment.EmployeeId, appointment.StartAt, appointment.EndAt })
            .ToListAsync(cancellationToken);

        return busy.Concat(taken).ToLookup(item => item.EmployeeId, item => new Block(item.StartAt, item.EndAt));
    }
}
