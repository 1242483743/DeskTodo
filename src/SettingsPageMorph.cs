using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace DesktopTodo
{
    public sealed partial class TodoWindow
    {
        private RectangleGeometry settingsPageClip;
        private RectangleGeometry settingsSurfaceClip;
        private SolidColorBrush settingsSurfaceBrush;
        private PageMorph settingsPageMorph;

        private void InitializeSettingsPageMorph()
        {
            Control<Grid>("CardContent").SizeChanged += delegate { EndSettingsPageMorph(); };
            Window.IsVisibleChanged += delegate { if (!Window.IsVisible) EndSettingsPageMorph(); };
            Window.Closed += delegate { EndSettingsPageMorph(); };
        }

        private bool TrySettingsPageMorph(bool opening)
        {
            if (!Window.IsVisible || !MotionEnabled) return false;
            PageMorph previous = settingsPageMorph;
            if (previous != null && previous.Opening == opening) return true;
            if (previous == null && SettingsOpen == opening) return false;

            Grid host = Control<Grid>("CardContent");
            Grid main = Control<Grid>("MainPanel"), page = Control<Grid>("SettingsPanel");
            if (opening && main.Visibility != Visibility.Visible) return false;
            if (!opening) CloseSettingsCategory(false);
            main.Visibility = page.Visibility = Visibility.Visible;
            main.BeginAnimation(UIElement.OpacityProperty, null);
            page.BeginAnimation(UIElement.OpacityProperty, null);
            main.Opacity = page.Opacity = 1;
            Size available = host.RenderSize;
            Grid incoming = opening ? page : main;
            incoming.Measure(available);
            incoming.Arrange(new Rect(available));

            Button menu = Control<Button>("MenuButton");
            Rect anchor = menu.TransformToVisual(host).TransformBounds(new Rect(menu.RenderSize));
            ButtonPressFeedback.Clear(menu);
            Rect destination = new Rect(host.RenderSize);
            if (anchor.Width <= 0 || anchor.Height <= 0 || destination.Width <= 6 || destination.Height <= 6)
                return false;
            Point pageOrigin = page.TranslatePoint(new Point(), host);
            Color buttonColor = ((SolidColorBrush)Window.Resources["HoverBrush"]).Color;
            Color pageColor = ((SolidColorBrush)Window.Resources["SettingsPageBrush"]).Color;
            var buttonFrame = new PageFrame(anchor, 7, buttonColor, 0, 0);
            var pageFrame = new PageFrame(destination, 17 / contentScale, pageColor, 1, 1);
            settingsPageMorph = new PageMorph(opening, pageOrigin, previous == null ? (opening ? buttonFrame : pageFrame) : previous.Frame,
                opening ? pageFrame : buttonFrame);

            if (previous == null)
            {
                settingsPageClip = new RectangleGeometry();
                page.Clip = settingsPageClip;
                settingsSurfaceClip = new RectangleGeometry();
                settingsSurfaceBrush = new SolidColorBrush();
                Border surface = Control<Border>("SettingsPageSurface");
                surface.Clip = settingsSurfaceClip;
                surface.Background = settingsSurfaceBrush;
                CompositionTarget.Rendering += RenderSettingsPageMorph;
            }
            main.IsHitTestVisible = !opening;
            page.IsHitTestVisible = opening;
            PaintSettingsPageMorph(settingsPageMorph.Frame);
            if (opening)
            {
                Control<Grid>("GroupPanel").Visibility = Visibility.Collapsed;
                Control<FrameworkElement>("ReminderPanel").Visibility = Visibility.Collapsed;
                Control<Button>("SettingsBack").Focus();
            }
            return true;
        }

        private void RenderSettingsPageMorph(object sender, EventArgs args)
        {
            PageMorph motion = settingsPageMorph;
            if (motion == null) return;
            if (!MotionEnabled) { EndSettingsPageMorph(); return; }
            double time;
            if (!motion.Clock.TryAdvance((RenderingEventArgs)args, motion.Opening ? 240 : 160, out time)) return;
            PaintSettingsPageMorph(motion.At(time));
            if (time == 1) EndSettingsPageMorph();
        }

        private void PaintSettingsPageMorph(PageFrame frame)
        {
            PageMorph motion = settingsPageMorph;
            motion.Frame = frame;
            // The solid settings surface covers the home view as it expands.
            // Fading the entire underlying page adds a large blend at high DPI.
            Grid page = Control<Grid>("SettingsPanel");
            page.Children[0].Opacity = frame.Header;
            page.Children[1].Opacity = page.Children[2].Opacity = frame.List;
            page.Children[1].IsHitTestVisible = motion.Opening && frame.List > .56;
            var bounds = frame.Bounds;
            settingsSurfaceBrush.Color = frame.Color;
            settingsSurfaceClip.Rect = bounds;
            settingsSurfaceClip.RadiusX = settingsSurfaceClip.RadiusY = frame.Radius;
            bounds.Offset(-motion.PageOrigin.X, -motion.PageOrigin.Y);
            settingsPageClip.Rect = bounds;
            settingsPageClip.RadiusX = settingsPageClip.RadiusY = frame.Radius;
        }

        private void EndSettingsPageMorph()
        {
            PageMorph motion = settingsPageMorph;
            if (motion == null) return;
            settingsPageMorph = null;
            CompositionTarget.Rendering -= RenderSettingsPageMorph;
            Grid main = Control<Grid>("MainPanel"), page = Control<Grid>("SettingsPanel");
            main.Visibility = motion.Opening ? Visibility.Collapsed : Visibility.Visible;
            main.Opacity = 1;
            page.Visibility = motion.Opening ? Visibility.Visible : Visibility.Collapsed;
            main.IsHitTestVisible = page.IsHitTestVisible = page.Children[1].IsHitTestVisible = true;
            foreach (UIElement region in page.Children) region.Opacity = 1;
            page.Clip = null; settingsPageClip = null;
            Border surface = Control<Border>("SettingsPageSurface");
            surface.Clip = null;
            surface.SetResourceReference(Border.BackgroundProperty, "SettingsPageBrush");
            settingsSurfaceClip = null;
            settingsSurfaceBrush = null;
            if (!Window.IsVisible) return;
            if (!motion.Opening) Input.Focus();
            else Window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate
            {
                // System startup and monitor information can be refreshed once
                // the settings page has reached its settled position.
                if (Window.IsVisible && SettingsOpen && settingsPageMorph == null) RefreshSettings(true);
            }));
        }

        private struct PageFrame
        {
            internal readonly Rect Bounds;
            internal readonly double Radius, Header, List;
            internal readonly Color Color;
            internal PageFrame(Rect bounds, double radius, Color color, double header, double list)
            { Bounds = bounds; Radius = radius; Color = color; Header = header; List = list; }
        }

        private sealed class PageMorph
        {
            internal readonly MorphFrameClock Clock = new MorphFrameClock();
            internal readonly bool Opening;
            internal readonly Point PageOrigin;
            internal PageFrame Frame;
            private readonly PageFrame from, to;

            internal PageMorph(bool opening, Point origin, PageFrame from, PageFrame to)
            { Opening = opening; PageOrigin = origin; this.from = Frame = from; this.to = to; }

            internal PageFrame At(double time)
            {
                if (time >= 1) return to;
                double remaining = 1 - time;
                var bounds = Interpolate(from.Bounds, to.Bounds, Smooth(time));
                if (Opening)
                {
                    // Establish the header across the card before revealing
                    // the deeper list, so the moving surface carries content.
                    double across = 1 - Math.Pow(remaining, 7);
                    bounds.X = Lerp(from.Bounds.X, to.Bounds.X, across);
                    bounds.Y = Lerp(from.Bounds.Y, to.Bounds.Y, across);
                    bounds.Width = Lerp(from.Bounds.Width, to.Bounds.Width, across);
                }
                double headerProgress = Opening ? Stage(time, .17, .46) : Stage(time, .06, .58);
                double listProgress = Opening ? Stage(time, .27, .69) : Stage(time, 0, .44);
                double cover = Math.Max(0, Math.Min(1, (PageOrigin.X - bounds.Left) / 5));
                float tint = (float)Smooth(time);
                Color color = to.Color == from.Color ? to.Color : from.Color + (to.Color - from.Color) * tint;
                return new PageFrame(bounds, Lerp(from.Radius, to.Radius, EaseOut(time)), color,
                    Math.Min(cover, Lerp(from.Header, to.Header, headerProgress)),
                    Math.Min(cover, Lerp(from.List, to.List, listProgress)));
            }

            private static double Stage(double t, double start, double finish)
            { return Smooth(Math.Max(0, Math.Min(1, (t - start) / (finish - start)))); }
        }
    }
}
