using System.Globalization;
using System.Text.RegularExpressions;

namespace PaperTodo;

internal enum TodoReminderRelativeUnit
{
    Minutes,
    Hours,
    Days
}

internal readonly record struct TodoReminderRelativePreset(
    int Amount,
    TodoReminderRelativeUnit Unit)
{
    public TimeSpan Delay => Unit switch
    {
        TodoReminderRelativeUnit.Hours => TimeSpan.FromHours(Amount),
        TodoReminderRelativeUnit.Days => TimeSpan.FromDays(Amount),
        _ => TimeSpan.FromMinutes(Amount)
    };

    public long TotalMinutes => (long)Math.Round(Delay.TotalMinutes, MidpointRounding.AwayFromZero);
}

// A preset is either a time of day (next occurrence today/tomorrow) or an explicit
// day offset from today plus a time of day: 1d 15:00 means tomorrow at 15:00.
internal readonly record struct TodoReminderAbsolutePreset(
    int? DayOffset,
    TimeOnly Time)
{
    public DateTimeOffset? Resolve(DateTimeOffset now)
    {
        var localNow = now.LocalDateTime;
        DateTime local;
        if (DayOffset is { } offset)
        {
            local = localNow.Date
                .AddDays(offset)
                .AddHours(Time.Hour)
                .AddMinutes(Time.Minute);
        }
        else
        {
            local = localNow.Date
                .AddHours(Time.Hour)
                .AddMinutes(Time.Minute);
            if (local <= localNow)
            {
                local = local.AddDays(1);
            }
        }

        if (local.Year is < 1 or > 9998 ||
            TimeZoneInfo.Local.IsInvalidTime(local))
        {
            return null;
        }

        return new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local));
    }
}

internal static class TodoReminderPresets
{
    public const int MaximumPresets = 8;

    private const int MaximumRelativeMinutes = 365 * 24 * 60;

    private static readonly char[] ListSeparators = [',', '，', ';', '；', '、', '\r', '\n'];

    public static List<TodoReminderRelativePreset> ParseRelative(
        string? raw,
        int defaultMinutes)
    {
        var parsed = ParseRelativeEntries(raw);
        if (parsed.Count > 0)
        {
            return parsed;
        }

        // Defaults: the user's default quick time (e.g. 120 minutes shown as 2 hours)
        // and 10 minutes. Configured lists replace this pair entirely.
        return new[]
        {
            CreateRelativePreset(defaultMinutes),
            new TodoReminderRelativePreset(10, TodoReminderRelativeUnit.Minutes)
        }.DistinctBy(preset => preset.TotalMinutes).ToList();
    }

    public static List<TodoReminderAbsolutePreset> CreateDefaultAbsolutePresets() =>
    [
        new TodoReminderAbsolutePreset(1, new TimeOnly(10, 0)),
        new TodoReminderAbsolutePreset(1, new TimeOnly(17, 0)),
        new TodoReminderAbsolutePreset(2, new TimeOnly(17, 0))
    ];

    public static List<TodoReminderAbsolutePreset> ParseAbsolute(string? raw)
    {
        var result = new List<TodoReminderAbsolutePreset>();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return result;
        }

        foreach (var part in raw.Split(
                     ListSeparators,
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (TryParseAbsolute(part, out var preset) &&
                !result.Contains(preset))
            {
                result.Add(preset);
                if (result.Count >= MaximumPresets)
                {
                    break;
                }
            }
        }

        return result;
    }

    public static string NormalizeRelativeSetting(string? raw)
    {
        return string.Join(
            ", ",
            ParseRelativeEntries(raw).Select(FormatRelative));
    }

    public static string NormalizeAbsoluteSetting(string? raw)
    {
        return string.Join(
            ", ",
            ParseAbsolute(raw).Select(FormatAbsolute));
    }

    public static string FormatRelative(TodoReminderRelativePreset preset)
    {
        var unit = preset.Unit switch
        {
            TodoReminderRelativeUnit.Hours => "h",
            TodoReminderRelativeUnit.Days => "d",
            _ => "m"
        };
        return preset.Amount + unit;
    }

    public static string FormatAbsolute(TodoReminderAbsolutePreset preset)
    {
        var time = preset.Time.ToString("HH:mm", CultureInfo.InvariantCulture);
        return preset.DayOffset is { } offset
            ? offset.ToString(CultureInfo.InvariantCulture) + "d " + time
            : time;
    }

    public static string RelativeLabel(TodoReminderRelativePreset preset)
    {
        return preset.Unit switch
        {
            TodoReminderRelativeUnit.Hours =>
                Strings.Format("TodoReminderRelativeHoursFormat", preset.Amount),
            TodoReminderRelativeUnit.Days =>
                Strings.Format("TodoReminderRelativeDaysFormat", preset.Amount),
            _ => Strings.Format("TodoReminderRelativeMinutesFormat", preset.Amount)
        };
    }

    public static string AbsoluteLabel(
        TodoReminderAbsolutePreset preset,
        DateTimeOffset now)
    {
        var resolved = preset.Resolve(now);
        var time = preset.Time.ToString("HH:mm", CultureInfo.InvariantCulture);
        if (resolved is not { } value)
        {
            return FormatAbsolute(preset);
        }

        var local = value.LocalDateTime;
        var today = now.LocalDateTime.Date;
        var dayOffset = (local.Date - today).Days;
        return dayOffset switch
        {
            0 => Strings.Format("TodoReminderTodayAtFormat", time),
            1 => Strings.Format("TodoReminderTomorrowAtFormat", time),
            2 => Strings.Format("TodoReminderDayAfterTomorrowAtFormat", time),
            _ => Strings.Format("TodoReminderDaysAfterAtFormat", dayOffset, time)
        };
    }

    private static TodoReminderRelativePreset CreateRelativePreset(int minutes)
    {
        if (minutes >= 24 * 60 && minutes % (24 * 60) == 0)
        {
            return new TodoReminderRelativePreset(
                minutes / (24 * 60),
                TodoReminderRelativeUnit.Days);
        }

        if (minutes >= 60 && minutes % 60 == 0)
        {
            return new TodoReminderRelativePreset(
                minutes / 60,
                TodoReminderRelativeUnit.Hours);
        }

        return new TodoReminderRelativePreset(
            minutes,
            TodoReminderRelativeUnit.Minutes);
    }

    private static List<TodoReminderRelativePreset> ParseRelativeEntries(string? raw)
    {
        var result = new List<TodoReminderRelativePreset>();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return result;
        }

        foreach (var part in raw.Split(
                     ListSeparators,
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!TryParseRelative(part, out var preset))
            {
                continue;
            }

            if (result.Any(existing => existing.TotalMinutes == preset.TotalMinutes))
            {
                continue;
            }

            result.Add(preset);
            if (result.Count >= MaximumPresets)
            {
                break;
            }
        }

        return result;
    }

    private static bool TryParseRelative(
        string text,
        out TodoReminderRelativePreset preset)
    {
        preset = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var compact = text.Trim();
        if (compact is "半小时" or "半 小时" or "半小時" or "半 小時")
        {
            preset = new TodoReminderRelativePreset(30, TodoReminderRelativeUnit.Minutes);
            return true;
        }

        var match = Regex.Match(
            compact,
            @"^(\d{1,4})\s*(.*)$",
            RegexOptions.CultureInvariant);
        if (!match.Success ||
            !int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var amount) ||
            amount <= 0)
        {
            return false;
        }

        var unitText = match.Groups[2].Value
            .Trim()
            .ToLowerInvariant();
        var unit = unitText switch
        {
            "分钟" or "分" or "m" or "min" or "mins" or "minute" or "minutes" =>
                TodoReminderRelativeUnit.Minutes,
            "小时" or "小時" or "时" or "時" or "h" or "hr" or "hrs" or "hour" or "hours" =>
                TodoReminderRelativeUnit.Hours,
            "天" or "日" or "d" or "day" or "days" =>
                TodoReminderRelativeUnit.Days,
            _ => (TodoReminderRelativeUnit?)null
        };
        if (unit is not { } resolvedUnit)
        {
            return false;
        }

        var candidate = new TodoReminderRelativePreset(amount, resolvedUnit);
        if (candidate.TotalMinutes is < 1 or > MaximumRelativeMinutes)
        {
            return false;
        }

        preset = candidate;
        return true;
    }

    private static bool TryParseAbsolute(
        string text,
        out TodoReminderAbsolutePreset preset)
    {
        preset = default;
        var compact = text.Trim();
        if (compact.Length == 0)
        {
            return false;
        }

        if (TryParseClock(compact, out var timeOnly))
        {
            preset = new TodoReminderAbsolutePreset(null, timeOnly);
            return true;
        }

        // 1d 15:00 / 1天 15点 / 2日 09:30 -> today + N days at that time.
        var dayOffset = Regex.Match(
            compact,
            @"^(\d{1,3})\s*(?:d|天|日)\s*(.+)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (dayOffset.Success &&
            int.TryParse(
                dayOffset.Groups[1].Value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var offset) &&
            offset is >= 0 and <= 365 &&
            TryParseClock(dayOffset.Groups[2].Value, out var offsetTime))
        {
            preset = new TodoReminderAbsolutePreset(offset, offsetTime);
            return true;
        }

        return false;
    }

    private static bool TryParseClock(string text, out TimeOnly time)
    {
        time = default;
        var compact = text.Trim();
        if (compact.Length == 0)
        {
            return false;
        }

        if (TimeOnly.TryParseExact(
                compact,
                ["H:mm", "HH:mm"],
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out time))
        {
            return true;
        }

        // 15点 / 15点30 / 15点30分
        var chinese = Regex.Match(
            compact,
            @"^(\d{1,2})\s*[点时]\s*(\d{1,2})?\s*分?$",
            RegexOptions.CultureInvariant);
        if (!chinese.Success ||
            !int.TryParse(
                chinese.Groups[1].Value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var hour))
        {
            return false;
        }

        var minute = 0;
        if (chinese.Groups[2].Success &&
            !int.TryParse(
                chinese.Groups[2].Value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out minute))
        {
            return false;
        }

        if (hour is < 0 or > 23 || minute is < 0 or > 59)
        {
            return false;
        }

        time = new TimeOnly(hour, minute);
        return true;
    }
}
