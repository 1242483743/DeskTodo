using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ellipse = System.Windows.Shapes.Ellipse;

namespace DesktopTodo
{
    public sealed partial class TodoWindow
    {
        internal static int CheckRenderingRegressions(string directory)
        {
            Directory.CreateDirectory(directory);
            var report = new StringBuilder();
            bool failed = false;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var view = new TodoWindow(new AppState { DesktopMode = false, Locked = false, Language = "zh-CN", WindowOpacityPercent = 70 });
            Action<bool, string> check = delegate(bool pass, string name)
            { report.AppendLine((pass ? "PASS: " : "FAIL: ") + name); failed |= !pass; };
            try
            {
                view.Window.Show(); view.InitializeNative(true, false, IntPtr.Zero); view.Window.UpdateLayout();
                view.CheckRepeatWindowDrag(check);
                view.CheckPressGlyphBounds(check);
                CheckCrossDisplayPreview(false, check);
                CheckCrossDisplayPreview(true, check);
                CheckFittedWindowPreview(check);
                CheckAdminCorners(directory, check);
            }
            catch (Exception error) { failed = true; report.AppendLine(error.ToString()); }
            finally
            {
                view.Window.Close(); app.Shutdown();
                File.WriteAllText(Path.Combine(directory, "rendering-report.txt"), report.ToString(), Encoding.UTF8);
            }
            return failed ? 1 : 0;
        }

        private void CheckRepeatWindowDrag(Action<bool, string> check)
        {
            Native.Rect rect;
            Native.PhysicalWindowRect(Desktop.Handle, out rect);
            Native.Point start = new Native.Point { X = rect.Left + 50, Y = rect.Top + 25 };
            Native.Point release = new Native.Point { X = start.X - 35, Y = start.Y + 8 };
            BeginWindowMove(start); ContinueWindowMove(release);
            IntPtr first = MovePreviewHandle;
            var card = Control<Border>("Card");
            check(GestureWindowClip.PixelsSuppressed(Desktop.Handle) && Math.Abs(card.Opacity - .7) < .001,
                "The live window remains ready to present its pixels while native clipping hides it (card opacity=" + card.Opacity + ").");
            FinishWindowMoveForTest(true, release);
            BeginWindowMove(release); ContinueWindowMove(start);
            IntPtr second = MovePreviewHandle;
            bool duplicate = first != second && Native.IsWindowVisible(first) && Native.IsWindowVisible(second);
            check(first != IntPtr.Zero && second != IntPtr.Zero && !duplicate,
                "Release then immediately drag again: one visible native drag surface (duplicate=" + duplicate + ").");
            FinishWindowMoveForTest(true, start);
            check(PumpMorphUntil(delegate { return !Native.IsWindow(first) && !Native.IsWindow(second); }, 800) &&
                Math.Abs(Control<Border>("Card").Opacity - .7) < .001 && !GestureWindowClip.PixelsSuppressed(Desktop.Handle),
                "Release cleans up previews and restores the semi-transparent card.");

            bool clean = true;
            for (int gesture = 0; gesture < 12; gesture++)
            {
                Native.PhysicalWindowRect(Desktop.Handle, out rect);
                start = new Native.Point { X = rect.Left + 50, Y = rect.Top + 25 };
                BeginWindowMove(start);
                IntPtr surface = IntPtr.Zero;
                for (int step = 1; step <= 6; step++)
                {
                    int distance = (int)Math.Ceiling(Math.Max(12, SystemParameters.MinimumHorizontalDragDistance * dragScale + 2));
                    release = new Native.Point { X = start.X + (gesture % 2 == 0 ? -1 : 1) * (distance + step * 4), Y = start.Y + step };
                    ContinueWindowMove(release);
                    if (surface == IntPtr.Zero) surface = MovePreviewHandle;
                    clean &= surface != IntPtr.Zero && MovePreviewHandle == surface && Native.IsWindowVisible(surface) &&
                        GestureWindowClip.PixelsSuppressed(Desktop.Handle);
                }
                FinishWindowMoveForTest(true, release);
                clean &= !Native.IsWindow(surface) && !GestureWindowClip.PixelsSuppressed(Desktop.Handle);
            }
            check(clean, "Twelve same-screen drag/release cycles keep exactly one surface in motion and retire it synchronously.");
        }

        private void CheckPressGlyphBounds(Action<bool, string> check)
        {
            SettingsOpen = true;
            Window.UpdateLayout();
            Button button = Control<Button>("SettingsBack");
            Grid page = Control<Grid>("SettingsPanel");
            InkContentPresenter text = TestVisuals<InkContentPresenter>(button).First();
            Func<Rect> bounds = delegate { return text.TransformToVisual(page).TransformBounds(new Rect(text.RenderSize)); };
            Rect before = bounds();
            button.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                { RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent });
            var layer = AdornerLayer.GetAdornerLayer(button);
            PumpMorphUntil(delegate
            {
                var adorners = layer == null ? null : layer.GetAdorners(button);
                return bounds() != before || (adorners != null && adorners.Any(adorner => adorner.Opacity > .12));
            }, 350);
            Rect pressed = bounds();
            check(before.Width > 0 && before == pressed, "Text position and size are stable during press (" + before + " -> " + pressed + ").");
            button.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                { RoutedEvent = UIElement.PreviewMouseLeftButtonUpEvent });
            bool stable = true;
            check(PumpMorphUntil(delegate
            {
                stable &= bounds() == before;
                return layer.GetAdorners(button) == null;
            }, 600) && stable, "The pressed fill fades out with the glyphs fixed through the release frames.");
        }

        private static void CheckCrossDisplayPreview(bool desktopMode, Action<bool, string> check)
        {
            Native.MonitorArea[] displays = Native.PhysicalMonitors().ToArray();
            Native.MonitorArea origin = displays.FirstOrDefault(display => !display.IsPrimary);
            Native.MonitorArea target = displays.FirstOrDefault(display => display.IsPrimary);
            if (origin == null || target == null) return;

            double originScale = Native.MonitorScale(origin.Handle), targetScale = Native.MonitorScale(target.Handle);
            var state = new AppState { DesktopMode = desktopMode, Locked = false, Language = "zh-CN", LayoutDisplay = origin.LayoutKey };
            DisplayLayout.Store(state, origin.LayoutKey, origin.Work, originScale, origin.Work.Left + 36, origin.Work.Top + 30, 400, 900);
            DisplayLayout.Store(state, target.LayoutKey, target.Work, targetScale, target.Work.Left + 60, target.Work.Top + 40, 550, 510);
            var view = new TodoWindow(state);
            Window host = null;
            try
            {
                if (desktopMode)
                {
                    host = new Window { Width = 620, Height = 800, WindowStyle = WindowStyle.None, ShowInTaskbar = false };
                    host.Show();
                    Native.TestSurface = new WindowInteropHelper(host).Handle;
                    Native.SetWindowPos(Native.TestSurface, IntPtr.Zero, origin.Work.Left, origin.Work.Top, 0, 0,
                        1 | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
                }
                var marker = new Ellipse { Width = 40, Height = 40, Fill = Brushes.Magenta,
                    HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(8, 60, 0, 0), IsHitTestVisible = false };
                Panel.SetZIndex(marker, 100);
                view.Control<Grid>("CardContent").Children.Add(marker);
                view.Window.Show(); view.InitializeNative(!desktopMode, false, Native.TestSurface); view.Window.UpdateLayout();
                Native.Rect rebuilt = new Native.Rect();
                view.RebuildRequested = delegate
                {
                    var next = new TodoWindow(state);
                    try
                    {
                        next.Window.Show(); next.InitializeNative(false, false, Native.TestSurface);
                        Native.PhysicalWindowRect(next.Desktop.Handle, out rebuilt);
                    }
                    finally { next.Window.Close(); }
                };
                Native.Rect card;
                Native.PhysicalWindowRect(view.Desktop.Handle, out card);
                var start = new Native.Point { X = card.Left + 50, Y = card.Top + 25 };
                var release = new Native.Point { X = target.Work.Left + target.Work.Width / 2, Y = target.Work.Top + 70 };
                for (int visit = 0; visit < 2; visit++)
                {
                    DisplayPlacement placement;
                    if (!DisplayLayout.TryGet(state, target.LayoutKey, out placement)) placement = DisplayLayout.Default(state, target.Work, targetScale);
                    Native.Rect expected = DisplayLayout.Fit(placement, target.Work, targetScale);
                    view.BeginWindowMove(start);
                    view.ContinueWindowMove(release);
                    Native.Rect preview;
                    bool hasPreview = Native.PhysicalWindowRect(view.MovePreviewHandle, out preview);
                    Native.Rect planned = view.dragTarget;
                    System.Drawing.Size ink = hasPreview ? ReadPreviewMarker(preview) : System.Drawing.Size.Empty;
                    view.FinishWindowMoveForTest(true, release);
                    Native.Rect settled;
                    if (desktopMode) settled = rebuilt;
                    else Native.PhysicalWindowRect(view.Desktop.Handle, out settled);
                    check(hasPreview && SameGestureSize(planned, expected) && SameGestureSize(preview, expected) && SameGestureSize(settled, expected),
                        (desktopMode ? "Desktop mode: " : "Window mode: ") + (visit == 0 ? "Saved target layout" : "First visit default") +
                        " uses one size while held and after release. Planned=" + GestureSize(planned) + ", preview=" +
                        GestureSize(preview) + ", released=" + GestureSize(settled) + ", expected=" + GestureSize(expected));
                    check(ink.Width > 0 && Math.Abs(ink.Width - ink.Height) <= 3,
                        "The held preview keeps a circular control round across different layout ratios: " + ink.Width + "x" + ink.Height);
                    state.LayoutDisplay = origin.LayoutKey;
                    state.DisplayLayouts.Remove(target.LayoutKey);
                    view.PlaceOnScreen(false);
                    if (desktopMode) view.Window.Show();
                    PumpMorphUntil(delegate { return settlingMovePreview == null; }, 800);
                }
            }
            finally { view.Window.Close(); if (host != null) host.Close(); Native.TestSurface = IntPtr.Zero; }
        }

        private static bool SameGestureSize(Native.Rect first, Native.Rect second)
        {
            return first.Right - first.Left == second.Right - second.Left && first.Bottom - first.Top == second.Bottom - second.Top;
        }

        private static string GestureSize(Native.Rect rect)
        { return (rect.Right - rect.Left) + "x" + (rect.Bottom - rect.Top); }

        private static System.Drawing.Size ReadPreviewMarker(Native.Rect rect)
        {
            GesturePreview.FlushComposition();
            using (new Native.PhysicalDpiScope())
            using (var image = new System.Drawing.Bitmap(Math.Min(170, rect.Right - rect.Left), Math.Min(240, rect.Bottom - rect.Top)))
            {
                using (var graphics = System.Drawing.Graphics.FromImage(image))
                {
                    IntPtr source = GetDC(IntPtr.Zero);
                    IntPtr target = graphics.GetHdc();
                    try
                    {
                        if (!BitBlt(target, 0, 0, image.Width, image.Height, source, rect.Left, rect.Top, 0x40CC0020))
                            throw new InvalidOperationException("Could not sample the native drag surface.");
                    }
                    finally { graphics.ReleaseHdc(target); ReleaseDC(IntPtr.Zero, source); }
                }
                int left = image.Width, top = image.Height, right = -1, bottom = -1;
                for (int y = 0; y < image.Height; y++)
                for (int x = 0; x < image.Width; x++)
                {
                    System.Drawing.Color value = image.GetPixel(x, y);
                    if (value.R < 225 || value.B < 225 || value.G > 35) continue;
                    left = Math.Min(left, x); top = Math.Min(top, y);
                    right = Math.Max(right, x); bottom = Math.Max(bottom, y);
                }
                return right < left ? System.Drawing.Size.Empty : new System.Drawing.Size(right - left + 1, bottom - top + 1);
            }
        }

        private static void CheckFittedWindowPreview(Action<bool, string> check)
        {
            Native.MonitorArea monitor = Native.PhysicalMonitors().FirstOrDefault(display => display.IsPrimary);
            if (monitor == null) return;
            double scale = Native.MonitorScale(monitor.Handle);
            if (monitor.Work.Height >= 1280 * scale) return;
            var state = new AppState { DesktopMode = false, Locked = false, Language = "zh-CN", LayoutDisplay = monitor.LayoutKey };
            DisplayLayout.Store(state, monitor.LayoutKey, monitor.Work, scale, monitor.Work.Left + 30, monitor.Work.Top, 580, 1280);
            var view = new TodoWindow(state);
            try
            {
                view.Window.Show(); view.InitializeNative(true, false, IntPtr.Zero); view.Window.UpdateLayout();
                Native.Rect startRect, preview;
                Native.PhysicalWindowRect(view.Desktop.Handle, out startRect);
                var start = new Native.Point { X = startRect.Left + 46, Y = startRect.Top + 26 };
                view.BeginWindowMove(start);
                view.ContinueWindowMove(new Native.Point { X = start.X + 22, Y = start.Y + 16 });
                Native.PhysicalWindowRect(view.MovePreviewHandle, out preview);
                view.FinishWindowMoveForTest(false);
                check(SameGestureSize(startRect, preview), "A fit-to-work-area card holds its size when dragged on the same screen: " +
                    GestureSize(startRect) + " -> " + GestureSize(preview));
            }
            finally { view.Window.Close(); }
        }

        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr window, IntPtr dc);
        [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr target, int x, int y, int width, int height,
            IntPtr source, int sourceX, int sourceY, uint operation);

        private static void CheckAdminCorners(string directory, Action<bool, string> check)
        {
            using (var admin = new LanAdminWindow(new AppState { FrostedGlass = true }, Path.Combine(directory, "admin-corners")))
            {
                Window window = admin.Window;
                window.Show(); window.UpdateLayout();
                var image = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                image.Render(window);
                int[] cornerAlpha = {
                    ReadAlpha(image, 1, 1), ReadAlpha(image, image.PixelWidth - 2, 1),
                    ReadAlpha(image, 1, image.PixelHeight - 2), ReadAlpha(image, image.PixelWidth - 2, image.PixelHeight - 2)
                };
                check(cornerAlpha.All(alpha => alpha == 0) && ReadAlpha(image, image.PixelWidth / 2, 2) > 230,
                    "LAN manager has four clear outer corners and a continuous top edge. Corner alpha=" + String.Join(",", cornerAlpha));
                SaveMorphFrame(window, directory, "lan-admin-corners.png");
                window.Close();
            }
        }

        private static byte ReadAlpha(BitmapSource image, int x, int y)
        {
            byte[] data = new byte[4];
            image.CopyPixels(new Int32Rect(x, y, 1, 1), data, 4, 0);
            return data[3];
        }
    }
}
