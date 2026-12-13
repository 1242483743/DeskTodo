using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Globalization;
using System.ComponentModel;

namespace DesktopTodo
{
    // Centre scalar button captions by painted ink, not the font's line box.
    // Explicit panel content keeps its own typography and layout.
    public sealed class InkContentPresenter : ContentPresenter
    {
        protected override void OnVisualChildrenChanged(DependencyObject visualAdded, DependencyObject visualRemoved)
        {
            base.OnVisualChildrenChanged(visualAdded, visualRemoved);
            TextBlock label = visualAdded as TextBlock;
            if (label != null) UiGlyphs.CenterLabelInk(label);
        }
    }
    internal static class UiGlyphs
    {
        internal static int TextInkMeasurements;
        private static readonly DependencyProperty InkAlignedProperty = DependencyProperty.RegisterAttached(
            "InkAligned", typeof(bool), typeof(UiGlyphs), new PropertyMetadata(false));
        private static readonly DependencyPropertyDescriptor TextDescriptor = DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock));
        internal const double Stroke = 1.3;
        internal const string OpenShackle = "M 5,7 L 5,4.5 C 5,0.5 11,0.5 11,4.5";
        internal const string ClosedShackle = "M 5,7 L 5,4.5 C 5,0.5 11,0.5 11,4.5 L 11,7";
        internal static readonly Geometry OpenShackleGeometry = FrozenGeometry(OpenShackle);
        internal static readonly Geometry ClosedShackleGeometry = FrozenGeometry(ClosedShackle);
        private static Geometry FrozenGeometry(string data)
        { Geometry geometry = Geometry.Parse(data); geometry.Freeze(); return geometry; }
        internal static FrameworkElement MenuIcon(string data)
        {
            Grid icon = (Grid)Icon(data, 1.2);
            ((Path)icon.Children[0]).SetResourceReference(Path.StrokeProperty, "MutedBrush");
            return icon;
        }

        internal static FrameworkElement Plus()
        { return Icon("M 8,2 L 8,14 M 2,8 L 14,8"); }
        internal const string TrashData = "M 4,5.25 L 12,5.25 M 6.25,3.5 L 9.75,3.5 M 5.15,6.75 L 5.55,12.2 Q 5.6,12.8 6.25,12.8 L 9.75,12.8 Q 10.4,12.8 10.45,12.2 L 10.85,6.75";
        internal static FrameworkElement Trash()
        { return Icon(TrashData); }
        internal static FrameworkElement Close()
        { return Icon("M 3,3 L 13,13 M 13,3 L 3,13"); }
        internal static FrameworkElement Minimize()
        { return Icon("M 3.5,8 H 12.5"); }
        internal static FrameworkElement Maximize(bool maximized)
        { return Icon(maximized ? "M 5.5,5.5 H 12.5 V 12.5 H 5.5 Z M 3.5,10.5 V 3.5 H 10.5" : "M 3.5,3.5 H 12.5 V 12.5 H 3.5 Z"); }
        internal static FrameworkElement VerticalDots()
        { return Icon("M 8,4 v .1 M 8,8 v .1 M 8,12 v .1", 1.7); }
        // The stroke bounds, not the font's line box, are centred at (8, 8).
        internal static FrameworkElement SettingsIcon(string section)
        {
            switch (section)
            {
                case "BasicSectionLabel": return Icon("M 2,3 H 14 V 11 H 2 Z M 6,14 H 10 M 8,11 V 14");
                case "CustomSectionLabel": return Icon("M 2,4 H 14 M 2,8 H 14 M 2,12 H 14 M 6,2 V 6 M 10,6 V 10 M 5,10 V 14");
                case "ThemeLabel": return Icon("M 8,2 A 6,6 0 1 0 8,14 Z M 8,2 A 6,6 0 0 1 8,14");
                case "LanSectionLabel": return Icon("M 6,2.5 H 10 V 6 H 6 Z M 8,6 V 9 M 4,11 V 9 H 12 V 11 M 2.5,11 H 5.5 V 14 H 2.5 Z M 10.5,11 H 13.5 V 14 H 10.5 Z");
                default: return Icon("M 2.5,3 H 13.5 V 6 H 2.5 Z M 3.5,6 V 13 H 12.5 V 6 M 6.5,9 H 9.5");
            }
        }
        internal const string ChevronRight = "M 6.25,4.5 L 9.75,8 L 6.25,11.5";
        internal const string ChevronDown = "M 4.5,6.25 L 8,9.75 L 11.5,6.25";
        internal static FrameworkElement Chevron(bool collapsed)
        { return Icon(collapsed ? ChevronRight : ChevronDown, 1.15); }
        internal static Rect TextInk(TextBlock label)
        {
            TextInkMeasurements++;
            FormattedText formatted = new FormattedText(label.Text ?? "", CultureInfo.CurrentUICulture, label.FlowDirection,
                new Typeface(label.FontFamily, label.FontStyle, label.FontWeight, label.FontStretch), label.FontSize,
                label.Foreground, VisualTreeHelper.GetDpi(label).PixelsPerDip);
            formatted.MaxTextWidth = System.Math.Max(1, label.ActualWidth);
            formatted.MaxLineCount = 1;
            formatted.Trimming = label.TextTrimming;
            return formatted.BuildGeometry(new Point()).Bounds;
        }
        internal static void CenterLabelInk(TextBlock label)
        {
            if ((bool)label.GetValue(InkAlignedProperty)) return;
            label.SetValue(InkAlignedProperty, true);
            string lastSignature = null;
            // CJK fonts have asymmetric ascent/descent space. Align the actual
            // painted letters with the geometry icons, not the font line box.
            System.Action update = delegate
            {
                if (label.ActualHeight <= 0 || label.ActualWidth <= 0 || label.Text.Length == 0) return;
                string signature = label.Text + ":" + label.ActualWidth + ":" + label.ActualHeight + ":" + label.FontFamily + ":" + label.FontSize + ":" + label.FontStyle + ":" + label.FontWeight + ":" + label.FontStretch + ":" + label.TextTrimming + ":" + label.FlowDirection + ":" + VisualTreeHelper.GetDpi(label).PixelsPerDip;
                if (signature == lastSignature) return;
                Rect ink = TextInk(label); if (ink.IsEmpty) return;
                double delta = label.ActualHeight / 2 - (ink.Top + ink.Height / 2);
                TranslateTransform offset = label.RenderTransform as TranslateTransform;
                if (offset == null || System.Math.Abs(offset.Y - delta) > .01) label.RenderTransform = new TranslateTransform(0, delta);
                lastSignature = signature;
            };
            bool observing = false;
            System.EventHandler changed = delegate { update(); };
            label.Loaded += delegate {
                if (!observing) { TextDescriptor.AddValueChanged(label, changed); observing = true; }
                update();
            };
            label.Unloaded += delegate {
                if (observing) { TextDescriptor.RemoveValueChanged(label, changed); observing = false; }
            };
            label.SizeChanged += delegate { update(); };
            if (label.IsLoaded) { TextDescriptor.AddValueChanged(label, changed); observing = true; update(); }
        }
        private static FrameworkElement Icon(string data, double stroke = Stroke)
        {
            Grid glyph = new Grid { Width = 16, Height = 16, IsHitTestVisible = false, UseLayoutRounding = false, SnapsToDevicePixels = false };
            Path path = new Path { Data = Geometry.Parse(data), Width = 16, Height = 16, Stretch = Stretch.None,
                StrokeThickness = stroke, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };
            path.SetBinding(Path.StrokeProperty, new Binding("Foreground") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Control), 1) });
            glyph.Children.Add(path); return glyph;
        }
    }
}
