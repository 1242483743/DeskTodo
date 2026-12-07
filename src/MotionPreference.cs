using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DesktopTodo
{
    // Window-scoped preference: never changes Windows animation settings or other apps.
    public static class MotionPreference
    {
        public static readonly DependencyProperty EnabledProperty = DependencyProperty.RegisterAttached("Enabled", typeof(bool),
            typeof(MotionPreference), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.Inherits, EnabledChanged));
        public static readonly DependencyProperty AnimateSwitchProperty = DependencyProperty.RegisterAttached("AnimateSwitch", typeof(bool),
            typeof(MotionPreference), new PropertyMetadata(false, SwitchAttached));
        public static bool GetEnabled(DependencyObject element)
        { return (bool)element.GetValue(EnabledProperty) && SystemParameters.ClientAreaAnimation; }
        public static void SetEnabled(DependencyObject element, bool value) { element.SetValue(EnabledProperty, value); }
        public static bool GetAnimateSwitch(DependencyObject element) { return (bool)element.GetValue(AnimateSwitchProperty); }
        public static void SetAnimateSwitch(DependencyObject element, bool value) { element.SetValue(AnimateSwitchProperty, value); }
        private static void SwitchAttached(DependencyObject sender, DependencyPropertyChangedEventArgs args)
        {
            CheckBox toggle = sender as CheckBox;
            if (toggle == null) return;
            if ((bool)args.NewValue)
            {
                toggle.Checked += SwitchChanged; toggle.Unchecked += SwitchChanged;
                toggle.Loaded += SwitchLoaded; toggle.IsVisibleChanged += SwitchVisibilityChanged;
                SyncVisibleSwitch(toggle);
            }
            else
            {
                toggle.Checked -= SwitchChanged; toggle.Unchecked -= SwitchChanged;
                toggle.Loaded -= SwitchLoaded; toggle.IsVisibleChanged -= SwitchVisibilityChanged;
            }
        }
        private static void SwitchChanged(object sender, RoutedEventArgs args) { UpdateSwitch((CheckBox)sender, true); }
        private static void SwitchLoaded(object sender, RoutedEventArgs args) { SyncVisibleSwitch((CheckBox)sender); }
        private static void SwitchVisibilityChanged(object sender, DependencyPropertyChangedEventArgs args)
        { if ((bool)args.NewValue) SyncVisibleSwitch((CheckBox)sender); }
        private static void SyncVisibleSwitch(CheckBox toggle)
        {
            if (!toggle.IsLoaded || !toggle.IsVisible) return;
            // A collapsed settings section can be checked before its template
            // parts exist. Paint the saved value as soon as it becomes visible.
            toggle.ApplyTemplate();
            UpdateSwitch(toggle, false);
        }
        private static void EnabledChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
        {
            CheckBox toggle = sender as CheckBox;
            if (toggle != null && GetAnimateSwitch(toggle)) UpdateSwitch(toggle, false);
            MarqueeLabel marquee = sender as MarqueeLabel;
            if (marquee != null) marquee.RefreshMotion();
        }
        private static void UpdateSwitch(CheckBox toggle, bool animate)
        {
            if (toggle.Template == null) return;
            FrameworkElement knob = toggle.Template.FindName("Knob", toggle) as FrameworkElement;
            UIElement track = toggle.Template.FindName("ActiveTrack", toggle) as UIElement;
            if (knob == null || track == null) return;
            TranslateTransform translate = knob.RenderTransform as TranslateTransform;
            double fromX = translate == null ? 0 : translate.X, fromOpacity = track.Opacity;
            double targetX = toggle.IsChecked == true ? 14 : 0, targetOpacity = toggle.IsChecked == true ? 1 : 0;
            if (fromX == targetX && fromOpacity == targetOpacity && !track.HasAnimatedProperties &&
                (translate == null || !translate.HasAnimatedProperties)) return;
            if (translate == null || translate.IsFrozen) { translate = translate == null ? new TranslateTransform() : translate.Clone(); knob.RenderTransform = translate; }
            translate.BeginAnimation(TranslateTransform.XProperty, null); track.BeginAnimation(UIElement.OpacityProperty, null);
            translate.X = targetX; track.Opacity = targetOpacity;
            if (animate && toggle.IsLoaded && GetEnabled(toggle))
            {
                translate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(fromX, targetX, TimeSpan.FromMilliseconds(110)) { FillBehavior = FillBehavior.Stop });
                track.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(fromOpacity, targetOpacity, TimeSpan.FromMilliseconds(110)) { FillBehavior = FillBehavior.Stop });
            }
        }
    }
}
