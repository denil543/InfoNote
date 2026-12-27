using System.Globalization;

namespace InfoNote.Ui;

/// <summary>Форматирование дат, времени и русских окончаний.</summary>
public static class Fmt
{
    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    private static readonly string[] ShortMonths =
    {
        "", "янв", "фев", "мар", "апр", "мая", "июн", "июл", "авг", "сен", "окт", "ноя", "дек",
    };

    public static string Plural(int n, string one, string few, string many)
    {
        var abs = Math.Abs(n) % 100;
        if (abs is >= 11 and <= 14) return many;
        return (abs % 10) switch
        {
            1 => one,
            2 or 3 or 4 => few,
            _ => many,
        };
    }

    public static string Time(TimeSpan t) => t.ToString(@"hh\:mm", CultureInfo.InvariantCulture);

    public static string ShortDate(DateOnly date, DateOnly today)
    {
        if (date == today) return "сегодня";
        if (date == today.AddDays(1)) return "завтра";
        if (date == today.AddDays(-1)) return "вчера";
        return date.Year == today.Year
            ? $"{date.Day} {ShortMonths[date.Month]}"
            : $"{date.Day} {ShortMonths[date.Month]} {date.Year}";
    }

    public static string LongDate(DateOnly date) => $"{date.Day} {ShortMonths[date.Month]} {date.Year}";

    /// <summary>Дата без относительных слов: «25 дек» или «25 дек 2025».</summary>
    public static string CalendarDate(DateOnly date, DateOnly today) => date.Year == today.Year
        ? $"{date.Day} {ShortMonths[date.Month]}"
        : $"{date.Day} {ShortMonths[date.Month]} {date.Year}";

    public static string MonthDay(DateOnly date, DateOnly today)
    {
        var month = Ru.DateTimeFormat.GetMonthName(date.Month);
        return date.Year == today.Year ? $"{date.Day} {month}" : $"{date.Day} {month} {date.Year}";
    }

    public static string DayTitle(DateTime now)
    {
        var s = now.ToString("dddd, d MMMM", Ru);
        return char.ToUpper(s[0], Ru) + s[1..];
    }

    public static string RelativeDateTime(DateTime value, DateTime now)
    {
        var day = DateOnly.FromDateTime(value);
        var today = DateOnly.FromDateTime(now);
        if (day == today) return $"сегодня, {value:HH:mm}";
        if (day == today.AddDays(-1)) return $"вчера, {value:HH:mm}";
        if (day == today.AddDays(1)) return $"завтра, {value:HH:mm}";
        return value.Year == now.Year
            ? $"{value.Day} {ShortMonths[value.Month]}, {value:HH:mm}"
            : $"{value.Day} {ShortMonths[value.Month]} {value.Year}, {value:HH:mm}";
    }

    public static string FullDateTime(DateTime value) => value.ToString("dd.MM.yyyy HH:mm", Ru);
}
