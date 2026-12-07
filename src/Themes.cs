using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace DesktopTodo
{
    internal sealed class ThemePalette
    {
        internal readonly string Id, Name, Swatch, SettingsLight, SettingsDark;
        internal readonly string[] Light, Dark;
        internal ThemePalette(string id, string name, string swatch, string settingsLight, string settingsDark, string[] light, string[] dark)
        { Id = id; Name = name; Swatch = swatch; SettingsLight = settingsLight; SettingsDark = settingsDark; Light = light; Dark = dark; }
    }

    internal static class ThemeCatalog
    {
        internal static readonly string[] ResourceNames = { "CardBrush", "TextBrush", "MutedBrush", "LineBrush", "InputBrush", "AccentBrush", "HoverBrush" };
        internal const string DefaultId = "graphite";
        internal static readonly ThemePalette[] All = {
            new ThemePalette("graphite", "柔白", "#E4E5E8", "#EBEDF1", "#242528",
                new[] { "#F8F8FA", "#282A2E", "#5E626A", "#E1E3E7", "#FFFFFF", "#535963", "#EEEFF2" },
                new[] { "#2B2C2E", "#F3F1EE", "#B8B6B2", "#49494A", "#353638", "#DED7CC", "#424244" }),
            new ThemePalette("forest", "灰绿", "#77948A", "#E1EEE6", "#232A26",
                new[] { "#F0F6F2", "#27362F", "#52675D", "#D8E6DE", "#FAFDFB", "#456B5B", "#E3EFE8" },
                new[] { "#2A302D", "#EEF4EF", "#B3C3B9", "#435149", "#343D38", "#AAC9B8", "#3D4B43" }),
            new ThemePalette("ocean", "浅蓝", "#85ACC3", "#DEEBF4", "#232A30",
                new[] { "#EDF5FA", "#293744", "#4D6576", "#D5E5EE", "#FAFCFE", "#3C6780", "#DEEAF2" },
                new[] { "#2B3136", "#EEF4F9", "#B7C5D0", "#45535D", "#353E45", "#AACBDD", "#3E4C56" }),
            new ThemePalette("coral", "浅粉", "#C68F9E", "#F1E2E7", "#2A2429",
                new[] { "#FAF1F3", "#3A2C31", "#6F535E", "#EFDCE2", "#FFFBFC", "#8D5266", "#F4E4E9" },
                new[] { "#332D31", "#F6EFF2", "#C9B9C1", "#534650", "#40363C", "#DFB7C5", "#4D3E46" }),
            new ThemePalette("sun", "浅棕", "#BC9977", "#F0E3D4", "#292521",
                new[] { "#F8F1E8", "#383028", "#6C5D4D", "#EADCCC", "#FFFCF7", "#795B40", "#F1E5D8" },
                new[] { "#322E2A", "#F4EEE6", "#C3B7A9", "#524A40", "#3E3832", "#DCC5AB", "#4B4238" }),
            new ThemePalette("mint", "青绿", "#69A99C", "#DDEEE9", "#222B28",
                new[] { "#EDF6F4", "#253934", "#4B6A62", "#D5E8E3", "#F9FDFC", "#386D62", "#DEEEE9" },
                new[] { "#293230", "#EDF5F2", "#AFC4BE", "#41554F", "#343F3B", "#A3CFC2", "#3C4D47" }),
            new ThemePalette("sky", "淡紫", "#A39BC8", "#EBE5F5", "#27242F",
                new[] { "#F4F2FA", "#352F46", "#615875", "#E4DDEF", "#FCFAFF", "#66548B", "#EDE6F6" },
                new[] { "#302D36", "#F2EFF8", "#C1B9D0", "#4B4657", "#3B3743", "#CDBFE5", "#464050" })
        };
        private static readonly Dictionary<string, ThemePalette> byId = Build();
        private static Dictionary<string, ThemePalette> Build()
        {
            Dictionary<string, ThemePalette> result = new Dictionary<string, ThemePalette>(StringComparer.OrdinalIgnoreCase);
            foreach (ThemePalette palette in All) result[palette.Id] = palette;
            return result;
        }
        internal static string Normalize(string id) { return id != null && byId.ContainsKey(id) ? id.ToLowerInvariant() : DefaultId; }
        internal static ThemePalette Get(string id) { return byId[Normalize(id)]; }
        private static double Channel(byte value)
        {
            double number = value / 255.0;
            return number <= .04045 ? number / 12.92 : Math.Pow((number + .055) / 1.055, 2.4);
        }
        private static double Luminance(string hex)
        {
            Color colour = (Color)ColorConverter.ConvertFromString(hex);
            return .2126 * Channel(colour.R) + .7152 * Channel(colour.G) + .0722 * Channel(colour.B);
        }
        internal static double Contrast(string first, string second)
        {
            double a = Luminance(first), b = Luminance(second);
            return (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05);
        }
        internal static string AccentText(string id, bool dark)
        {
            ThemePalette palette = ThemeCatalog.Get(id);
            string accent = (dark ? palette.Dark : palette.Light)[5];
            return AccentForeground(accent);
        }
        internal static string AccentForeground(string accent)
        { return Contrast(accent, "#FFFFFF") >= Contrast(accent, "#202020") ? "#FFFFFF" : "#202020"; }
    }

    internal struct ReminderDue
    {
        internal bool Interval, Daily, Snoozed;
        internal bool Any { get { return Interval || Daily || Snoozed; } }
    }

    internal static class ReminderScheduler
    {
        // Scan only for due candidates; sorting the entire display list is not
        // necessary on an idle maintenance tick. Strict comparison preserves the
        // existing stable display order for simultaneous reminders.
        internal static TodoItem FirstDue(AppState state, DateTime local, DateTime utc, out ReminderDue selectedDue)
        {
            TodoItem selected = null; selectedDue = new ReminderDue();
            foreach (TodoItem item in state.Items)
            {
                if (item.Deleted || item.IsCompleted ||
                    (item.ReminderSnoozeUntil == 0 && item.ReminderIntervalMinutes == 0 && item.DailyReminderMinutesPlusOne == 0)) continue;
                ReminderDue due = Due(item, local, utc);
                if (!due.Any || (selected != null && Compare(state, item, selected) >= 0)) continue;
                selected = item; selectedDue = due;
            }
            return selected;
        }
        private static int Compare(AppState state, TodoItem a, TodoItem b)
        {
            int pinned = b.Pinned.CompareTo(a.Pinned); if (pinned != 0) return pinned;
            if (state.PendingSort == "Manual") { int order = a.SortOrder.CompareTo(b.SortOrder); if (order != 0) return order; }
            return state.PendingSort == "Descending" ? b.CreatedAt.CompareTo(a.CreatedAt) : a.CreatedAt.CompareTo(b.CreatedAt);
        }
        internal static ReminderDue Due(TodoItem item, DateTime localNow, DateTime utcNow)
        {
            ReminderDue due = new ReminderDue();
            if (item == null || item.Deleted || item.IsCompleted) return due;
            if (item.ReminderSnoozeUntil > 0)
            {
                if (utcNow.Ticks >= item.ReminderSnoozeUntil) due.Snoozed = true;
                return due;
            }
            if (item.ReminderIntervalMinutes > 0 && item.LastIntervalReminderAt > 0)
                due.Interval = utcNow.Ticks - item.LastIntervalReminderAt >= TimeSpan.FromMinutes(item.ReminderIntervalMinutes).Ticks;
            if (item.DailyReminderMinutesPlusOne > 0)
            {
                int target = item.DailyReminderMinutesPlusOne - 1;
                due.Daily = localNow.Hour * 60 + localNow.Minute >= target && item.LastDailyReminderDate != localNow.ToString("yyyy-MM-dd");
            }
            return due;
        }
        internal static void MarkShown(TodoItem item, ReminderDue due, DateTime localNow, DateTime utcNow)
        {
            if (due.Interval) item.LastIntervalReminderAt = utcNow.Ticks;
            if (due.Daily) item.LastDailyReminderDate = localNow.ToString("yyyy-MM-dd");
            if (due.Snoozed) item.ReminderSnoozeUntil = 0;
        }
    }
}
