using PaperTodo;

internal static partial class Program
{
    private static void TodoReminderPresetBehavior()
    {
        var defaults = TodoReminderPresets.ParseRelative("", 120);
        Check(defaults.Select(preset => preset.TotalMinutes).SequenceEqual([120, 10]) &&
              defaults[0].Unit == TodoReminderRelativeUnit.Hours &&
              defaults[0].Amount == 2,
            "The default menu must keep the configured quick time (120 minutes shown as 2 hours) and 10 minutes only.");
        Check(TodoReminderPresets.ParseRelative("", 10).Count == 1,
            "A 10-minute default must not duplicate the 10-minute preset.");
        Check(TodoReminderPresets.ParseRelative("", 30)
                  .Select(preset => preset.TotalMinutes)
                  .SequenceEqual([30, 10]),
            "A non-hour default keeps its minute unit.");

        var defaultScheduled = TodoReminderPresets.CreateDefaultAbsolutePresets();
        Check(defaultScheduled.Count == 3 &&
              defaultScheduled.Select(preset => preset.DayOffset).SequenceEqual([1, 1, 2]) &&
              defaultScheduled[0].Time == new TimeOnly(10, 0) &&
              defaultScheduled[1].Time == new TimeOnly(17, 0) &&
              defaultScheduled[2].Time == new TimeOnly(17, 0),
            "The default scheduled presets must be tomorrow 10:00/17:00 and the day after tomorrow 17:00.");

        var relative = TodoReminderPresets.ParseRelative(
            "30分钟, 1小时, 3天, 7d, 半小时, 0m, 999d, not-a-time",
            30);
        Check(relative.Select(preset => preset.TotalMinutes).SequenceEqual([30, 60, 4320, 10080]),
            "Relative presets must accept Chinese/English units, de-duplicate and drop invalid or oversized entries.");
        Check(TodoReminderPresets.NormalizeRelativeSetting("30分钟, 1小时, 3天") == "30m, 1h, 3d",
            "Relative normalization must emit a stable compact token list.");
        Check(TodoReminderPresets.FormatRelative(relative[1]) == "1h" &&
              TodoReminderPresets.RelativeLabel(relative[1]).Contains('1'),
            "Relative presets must round-trip their canonical token and expose a formatted label.");

        var absolute = TodoReminderPresets.ParseAbsolute(
            "09:00, 18:00, 1d 15:00, 2天 09:30, 15点, 0d 18:00, " +
            "366d 10:00, 2026-12-31 18:00, 25:00");
        Check(absolute.Count == 6,
            "Presets must accept time-only and day-offset entries and drop invalid or fixed-date values.");
        Check(TodoReminderPresets.NormalizeAbsoluteSetting(
                  "09:00, 18:00, 1d 15点, 2天 09:30, 0d 18:00") ==
              "09:00, 18:00, 1d 15:00, 2d 09:30, 0d 18:00",
            "Absolute normalization must preserve day offsets and canonicalize Chinese clock forms.");

        var localNow = new DateTime(2026, 12, 7, 10, 0, 0, DateTimeKind.Unspecified);
        var now = new DateTimeOffset(
            localNow,
            TimeZoneInfo.Local.GetUtcOffset(localNow));
        var evening = TodoReminderPresets.ParseAbsolute("18:00")[0].Resolve(now);
        var passed = TodoReminderPresets.ParseAbsolute("09:00")[0].Resolve(now);
        Check(evening is { LocalDateTime.Hour: 18, LocalDateTime.Day: 7 },
            "A time-only preset still ahead today must resolve to today.");
        Check(passed is { LocalDateTime.Hour: 9, LocalDateTime.Day: 8 },
            "A time-only preset already passed today must roll to tomorrow.");

        var tomorrow = TodoReminderPresets.ParseAbsolute("1d 15:00")[0].Resolve(now);
        var afterTomorrow = TodoReminderPresets.ParseAbsolute("2天 09:30")[0].Resolve(now);
        var todayPast = TodoReminderPresets.ParseAbsolute("0d 09:00")[0].Resolve(now);
        var todayAhead = TodoReminderPresets.ParseAbsolute("0d 18:00")[0].Resolve(now);
        Check(tomorrow is { LocalDateTime.Day: 8, LocalDateTime.Hour: 15, LocalDateTime.Minute: 0 },
            "1d 15:00 must resolve to tomorrow at 15:00.");
        Check(afterTomorrow is { LocalDateTime.Day: 9, LocalDateTime.Hour: 9, LocalDateTime.Minute: 30 },
            "2天 09:30 must resolve to the day after tomorrow at 09:30.");
        Check(todayPast is { LocalDateTime.Day: 7, LocalDateTime.Hour: 9 },
            "0d with a passed time keeps that past instant; the menu hides it.");
        Check(todayAhead is { LocalDateTime.Day: 7, LocalDateTime.Hour: 18 },
            "0d with a future time resolves to today.");

        // Day-offset presets store an offset, not a calendar date: the same preset must
        // move with the day on which the reminder menu is opened.
        var threeDays = TodoReminderPresets.ParseAbsolute("3d 16:00")[0];
        var resolvedToday = threeDays.Resolve(now);
        var resolvedTwoDaysLater = threeDays.Resolve(now.AddDays(2));
        Check(resolvedToday is { LocalDateTime.Month: 12, LocalDateTime.Day: 10, LocalDateTime.Hour: 16 },
            "3d 16:00 opened on 12-07 must mean 12-10 16:00.");
        Check(resolvedTwoDaysLater is { LocalDateTime.Month: 12, LocalDateTime.Day: 12, LocalDateTime.Hour: 16 },
            "The same 3d 16:00 opened on 12-09 must mean 12-12 16:00, not the configuration date.");
        Check(TodoReminderPresets.NormalizeAbsoluteSetting("3d 16:00") == "3d 16:00",
            "A day-offset preset must be stored as an offset token, never converted to a fixed date.");

        Check(TodoReminderPresets.ParseAbsolute("").Count == 0,
            "An empty absolute setting must leave the built-in dynamic presets in charge.");

        // Tomorrow must read as one remaining day, not two, even when >24 hours remain.
        Check(PaperWindow.TodoReminderCountdownDays(TimeSpan.FromDays(1.4)) == 1,
            "A reminder tomorrow must show one remaining day.");
        Check(PaperWindow.TodoReminderCountdownDays(TimeSpan.FromDays(2.1)) == 2,
            "A reminder the day after tomorrow must show two remaining days.");
        Check(PaperWindow.TodoReminderCountdownDays(TimeSpan.FromDays(1)) == 1,
            "An exact 24-hour remainder must show one day.");
    }
}
