using System;
using System.Drawing;
using System.IO;
using System.Runtime.Serialization.Json;

namespace DesktopTodo
{
    internal static partial class Tests
    {
        private static void CheckDisplayLayouts58(Action<bool, string> check)
        {
            Native.MonitorArea main = new Native.MonitorArea { DeviceName = "test-main", IsPrimary = true, Work = new Rectangle(0, 0, 1920, 1040) };
            Native.MonitorArea side = new Native.MonitorArea { DeviceName = "test-side", Work = new Rectangle(-1600, -100, 1600, 1000) };
            AppState state = new AppState();
            DisplayLayout.Store(state, main.LayoutKey, main.Work, 1.25, 125, 250, 440, 640);
            DisplayLayout.Store(state, side.LayoutKey, side.Work, 1.5, -1300, 50, 500, 760);

            DisplayPlacement left, right;
            check(DisplayLayout.TryGet(state, main.LayoutKey, out left) && left.X == 100 && left.Y == 200 && left.Width == 440, "main screen records its own logical offsets and size");
            check(DisplayLayout.TryGet(state, side.LayoutKey, out right) && right.X == 200 && right.Y == 100 && right.Width == 500, "secondary screen records its own offsets with a negative desktop origin");
            DisplayLayout.Activate(state, side.LayoutKey, right, DisplayLayout.Fit(right, side.Work, 1.5));
            DisplayLayout.Store(state, side.LayoutKey, side.Work, 1.5, -1270, 80, 420, 680);
            check(DisplayLayout.TryGet(state, main.LayoutKey, out left) && left.X == 100 && left.Y == 200 && left.Height == 640, "moving and resizing the secondary layout does not overwrite the main layout");

            Native.Rect scaled = DisplayLayout.Fit(left, new Rectangle(1920, 80, 2400, 1600), 1.75);
            check(scaled.Left == 2095 && scaled.Top == 430 && scaled.Right - scaled.Left == 770 && scaled.Bottom - scaled.Top == 1120, "restore follows a changed monitor origin and DPI");
            Rectangle tiny = new Rectangle(-800, 40, 800, 420);
            Native.Rect clamped = DisplayLayout.Fit(right, tiny, 1.5);
            check(clamped.Left >= tiny.Left && clamped.Top >= tiny.Top && clamped.Right <= tiny.Right && clamped.Bottom <= tiny.Bottom &&
                right.Width == 500 && right.Height == 760, "temporary work-area fit keeps the preferred dimensions");
            check(DisplayLayout.Find(state.LayoutDisplay, new[] { main }) == null &&
                DisplayLayout.Find(state.LayoutDisplay, new[] { main, side }) == side &&
                DisplayLayout.TryGet(state, side.LayoutKey, out right) && right.Width == 420, "disconnected screen remains identifiable and retains its last layout");

            AppState snapshot = state.CopyForSave(123);
            DisplayLayout.Store(state, side.LayoutKey, side.Work, 1.5, -1300, 50, 500, 760);
            check(DisplayLayout.TryGet(snapshot, side.LayoutKey, out right) && right.Width == 420, "background save uses an independent layout snapshot");
            using (MemoryStream bytes = new MemoryStream(Storage.Serialize(snapshot)))
            {
                AppState restored = (AppState)new DataContractJsonSerializer(typeof(AppState)).ReadObject(bytes);
                restored.Validate();
                check(restored.LayoutDisplay == side.LayoutKey && DisplayLayout.TryGet(restored, main.LayoutKey, out left) &&
                    left.Height == 640 && DisplayLayout.TryGet(restored, side.LayoutKey, out right) && right.Width == 420, "both layouts and the selected screen survive a JSON round trip");
            }

            AppState legacy = new AppState { SecondaryDeviceName = side.DeviceName, SecondaryPositionSet = true,
                SecondaryOffsetX = 300, SecondaryOffsetY = 150, SecondaryWidth = 500, SecondaryHeight = 760 };
            DisplayLayout.MigrateSecondary(legacy, main, 1);
            check(legacy.DisplayLayouts == null, "legacy secondary layout never gets assigned to the primary screen");
            DisplayLayout.MigrateSecondary(legacy, side, 1.5);
            check(DisplayLayout.TryGet(legacy, side.LayoutKey, out right) && right.X == 200 && right.Y == 100 && right.Height == 760, "legacy secondary layout migrates in matching screen coordinates");
            DisplayLayout.Store(legacy, side.LayoutKey, side.Work, 1.5, -1400, 20, 400, 600);
            DisplayLayout.MigrateSecondary(legacy, side, 1.5);
            check(DisplayLayout.TryGet(legacy, side.LayoutKey, out right) && right.Width == 400, "migration never replaces a newer per-screen layout");
        }
    }
}
