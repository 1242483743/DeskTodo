using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DesktopTodo
{
    public sealed partial class TodoWindow
    {
        private readonly List<SectionReveal> advancedReveals = new List<SectionReveal>();
        private readonly Dictionary<Grid, Action> taskCheckMotions = new Dictionary<Grid, Action>();

        private static void AddSettingsFocusOutline(Button button)
        {
            Border surface = null;
            InputOutline outline = null;
            Thickness idleThickness = new Thickness();
            Action update = delegate
            {
                if (outline == null) return;
                bool selected = button.IsKeyboardFocused;
                surface.BorderThickness = selected ? new Thickness(0) : idleThickness;
                outline.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
            };
            button.Loaded += delegate
            {
                var current = button.Template.FindName("Surface", button) as Border;
                if (current == null || current == surface) return;
                var host = VisualTreeHelper.GetParent(current) as Grid;
                if (host == null) return;
                surface = current;
                idleThickness = surface.BorderThickness;
                outline = new InputOutline { BorderThickness = new Thickness(1.55), CornerRadius = new CornerRadius(9.1),
                    UseLayoutRounding = false, SnapsToDevicePixels = false, IsHitTestVisible = false };
                outline.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
                host.Children.Add(outline);
                update();
            };
            button.IsKeyboardFocusedChanged += delegate { update(); };
        }

        private void ScrollAdvancedPreviewIntoView(SectionReveal reveal)
        {
            ScrollViewer scroll = settingsCategoryScroll;
            if (!reveal.IsOpening || scroll == null || !scroll.IsAncestorOf(reveal)) return;
            double visibleBottom = reveal.TranslatePoint(new Point(0, Math.Min(80, reveal.ActualHeight)), scroll).Y;
            double delta = visibleBottom - scroll.ViewportHeight + 4;
            if (delta > 1) scroll.ScrollToVerticalOffset(scroll.VerticalOffset + delta);
        }

        private void FinishAdvancedReveals()
        { foreach (SectionReveal reveal in advancedReveals) reveal.Finish(); }


        private bool TryAnimateTaskCheck(Grid row, CheckBox check)
        {
            if (!MotionEnabled || !row.IsVisible) return false;
            check.ApplyTemplate();
            var box = check.Template.FindName("Box", check) as Ellipse;
            var tick = check.Template.FindName("Tick", check) as Path;
            var circle = box == null ? null : VisualTreeHelper.GetParent(box) as Grid;
            if (tick == null || circle == null || taskCheckMotions.ContainsKey(row)) return false;

            check.IsEnabled = false;
            Transform original = circle.RenderTransform;
            var scale = new ScaleTransform(1, 1, 8, 8);
            circle.RenderTransform = scale;
            var settle = new CubicEase { EasingMode = EasingMode.EaseOut };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(.76, 1, TimeSpan.FromMilliseconds(145)) { EasingFunction = settle });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(.76, 1, TimeSpan.FromMilliseconds(145)) { EasingFunction = settle });
            box.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(.46, 1, TimeSpan.FromMilliseconds(115)) { EasingFunction = settle });
            int departAfterMilliseconds = 117;
            if (check.IsChecked == true)
            {
                tick.Opacity = 0;
                tick.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(105))
                    { BeginTime = TimeSpan.FromMilliseconds(28), EasingFunction = settle });
                // Give the completed checkmark a moment at full opacity.
                departAfterMilliseconds = 225;
            }
            var depart = new DoubleAnimation(1, .14, TimeSpan.FromMilliseconds(95))
            { BeginTime = TimeSpan.FromMilliseconds(departAfterMilliseconds), EasingFunction = settle };
            taskCheckMotions.Add(row, delegate
            {
                row.BeginAnimation(UIElement.OpacityProperty, null);
                box.BeginAnimation(UIElement.OpacityProperty, null);
                tick.BeginAnimation(UIElement.OpacityProperty, null); tick.Opacity = 1;
                circle.RenderTransform = original;
                check.IsEnabled = true;
            });
            depart.Completed += delegate
            {
                Action finish;
                if (!taskCheckMotions.TryGetValue(row, out finish)) return;
                taskCheckMotions.Remove(row);
                finish();
                if (taskCheckMotions.Count == 0 && Window.IsVisible) Refresh();
            };
            row.BeginAnimation(UIElement.OpacityProperty, depart);
            return true;
        }

        private void FinishTaskChecks(bool refresh)
        {
            if (taskCheckMotions.Count == 0) return;
            foreach (Action cleanup in taskCheckMotions.Values) cleanup();
            taskCheckMotions.Clear();
            if (refresh && IsReady) Refresh();
        }
    }
}

