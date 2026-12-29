using System.Globalization;

namespace KuaforRandevu.Services;

public static class SalonFormat
{
    private static readonly string[] Months =
    [
        "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran",
        "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık"
    ];

    /// <summary>Ör. "1.400 ₺". Kuruş varsa yuvarlanıp gizlenmez: "249,50 ₺".</summary>
    public static string Money(decimal value)
    {
        var rounded = decimal.Round(value, 2, MidpointRounding.AwayFromZero);
        var lira = decimal.ToInt64(decimal.Truncate(rounded));
        var kurus = decimal.ToInt32(Math.Abs(rounded - lira) * 100);
        return kurus == 0 ? $"{Group(lira)} ₺" : $"{Group(lira)},{kurus:00} ₺";
    }

    public static string Duration(int minutes)
    {
        if (minutes <= 0)
            return "0 dk";
        if (minutes < 60)
            return $"{minutes} dk";

        var hours = minutes / 60;
        var rest = minutes % 60;
        return rest == 0 ? $"{hours} sa" : $"{hours} sa {rest} dk";
    }

    public static string Date(DateOnly date) => $"{date.Day} {Months[date.Month - 1]} {date.Year}";

    public static string Month(DateOnly date) => $"{Months[date.Month - 1]} {date.Year}";

    public static string Clock(TimeOnly time) => $"{time.Hour:00}:{time.Minute:00}";

    public static string Clock(DateTime time) => $"{time.Hour:00}:{time.Minute:00}";

    public static string ClockRange(DateTime start, DateTime end) => $"{Clock(start)}–{Clock(end)}";

    public static string ClockRange(TimeOnly start, TimeOnly end) => $"{Clock(start)}–{Clock(end)}";

    public static string DateTimeText(DateTime value) => $"{Date(DateOnly.FromDateTime(value))}, {Clock(value)}";

    /// <summary>Ör. "21 Aralık".</summary>
    public static string DayAndMonth(DateOnly date) => $"{date.Day} {Months[date.Month - 1]}";

    public static string DayName(DayOfWeek day) => Days[(int)day];

    public static string ShortDayName(DayOfWeek day) => ShortDays[(int)day];

    /// <summary>Ör. "Pazartesi, 21 Aralık".</summary>
    public static string DayAndDate(DateOnly date) => $"{DayName(date.DayOfWeek)}, {date.Day} {Months[date.Month - 1]}";

    /// <summary>"Bugün", "Yarın" ya da "27 Aralık Pazar".</summary>
    public static string RelativeDay(DateOnly date, DateOnly today) => (date.DayNumber - today.DayNumber) switch
    {
        0 => "Bugün",
        1 => "Yarın",
        _ => DateAndDay(date)
    };

    /// <summary>Yakın bir başlangıcın kısa yazılışı: "bugün 14:30", "yarın 09:00", "Pazar 10:00" ya da "3 Ocak 10:00".</summary>
    public static string Soon(DateTime start, DateOnly today)
    {
        var date = DateOnly.FromDateTime(start);
        var day = (date.DayNumber - today.DayNumber) switch
        {
            0 => "bugün",
            1 => "yarın",
            < 7 => DayName(date.DayOfWeek),
            _ => DayAndMonth(date)
        };
        return $"{day} {Clock(start)}";
    }

    /// <summary>Ör. "21 Aralık Pazartesi".</summary>
    public static string DateAndDay(DateOnly date) => $"{date.Day} {Months[date.Month - 1]} {DayName(date.DayOfWeek)}";

    /// <summary>Ör. "21–27 Aralık 2026" veya "29 Aralık 2026 – 4 Ocak 2027".</summary>
    public static string Week(DateOnly first, DateOnly last)
    {
        if (first.Year != last.Year)
            return $"{Date(first)} – {Date(last)}";
        if (first.Month != last.Month)
            return $"{first.Day} {Months[first.Month - 1]} – {last.Day} {Months[last.Month - 1]} {last.Year}";
        return $"{first.Day}–{last.Day} {Months[first.Month - 1]} {first.Year}";
    }

    /// <summary>Kayıtta başında 0 olmadan duran numara: "5551112233" yerine "0555 111 22 33".</summary>
    public static string Phone(string digits) => digits.Length == 10
        ? $"0{digits[..3]} {digits[3..6]} {digits[6..8]} {digits[8..]}"
        : digits;

    /// <summary>Arama kutusu için: büyük küçük harfe ve Türkçe karaktere takılmaz; "sac bakim", "Saç Bakımı"nı bulur.</summary>
    public static bool Matches(string text, string query) =>
        CultureInfo.InvariantCulture.CompareInfo.IndexOf(Fold(text), Fold(query.Trim()), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;

    private static string Fold(string text) => text.Replace('ı', 'i').Replace('İ', 'i');

    public static string Status(KuaforRandevu.Data.AppointmentStatus status) => status switch
    {
        KuaforRandevu.Data.AppointmentStatus.Cancelled => "İptal edildi",
        KuaforRandevu.Data.AppointmentStatus.Completed => "Tamamlandı",
        _ => "Aktif"
    };

    private static readonly string[] Days = ["Pazar", "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi"];
    private static readonly string[] ShortDays = ["Paz", "Pzt", "Sal", "Çar", "Per", "Cum", "Cmt"];

    private static string Group(long value)
    {
        var digits = Math.Abs(value).ToString(CultureInfo.InvariantCulture);
        var parts = new List<string>();
        for (var index = digits.Length; index > 0; index -= 3)
        {
            var start = Math.Max(0, index - 3);
            parts.Add(digits[start..index]);
        }

        parts.Reverse();
        var grouped = string.Join('.', parts);
        return value < 0 ? $"-{grouped}" : grouped;
    }
}
