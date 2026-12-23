using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DesktopTodo
{
    // Shared DeskTodo / DeskShelf “通透云雾” material. Operates on wallpaper only.
    // Decode and blur on the wallpaper worker; the UI only samples frozen bitmaps.
    internal static class CloudGlassMaterial
    {
        static readonly Brush[] sheen = { MakeSheen(false), MakeSheen(true) };
        static readonly Brush[] rim = { MakeRim(false), MakeRim(true) };
        static readonly Brush[] veil = { MakeVeil(false), MakeVeil(true) };
        internal static double Blend(bool dark, double opacity)
        { return (dark ? .385 : .575) + (1 - Math.Max(.30, Math.Min(1, opacity))) * .20; }

        internal static Color SurfaceTint(Color swatch, bool custom, bool dark)
        {
            var origin = dark ? Color.FromRgb(17,34,50) : Color.FromRgb(243,250,255);
            const int r=130, g=175, b=212; // A “浅蓝” appearance is the reviewed reference.
            double strength = custom ? (dark ? .20 : .26) : (dark ? .20 : .30);
            return Color.FromRgb(Clamp(origin.R + strength * (swatch.R-r)),
                Clamp(origin.G + strength * (swatch.G-g)), Clamp(origin.B + strength * (swatch.B-b)));
        }

        internal static Brush Rim(bool dark) { return rim[dark ? 1 : 0]; }
        internal static void Finish(DrawingContext dc, Rect bounds, bool dark)
        {
            dc.DrawRectangle(sheen[dark ? 1 : 0], null, bounds);
            dc.DrawRectangle(veil[dark ? 1 : 0], null, bounds);
        }

        internal static void Blur(byte[] pixels, byte[] scratch, int width, int height, double sampling, double dpi,
            Action<byte[], byte[], int, int, int, bool> boxBlur)
        {
            int radius = Math.Max(1, (int)Math.Round(22 * dpi * sampling));
            for (int i=0; i<3; i++)
            {
                boxBlur(pixels,scratch,width,height,radius,true);
                boxBlur(scratch,pixels,width,height,radius,false);
            }
        }

        internal static BitmapSource Tone(byte[] blurred, bool dark, int width, int height)
        {
            var pixels = new byte[blurred.Length];
            for (int i=0; i<blurred.Length; i+=4)
            {
                double value = blurred[i]*.0722 + blurred[i+1]*.7152 + blurred[i+2]*.2126 + 3;
                double tone = dark ? Math.Min(176, value*.65+10) : Math.Max(92, value*.90+26);
                for (int k=i; k<i+3; k++) pixels[k] = Clamp(tone + .99*(blurred[k]+3-value));
                pixels[i+3] = 255;
            }
            var img = BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,pixels,width*4);
            img.Freeze(); return img;
        }

        static Color C(string s) { return (Color)ColorConverter.ConvertFromString(s); }
        static byte Clamp(double x) { return (byte)Math.Max(0, Math.Min(255, (int)Math.Round(x))); }

        static Brush MakeRim(bool dark)
        {
            var brush=new LinearGradientBrush { StartPoint=new Point(.12,0), EndPoint=new Point(.82,1) };
            var pp=new[] {0,.28,.7,1};
            var stops=dark ? new[] {"#A5E9F5FF","#4CB3D6FB","#309EB0C8","#54F4FAFF"} :
                new[] {"#EFFFFFFF","#9FFFFFFF","#41FFFFFF","#97FFFFFF"};
            for(int i=0;i<stops.Length;i++) brush.GradientStops.Add(new GradientStop(C(stops[i]),pp[i]));
            brush.Freeze(); return brush;
        }

        static Brush MakeSheen(bool dark)
        {
            var brush=new LinearGradientBrush(C(dark?"#0DD1E9FF":"#18FFFFFF"),C("#00FFFFFF"),58);
            brush.GradientStops.Add(new GradientStop(C("#00FFFFFF"),.42));
            brush.Freeze(); return brush;
        }

        static Brush MakeVeil(bool dark)
        {
            const int L=149;
            var noise = new byte[L*L*4];
            var random = new Random(3209);
            for(int j=0;j<noise.Length;j+=4)
            {
                double d=random.NextDouble()-random.NextDouble();
                noise[j]=noise[j+1]=noise[j+2]=(byte)(d>0?255:0);
                noise[j+3]=Clamp(Math.Abs(d)*(dark?3.0:2.5));
            }
            var img=BitmapSource.Create(L,L,96,96,PixelFormats.Bgra32,null,noise,L*4); img.Freeze();
            var brush=new ImageBrush(img){TileMode=TileMode.Tile, ViewportUnits=BrushMappingMode.Absolute,
                Viewport=new Rect(0,0,L,L),Stretch=Stretch.Fill};
            brush.Freeze(); return brush;
        }
    }
}
