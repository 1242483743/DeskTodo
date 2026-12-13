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
            new ThemePalette("graphite", "柔白", "#B9C3D0", "#ECEFF4", "#1F2228",
                new[] { "#F6F7F9", "#1C2430", "#586373", "#D8DEE6", "#FFFFFF", "#354E70", "#E5EBF3" },
                new[] { "#272A30", "#F1F4F8", "#B3BDCB", "#444A55", "#30343D", "#B6CEED", "#3C4553" }),
            new ThemePalette("forest", "灰绿", "#87A294", "#E1EBE5", "#202923",
                new[] { "#F1F6F2", "#202F28", "#52665B", "#D4E1D8", "#FCFEFC", "#39674F", "#E1EDE5" },
                new[] { "#28312C", "#F0F6F1", "#B2C4B8", "#435249", "#313D35", "#A4D3B4", "#3E5045" }),
            new ThemePalette("ocean", "浅蓝", "#82AFD4", "#DEEBF6", "#1D2631",
                new[] { "#EFF6FC", "#1F3043", "#4B6279", "#D0E0F0", "#FCFEFF", "#2F6592", "#DCECF9" },
                new[] { "#262F3A", "#EDF5FF", "#B2C6D9", "#415369", "#303C4C", "#A1CFFA", "#394D63" }),
            new ThemePalette("coral", "浅粉", "#D89BAD", "#F5E4EA", "#2C2027",
                new[] { "#FCF3F6", "#39262F", "#715461", "#ECD7DF", "#FFFEFE", "#914A63", "#F6E1E9" },
                new[] { "#332A30", "#FFF1F6", "#D1BAC5", "#594651", "#41343D", "#F0ABC3", "#513C47" }),
            new ThemePalette("sun", "浅棕", "#BA987D", "#EFE5DC", "#2A2420",
                new[] { "#F9F5F0", "#352C26", "#6C5B50", "#E8DCD1", "#FFFDFC", "#79553E", "#F0E5DC" },
                new[] { "#312C28", "#F8F3EF", "#CDBEB1", "#564A42", "#3E3732", "#E1BFA2", "#504339" }),
            new ThemePalette("mint", "青绿", "#64B7AA", "#D9EFEB", "#192A29",
                new[] { "#EDF8F6", "#183531", "#436763", "#CCE6E1", "#FAFFFE", "#206E64", "#D7F0EB" },
                new[] { "#243130", "#E9FAF7", "#AECBC6", "#3D5653", "#2C3D3B", "#86DBCC", "#36514E" }),
            new ThemePalette("sky", "淡紫", "#A99AD5", "#EAE5F7", "#262232",
                new[] { "#F6F4FC", "#2D283F", "#605A77", "#E1DCF1", "#FEFDFF", "#675596", "#ECE7FA" },
                new[] { "#2E2B38", "#F4F1FD", "#C3BCD8", "#4D485E", "#3B3649", "#C7B6F8", "#4A425F" })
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
