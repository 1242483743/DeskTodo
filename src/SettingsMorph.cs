using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DesktopTodo
{
    public sealed partial class TodoWindow
    {
        private const double SettingsShadeOpacity = .45;
        private const double SettingsModalEntryScale = .97;
        private const double SettingsModalEntryOffset = 8;
        private static readonly TimeSpan SettingsModalDuration = TimeSpan.FromMilliseconds(180);
        private Button settingsCategoryCloseButton;
        private System.Windows.Shapes.Rectangle settingsCategoryShade;

        private void InitializeSettingsCategoryTransition(Button close)
        {
            settingsCategoryCloseButton = close;
            Window.IsVisibleChanged += delegate
            {
                if (Window.IsVisible) return;
                FinishSettingsCategoryTransition();
                FinishTaskChecks(true);
            };
            Window.Closed += delegate
            {
                ResetSettingsCategoryTransition();
                FinishTaskChecks(false);
                FinishAdvancedReveals();
            };
        }

        private bool TryReopenSettingsCategory(Point pointer)
        {
            Button button;
            if (!settingsCategoryClosing || settingsCategoryAnchor == null ||
                !settingsCategoryButtons.TryGetValue(settingsCategoryAnchor, out button) || !button.IsVisible ||
                !button.TransformToVisual(settingsCategoryLayer).TransformBounds(new Rect(button.RenderSize)).Contains(pointer)) return false;
            OpenSettingsCategory(currentSettingsCategory, true);
            return true;
        }

        private void AnimateSettingsCategory(bool opening, bool newlyVisible)
        {
            Border surface = settingsCategorySurface;
            var current = surface.RenderTransform as TransformGroup;
            double startScale = newlyVisible ? SettingsModalEntryScale : current == null ? 1 : ((ScaleTransform)current.Children[0]).ScaleX;
            double startY = newlyVisible ? SettingsModalEntryOffset : current == null ? 0 : ((TranslateTransform)current.Children[1]).Y;
            double startOpacity = newlyVisible ? 0 : surface.Opacity;
            double startShade = newlyVisible ? 0 : settingsCategoryShade.Opacity;
            double endOpacity = opening ? 1 : 0;
            double endShade = opening ? SettingsShadeOpacity : 0;
            double endScale = opening ? 1 : SettingsModalEntryScale;
            double endY = opening ? 0 : SettingsModalEntryOffset;
            int version = settingsCategoryAnimationVersion;

            var scale = new ScaleTransform(startScale, startScale);
            var offset = new TranslateTransform(0, startY);
            surface.RenderTransform = new TransformGroup { Children = { scale, offset } };
            surface.BeginAnimation(UIElement.OpacityProperty, null);
            settingsCategoryShade.BeginAnimation(UIElement.OpacityProperty, null);
            surface.Opacity = startOpacity;
            settingsCategoryShade.Opacity = startShade;
            surface.IsHitTestVisible = opening;

            var ease = new CubicEase { EasingMode = opening ? EasingMode.EaseOut : EasingMode.EaseIn };
            var opacity = SettingsModalAnimation(startOpacity, endOpacity, ease);
            opacity.Completed += delegate
            {
                if (version != settingsCategoryAnimationVersion) return;
                if (opening) ResetSettingsCategoryTransition();
                else FinishSettingsCategoryClose(version);
            };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, SettingsModalAnimation(startScale, endScale, ease));
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, SettingsModalAnimation(startScale, endScale, ease));
            offset.BeginAnimation(TranslateTransform.YProperty, SettingsModalAnimation(startY, endY, ease));
            settingsCategoryShade.BeginAnimation(UIElement.OpacityProperty, SettingsModalAnimation(startShade, endShade, ease));
            surface.BeginAnimation(UIElement.OpacityProperty, opacity);
        }

        private static DoubleAnimation SettingsModalAnimation(double from, double to, IEasingFunction ease)
        { return new DoubleAnimation(from, to, SettingsModalDuration) { EasingFunction = ease }; }

        private void FinishSettingsCategoryTransition()
        {
            int version = ++settingsCategoryAnimationVersion;
            if (settingsCategoryClosing) FinishSettingsCategoryClose(version);
            else ResetSettingsCategoryTransition();
        }

        private void ResetSettingsCategoryTransition()
        {
            settingsCategorySurface.BeginAnimation(UIElement.OpacityProperty, null);
            settingsCategoryShade.BeginAnimation(UIElement.OpacityProperty, null);
            settingsCategorySurface.RenderTransform = Transform.Identity;
            settingsCategorySurface.Opacity = 1;
            settingsCategoryShade.Opacity = SettingsShadeOpacity;
            settingsCategorySurface.IsHitTestVisible = true;
        }

        private sealed class MorphFrameClock
        {
            private const double MaxFrameMilliseconds = 24;
            private readonly Stopwatch clock = Stopwatch.StartNew();
            private TimeSpan lastRenderingTime = TimeSpan.MinValue;
            private double lastUpdate, shownTime;

            internal bool TryAdvance(RenderingEventArgs frame, double duration, out double progress)
            {
                progress = 0;
                if (frame.RenderingTime == lastRenderingTime) return false;
                lastRenderingTime = frame.RenderingTime;

                // At normal cadence keep wall-clock timing. After a stall, resume
                // from the last painted shape and discard the missed time.
                double now = clock.Elapsed.TotalMilliseconds;
                shownTime += Math.Min(MaxFrameMilliseconds, now - lastUpdate);
                lastUpdate = now;
                progress = Math.Min(1, shownTime / duration);
                return true;
            }
        }

        private static double EaseOut(double t) { return 1 - (1 - t) * (1 - t) * (1 - t); }
        private static double Smooth(double t) { return t * t * (3 - 2 * t); }
        private static double Lerp(double a, double b, double t) { return a + (b - a) * t; }
        private static Rect Interpolate(Rect a, Rect b, double t)
        { return new Rect(Lerp(a.X, b.X, t), Lerp(a.Y, b.Y, t), Lerp(a.Width, b.Width, t), Lerp(a.Height, b.Height, t)); }
    }
}
