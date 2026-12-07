using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.Serialization;

namespace DesktopTodo
{
    [DataContract]
    internal struct DisplayPlacement
    {
        [DataMember] internal double X, Y, Width, Height;
    }

    internal static class DisplayLayout
    {
        internal static void Validate(AppState state)
        {
            if (state.DisplayLayouts == null) return;
            foreach (var entry in state.DisplayLayouts.ToArray())
            {
                DisplayPlacement p = entry.Value;
                if (String.IsNullOrWhiteSpace(entry.Key) || !Valid(p.X, -100000, 100000) ||
                    !Valid(p.Y, -100000, 100000) || !Valid(p.Width, 320, 900) || !Valid(p.Height, 360, 1300))
                    state.DisplayLayouts.Remove(entry.Key);
            }
        }

        private static bool Valid(double value, double min, double max)
        { return value >= min && value <= max; }

        internal static bool TryGet(AppState state, string key, out DisplayPlacement placement)
        {
            placement = new DisplayPlacement();
            return state.DisplayLayouts != null && !String.IsNullOrEmpty(key) && state.DisplayLayouts.TryGetValue(key, out placement);
        }

        internal static Native.MonitorArea Find(string key, IEnumerable<Native.MonitorArea> monitors)
        { return String.IsNullOrEmpty(key) ? null : monitors.FirstOrDefault(m => m.LayoutKey == key); }

        internal static void Store(AppState state, string key, Rectangle work, double scale, int x, int y, double width, double height)
        { Store(state, key, FromPixels(work, scale, x, y, width, height)); }

        private static void Store(AppState state, string key, DisplayPlacement placement)
        {
            if (String.IsNullOrEmpty(key)) return;
            if (state.DisplayLayouts == null) state.DisplayLayouts = new Dictionary<string, DisplayPlacement>();
            state.DisplayLayouts[key] = placement;
        }

        private static DisplayPlacement FromPixels(Rectangle work, double scale, int x, int y, double width, double height)
        {
            return new DisplayPlacement
            {
                X = (x - (double)work.Left) / scale, Y = (y - (double)work.Top) / scale,
                Width = Math.Max(320, Math.Min(900, width)), Height = Math.Max(360, Math.Min(1300, height))
            };
        }

        internal static DisplayPlacement Default(AppState state, Rectangle work, double scale)
        {
            double width = Math.Max(320, Math.Min(900, 360 * state.DefaultScalePercent / 100.0));
            double height = Math.Max(360, Math.Min(1300, 520 * state.DefaultScalePercent / 100.0));
            bool left = state.DefaultCorner == "TopLeft" || state.DefaultCorner == "BottomLeft";
            bool bottom = state.DefaultCorner == "BottomLeft" || state.DefaultCorner == "BottomRight";
            return new DisplayPlacement { Width = width, Height = height,
                X = left ? 32 : work.Width / scale - width - 32,
                Y = bottom ? work.Height / scale - height - 32 : 52 };
        }

        internal static Native.Rect Fit(DisplayPlacement placement, Rectangle work, double scale)
        {
            double fit = Math.Min(1, Math.Min(work.Width / (placement.Width * scale), work.Height / (placement.Height * scale)));
            int width = Math.Max(1, (int)Math.Round(placement.Width * scale * fit));
            int height = Math.Max(1, (int)Math.Round(placement.Height * scale * fit));
            int x = Math.Max(work.Left, Math.Min(work.Right - width, work.Left + (int)Math.Round(placement.X * scale)));
            int y = Math.Max(work.Top, Math.Min(work.Bottom - height, work.Top + (int)Math.Round(placement.Y * scale)));
            return new Native.Rect { Left = x, Top = y, Right = x + width, Bottom = y + height };
        }

        internal static void Activate(AppState state, string key, DisplayPlacement placement, Native.Rect rect)
        {
            state.LayoutDisplay = key;
            state.X = rect.Left; state.Y = rect.Top; state.PositionSet = true;
            state.Width = placement.Width; state.Height = placement.Height;
        }

        internal static void MigrateSecondary(AppState state, Native.MonitorArea monitor, double scale)
        {
            DisplayPlacement saved;
            if (!TryGet(state, monitor.LayoutKey, out saved) && TryGetForMonitor(state, monitor, scale, out saved))
                Store(state, monitor.LayoutKey, saved);
        }

        internal static bool TryGetForMonitor(AppState state, Native.MonitorArea monitor, double scale, out DisplayPlacement placement)
        {
            if (TryGet(state, monitor.LayoutKey, out placement)) return true;
            if (!state.SecondaryPositionSet || monitor.IsPrimary ||
                !String.Equals(state.SecondaryDeviceName, monitor.DeviceName, StringComparison.OrdinalIgnoreCase)) return false;
            placement = FromPixels(monitor.Work, scale, monitor.Work.Left + state.SecondaryOffsetX,
                monitor.Work.Top + state.SecondaryOffsetY, state.SecondaryWidth, state.SecondaryHeight);
            return true;
        }
    }
}
