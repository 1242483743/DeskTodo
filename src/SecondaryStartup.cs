using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;

namespace DesktopTodo
{
    internal static class SecondaryStartup
    {
        internal static List<Native.MonitorArea> AvailableMonitors()
        {
            try { return Native.PhysicalMonitors(); }
            catch (Win32Exception) { return new List<Native.MonitorArea>(); }
        }

        internal static Native.MonitorArea Current(string deviceName)
        { return Select(AvailableMonitors(), deviceName); }

        // A saved Windows display name is preferred. One remaining secondary is a
        // safe fallback when Windows renumbers a display after a cable/port change.
        internal static Native.MonitorArea Select(IEnumerable<Native.MonitorArea> monitors, string deviceName)
        {
            List<Native.MonitorArea> secondary = monitors.Where(m => !m.IsPrimary).ToList();
            if (secondary.Count == 0) return null;
            if (!String.IsNullOrWhiteSpace(deviceName))
            {
                Native.MonitorArea exact = secondary.FirstOrDefault(m => String.Equals(m.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase));
                if (exact != null) return exact;
                return secondary.Count == 1 ? secondary[0] : null;
            }
            return secondary[0];
        }

        internal static void Capture(AppState state, Native.MonitorArea monitor, Native.Rect rect, bool userMoved = false)
        {
            if (monitor == null || monitor.IsPrimary) return;
            double scale = Native.MonitorScale(monitor.Handle);
            if (userMoved) state.SecondaryDeviceName = monitor.DeviceName;
            if (!String.IsNullOrEmpty(state.SecondaryDeviceName) &&
                !String.Equals(state.SecondaryDeviceName, monitor.DeviceName, StringComparison.OrdinalIgnoreCase)) return;
            state.SecondaryDeviceName = monitor.DeviceName;
            state.SecondaryOffsetX = rect.Left - monitor.Work.Left;
            state.SecondaryOffsetY = rect.Top - monitor.Work.Top;
            state.SecondaryWidth = Math.Max(320, Math.Min(900, (rect.Right - rect.Left) / scale));
            state.SecondaryHeight = Math.Max(360, Math.Min(1300, (rect.Bottom - rect.Top) / scale));
            state.SecondaryPositionSet = true;
        }

        internal static void Restore(AppState state, Native.MonitorArea monitor)
        {
            if (monitor == null || monitor.IsPrimary) return;
            double scale = Native.MonitorScale(monitor.Handle);
            DisplayLayout.MigrateSecondary(state, monitor, scale);
            DisplayPlacement saved;
            bool hasLayout = DisplayLayout.TryGet(state, monitor.LayoutKey, out saved);
            if (!hasLayout)
                saved = DisplayLayout.Default(state, monitor.Work, scale);
            Native.Rect rect = DisplayLayout.Fit(saved, monitor.Work, scale);
            if (!hasLayout)
                DisplayLayout.Store(state, monitor.LayoutKey, monitor.Work, scale, rect.Left, rect.Top, saved.Width, saved.Height);
            DisplayLayout.Activate(state, monitor.LayoutKey, saved, rect);
            state.SecondaryDeviceName = monitor.DeviceName;
        }

        // Return false only for an explicit exit request. A manual second launch
        // writes show.request so settings remain accessible without a secondary.
        internal static bool WaitForDisplay(string directory, Func<Native.MonitorArea> selectedMonitor, int pollMilliseconds = 2000)
        {
            string showRequest = Path.Combine(directory, "show.request");
            string exitRequest = Path.Combine(directory, "exit.request");
            while (true)
            {
                if (File.Exists(exitRequest)) { File.Delete(exitRequest); return false; }
                if (File.Exists(showRequest)) { File.Delete(showRequest); return true; }
                try { if (selectedMonitor() != null) return true; }
                catch (Win32Exception) { /* A display driver may be reconfiguring. Retry. */ }
                Thread.Sleep(pollMilliseconds);
            }
        }
    }
}
