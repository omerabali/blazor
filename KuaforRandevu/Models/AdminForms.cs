using System.ComponentModel.DataAnnotations;
using KuaforRandevu.Services;

namespace KuaforRandevu.Models;

/// <summary>Yönetici hizmet formu (yeni hizmet veya düzenleme).</summary>
public sealed class ServiceForm
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Hizmet adı boş bırakılamaz.")]
    [StringLength(80, MinimumLength = 2, ErrorMessage = "Hizmet adı 2 ile 80 karakter arasında olmalı.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Kategori seçin.")]
    public string Category { get; set; } = ServiceCategories.All[0];

    [StringLength(300, ErrorMessage = "Açıklama en fazla 300 karakter olabilir.")]
    public string Description { get; set; } = "";

    [Range(15, 600, ErrorMessage = "Süre 15 ile 600 dakika arasında olmalı.")]
    [MultipleOf(15, ErrorMessage = "Süre 15 dakikanın katı olmalı.")]
    public int DurationMinutes { get; set; } = 30;

    [Range(typeof(decimal), "1", "100000", ErrorMessage = "Ücret 1 ile 100.000 ₺ arasında olmalı.")]
    public decimal Price { get; set; } = 300;

    [StringLength(30, ErrorMessage = "Etiket en fazla 30 karakter olabilir.")]
    public string Tag { get; set; } = "";

    [StringLength(200, ErrorMessage = "Görsel yolu en fazla 200 karakter olabilir.")]
    public string Image { get; set; } = "";

    public bool IsActive { get; set; } = true;
}

/// <summary>Bir haftanın günü için çalışma saati: başlangıç, bitiş ve isteğe bağlı mola.</summary>
public sealed class WorkingDayForm
{
    /// <summary>Birbirine bağlı saat alanları: biri değişince diğerlerinin sonucu da değişebilir.</summary>
    public static readonly string[] TimeFields = [nameof(Start), nameof(End), nameof(BreakStart), nameof(BreakEnd)];

    public DayOfWeek Day { get; set; }
    public bool Works { get; set; }

    [CustomValidation(typeof(WorkingDayForm), nameof(CheckTime))]
    public TimeOnly Start { get; set; } = new(9, 0);

    [CustomValidation(typeof(WorkingDayForm), nameof(CheckTime))]
    public TimeOnly End { get; set; } = new(19, 0);

    public bool HasBreak { get; set; }

    [CustomValidation(typeof(WorkingDayForm), nameof(CheckTime))]
    public TimeOnly BreakStart { get; set; } = new(13, 0);

    [CustomValidation(typeof(WorkingDayForm), nameof(CheckTime))]
    public TimeOnly BreakEnd { get; set; } = new(14, 0);

    /// <summary>Saat kuralları. İzinli günün saatleri ve kullanılmayan mola alanları denetlenmez.</summary>
    public static ValidationResult? CheckTime(TimeOnly time, ValidationContext context)
    {
        var day = (WorkingDayForm)context.ObjectInstance;
        var field = context.MemberName ?? "";
        if (!day.Works || (!day.HasBreak && field is nameof(BreakStart) or nameof(BreakEnd)))
            return ValidationResult.Success;

        var error = SalonTime.Check(time) ?? field switch
        {
            nameof(End) when time <= day.Start => "Bitiş, başlangıçtan sonra olmalı.",
            nameof(BreakStart) when time <= day.Start => "Mola, çalışma başladıktan sonra başlamalı.",
            nameof(BreakEnd) when time <= day.BreakStart => "Mola sonu, mola başından sonra olmalı.",
            nameof(BreakEnd) when time >= day.End => "Mola, çalışma bitmeden sona ermeli.",
            _ => null
        };
        return error is null ? ValidationResult.Success : new ValidationResult(error, [field]);
    }

    public IReadOnlyList<TimeRange> ToRanges()
    {
        if (!Works)
            return [];
        return HasBreak
            ? [new TimeRange(Start, BreakStart), new TimeRange(BreakEnd, End)]
            : [new TimeRange(Start, End)];
    }

    public static WorkingDayForm FromRanges(DayOfWeek day, IReadOnlyList<TimeRange> ranges)
    {
        var ordered = ranges.OrderBy(range => range.Start).ToList();
        if (ordered.Count == 0)
            return new WorkingDayForm { Day = day, Works = false };

        var form = new WorkingDayForm { Day = day, Works = true, Start = ordered[0].Start, End = ordered[^1].End };
        if (ordered.Count > 1)
        {
            form.HasBreak = true;
            form.BreakStart = ordered[0].End;
            form.BreakEnd = ordered[1].Start;
        }

        return form;
    }
}

/// <summary>Yöneticinin çalışan takvimine eklediği kapalı zaman dilimi.</summary>
public sealed class BusySlotForm
{
    [Required(ErrorMessage = "Tarih seçin.")]
    public DateOnly? Date { get; set; }

    [CustomValidation(typeof(BusySlotForm), nameof(CheckTime))]
    public TimeOnly Start { get; set; } = new(12, 0);

    [CustomValidation(typeof(BusySlotForm), nameof(CheckTime))]
    public TimeOnly End { get; set; } = new(13, 0);

    [StringLength(120, ErrorMessage = "Açıklama en fazla 120 karakter olabilir.")]
    public string Reason { get; set; } = "";

    public static ValidationResult? CheckTime(TimeOnly time, ValidationContext context)
    {
        var slot = (BusySlotForm)context.ObjectInstance;
        var field = context.MemberName ?? "";
        var error = SalonTime.Check(time)
            ?? (field == nameof(End) && time <= slot.Start ? "Bitiş, başlangıçtan sonra olmalı." : null);
        return error is null ? ValidationResult.Success : new ValidationResult(error, [field]);
    }
}

/// <summary>Yönetici formlarındaki bütün saat alanlarının ortak kuralı: salon saatleri içinde ve 30 dakikalık adımda.</summary>
internal static class SalonTime
{
    /// <summary>Saat uygunsa null, değilse hata mesajı döner.</summary>
    public static string? Check(TimeOnly time)
    {
        if (time < AvailabilityService.Opens || time > AvailabilityService.Closes)
            return "Saat 09:00–19:00 arasında olmalı.";
        return (time - AvailabilityService.Opens).Ticks % TimeSpan.FromMinutes(AvailabilityService.StepMinutes).Ticks != 0
            ? "Saat 30 dakikalık aralıklardan biri olmalı."
            : null;
    }
}

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class MultipleOfAttribute(int step) : ValidationAttribute
{
    public int Step { get; } = step;

    public override bool IsValid(object? value) => value is not int number || number % Step == 0;
}

/// <summary>Yönetici ekranındaki çalışan özeti.</summary>
public sealed record AdminEmployeeSummary(int Id, string FullName, string Title, string Image, int SkillCount, bool HasAccount);

/// <summary>Bir çalışanın yönetici ekranında düzenlenen bilgileri.</summary>
public sealed record AdminEmployeeDetail(
    int Id,
    string FullName,
    string Title,
    string Image,
    string? AccountName,
    IReadOnlySet<int> ServiceIds,
    IReadOnlyList<WorkingDayForm> WorkingDays,
    IReadOnlyList<BusySlotView> UpcomingBusySlots);
