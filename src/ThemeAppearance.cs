using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DesktopTodo
{
    internal static class ThemeAppearance
    {
        private static readonly Geometry HeaderLines = Frozen(
            Geometry.Parse("M 8,10 L 10.2,12.2 L 13.5,8.5 M 16,10.5 H 23.5 M 16,16.3 H 22.6 M 16,22.1 H 20.5"));

        internal static DrawingImage HeaderIcon(ThemePalette palette, bool dark)
        {
            string[] colors = dark ? palette.Dark : palette.Light;
            Color tile = dark ? Mix(Read(colors[0]), Read(colors[6]), .75) : Mix(Read(colors[6]), Read(colors[3]), .42);
            Color ink = Read(colors[5]);
            var mark = new DrawingGroup();
            using (DrawingContext drawing = mark.Open())
            {
                drawing.DrawRoundedRectangle(new SolidColorBrush(tile), null, new Rect(0, 0, 32, 32), 9, 9);
                var pen = new Pen(new SolidColorBrush(ink), 1.8) {
                    StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
                };
                drawing.DrawGeometry(null, pen, HeaderLines);
                var waiting = new SolidColorBrush(Mix(ink, tile, .53));
                drawing.DrawEllipse(waiting, null, new Point(10.6, 16.3), 1.5, 1.5);
                drawing.DrawEllipse(waiting, null, new Point(10.6, 22.1), 1.5, 1.5);
            }
            return Frozen(new DrawingImage(mark));
        }

        internal static void ApplyCard(Border card, ThemePalette palette, bool dark, bool frostedGlass, bool opaque = false)
        {
            if (!HasTranslucentCard(frostedGlass))
            {
                card.SetResourceReference(Border.BackgroundProperty, "CardBrush");
                card.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
                return;
            }

            string[] colors = dark ? palette.Dark : palette.Light;
            Color basis = Read(colors[0]);
            Color tint = Read(palette.Swatch);
            Color mist = dark ? Mix(Read("#26272A"), tint, .07) : Mix(Colors.White, tint, .20);
            Color highlight = dark ? Mix(basis, mist, .62) : Mix(Colors.White, mist, .23);
            Color depth = Mix(basis, mist, .72);
            var haze = new RadialGradientBrush {
                Center = new Point(.1, .06), GradientOrigin = new Point(.1, .06),
                RadiusX = 1.05, RadiusY = 1.15
            };
            haze.GradientStops.Add(new GradientStop(Alpha(highlight, opaque ? (byte)255 : (byte)245), 0));
            haze.GradientStops.Add(new GradientStop(Alpha(depth, opaque ? (byte)255 : (byte)238), 1));
            card.Background = Frozen(haze);

            var edge = new LinearGradientBrush { StartPoint = new Point(.1, 0), EndPoint = new Point(.9, 1) };
            edge.GradientStops.Add(new GradientStop(Mix(dark ? Read("#65656B") : Colors.White, tint, .22), 0));
            edge.GradientStops.Add(new GradientStop(Mix(Read(colors[3]), tint, .31), 1));
            card.BorderBrush = Frozen(edge);
        }

        internal static bool HasTranslucentCard(bool frostedGlass)
        { return frostedGlass && !SystemParameters.HighContrast; }

        private static Color Alpha(Color color, byte alpha) { return Color.FromArgb(alpha, color.R, color.G, color.B); }
        private static Color Read(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
        private static Color Mix(Color first, Color second, double weight)
        {
            return Color.FromRgb(
                (byte)Math.Round(first.R + (second.R - first.R) * weight),
                (byte)Math.Round(first.G + (second.G - first.G) * weight),
                (byte)Math.Round(first.B + (second.B - first.B) * weight));
        }
        private static T Frozen<T>(T resource) where T : Freezable { resource.Freeze(); return resource; }
    }
}
