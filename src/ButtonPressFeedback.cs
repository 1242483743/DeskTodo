using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace DesktopTodo
{
    internal static class ButtonPressFeedback
    {
        private static readonly DependencyProperty FeedbackProperty = DependencyProperty.RegisterAttached(
            "Feedback", typeof(Feedback), typeof(ButtonPressFeedback));
        private static bool installed;
        internal static void Install()
        {
            if (installed) return;
            installed = true;
            EventManager.RegisterClassHandler(typeof(ButtonBase), UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(OnButtonPress), true);
            EventManager.RegisterClassHandler(typeof(ButtonBase), UIElement.PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler(OnButtonRelease), true);
            EventManager.RegisterClassHandler(typeof(ButtonBase), Mouse.LostMouseCaptureEvent, new MouseEventHandler(OnButtonRelease), true);
            EventManager.RegisterClassHandler(typeof(ButtonBase), ButtonBase.ClickEvent, new RoutedEventHandler(OnButtonClick), true);
            EventManager.RegisterClassHandler(typeof(MenuItem), UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(OnMenuPress), true);
            EventManager.RegisterClassHandler(typeof(MenuItem), UIElement.PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler(OnMenuRelease), true);
            EventManager.RegisterClassHandler(typeof(MenuItem), UIElement.MouseLeaveEvent, new MouseEventHandler(OnMenuRelease), true);
        }

        private static bool IsTextButton(ButtonBase button)
        { return button.Content is string || button.Content is TextBlock || button.RenderSize.Width >= 62; }

        private static void OnButtonPress(object sender, MouseButtonEventArgs e)
        {
            var button = (ButtonBase)sender;
            if (!(button is CheckBox)) Apply(button, true, IsTextButton(button));
        }

        private static void OnButtonRelease(object sender, RoutedEventArgs e)
        {
            var button = (ButtonBase)sender;
            if (!(button is CheckBox)) Apply(button, false, IsTextButton(button));
        }

        private static void OnButtonClick(object sender, RoutedEventArgs e)
        {
            var button = (ButtonBase)sender;
            if (e.OriginalSource != button || button is CheckBox) return;
            Feedback feedback = GetFeedback(button, true, IsTextButton(button));
            if (feedback != null) feedback.QueuePulse();
        }

        internal static void Clear(Control element)
        {
            var feedback = (Feedback)element.GetValue(FeedbackProperty);
            if (feedback != null) feedback.Clear();
        }

        private static void OnMenuPress(object sender, MouseButtonEventArgs e)
        {
            var item = (MenuItem)sender;
            if (!item.IsHighlighted) return;
            ItemsControl host = ItemsControl.ItemsControlFromItemContainer(item);
            while (host is MenuItem) host = ItemsControl.ItemsControlFromItemContainer(host);
            var menu = host as ContextMenu;
            if (menu != null && menu.PlacementTarget != null && !MotionPreference.GetEnabled(menu.PlacementTarget)) return;
            Apply(item, true, false);
        }

        private static void OnMenuRelease(object sender, RoutedEventArgs e) { Apply((MenuItem)sender, false, false); }

        internal static void Apply(Control button, bool pressed, bool textButton)
        {
            Feedback feedback = GetFeedback(button, pressed, textButton);
            if (feedback != null) feedback.Animate(pressed);
        }

        private static Feedback GetFeedback(Control button, bool create, bool textButton)
        {
            var current = (Feedback)button.GetValue(FeedbackProperty);
            if (!button.IsLoaded || !button.IsVisible || !button.IsEnabled || !MotionPreference.GetEnabled(button))
            { if (current != null) current.Clear(); return null; }
            if (current == null && create)
            {
                current = new Feedback(button, textButton);
                button.SetValue(FeedbackProperty, current);
            }
            return current;
        }

        private sealed class Feedback
        {
            private readonly Control button;
            private readonly AdornerLayer layer;
            private readonly PressShade shade;
            private readonly UIElement surface;
            private readonly double rest, pressedOpacity;
            private int version;
            private bool pulsing;

            internal Feedback(Control button, bool textButton)
            {
                this.button = button;
                button.Unloaded += OnUnloaded;
                button.IsVisibleChanged += VisibilityChanged;
                layer = AdornerLayer.GetAdornerLayer(button);
                if (layer == null)
                {
                    // Popup templates can lack an adorner layer. A brief change
                    // in opacity is still visible without moving the glyphs.
                    surface = button;
                    rest = button.Opacity;
                    pressedOpacity = rest * .73;
                    return;
                }
                var foreground = button.TryFindResource("TextBrush") as SolidColorBrush;
                shade = new PressShade(button, foreground == null ? Colors.Black : foreground.Color, textButton)
                    { Opacity = 0, IsHitTestVisible = false };
                surface = shade;
                rest = 0;
                pressedOpacity = textButton ? .20 : .22;
                layer.Add(shade);
            }

            internal void Animate(bool pressed)
            {
                if (!pressed && pulsing) return;
                pulsing = false;
                TimeSpan duration = TimeSpan.FromMilliseconds(pressed ? 90 : 120);
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                Run(new DoubleAnimation(surface.Opacity, pressed ? pressedOpacity : rest, duration) { EasingFunction = ease }, !pressed);
            }

            internal void QueuePulse()
            {
                pulsing = true;
                int token = ++version;
                // The button action can change layout synchronously. Give even
                // a quick click a full pulse once control returns to rendering.
                button.Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(delegate
                {
                    if (token != version) return;
                    if (button.IsVisible && MotionPreference.GetEnabled(button)) Pulse();
                    else Clear();
                }));
            }

            private void Pulse()
            {
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                var animation = new DoubleAnimationUsingKeyFrames();
                animation.KeyFrames.Add(new LinearDoubleKeyFrame(surface.Opacity, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                animation.KeyFrames.Add(new EasingDoubleKeyFrame(pressedOpacity, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(48)), ease));
                animation.KeyFrames.Add(new LinearDoubleKeyFrame(pressedOpacity, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(74))));
                animation.KeyFrames.Add(new EasingDoubleKeyFrame(rest, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(165)), ease));
                Run(animation, true);
            }

            private void Run(DoubleAnimationBase animation, bool cleanup)
            {
                int token = ++version;
                if (cleanup) animation.Completed += delegate { if (token == version) Clear(); };
                surface.BeginAnimation(UIElement.OpacityProperty, animation);
            }

            internal void Clear()
            {
                ++version;
                button.Unloaded -= OnUnloaded;
                button.IsVisibleChanged -= VisibilityChanged;
                surface.BeginAnimation(UIElement.OpacityProperty, null);
                if (shade != null) layer.Remove(shade);
                button.ClearValue(FeedbackProperty);
            }

            private void OnUnloaded(object sender, RoutedEventArgs e) { Clear(); }
            private void VisibilityChanged(object sender, DependencyPropertyChangedEventArgs e) { if (!button.IsVisible) Clear(); }
        }

        private sealed class PressShade : Adorner
        {
            private readonly Brush brush;
            private readonly double inset;
            internal PressShade(Control control, Color color, bool textButton) : base(control)
            {
                var fill = new SolidColorBrush(color); fill.Freeze(); brush = fill;
                inset = textButton ? 1.6 : 0;
            }
            protected override void OnRender(DrawingContext drawing)
            {
                var bounds = new Rect(AdornedElement.RenderSize);
                if (bounds.Width <= 2 * inset || bounds.Height <= 2 * inset) return;
                bounds.Inflate(-inset, -inset);
                drawing.DrawRoundedRectangle(brush, null, bounds, 7, 7);
            }
        }
    }
}
