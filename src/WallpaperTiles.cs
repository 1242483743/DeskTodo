using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;

namespace DesktopTodo
{
    // The inputs are Windows' wallpaper files, placement
    // and physical monitor rectangles. Each decoded tile is blurred once.
    internal sealed class WallpaperTile
    {
        internal readonly Rectangle Bounds;
        internal readonly BitmapSource Image;
        private readonly BitmapSource cloudLight, cloudDark;
        internal WallpaperTile(Rectangle bounds, BitmapSource image, BitmapSource light = null, BitmapSource dark = null)
        { Bounds = bounds; Image = image; cloudLight = light; cloudDark = dark; }
        internal BitmapSource CloudImage(bool dark) { return (dark ? cloudDark : cloudLight) ?? Image; }
    }

    internal static class WallpaperTiles
    {
        internal enum Placement { Center, Tile, Stretch, Fit, Fill, Span }
        private static readonly Guid ClassId = new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD");

        internal static WallpaperTile[] Load()
        {
            IDesktopWallpaper desktop = null;
            try
            {
                desktop = (IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(ClassId));
                uint count, rgb;
                Placement placement;
                if (desktop.GetMonitorDevicePathCount(out count) != 0 ||
                    desktop.GetPosition(out placement) != 0 || desktop.GetBackgroundColor(out rgb) != 0)
                    return new WallpaperTile[0];
                var bounds = new List<Rectangle>();
                var paths = new List<string>();
                var scales = new List<double>();
                for (uint i = 0; i < count; i++)
                {
                    string id, path;
                    Native.Rect rect;
                    if (desktop.GetMonitorDevicePathAt(i, out id) != 0 || desktop.GetMonitorRect(id, out rect) != 0 ||
                        rect.Right <= rect.Left || rect.Bottom <= rect.Top) continue;
                    desktop.GetWallpaper(id, out path);
                    bounds.Add(Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom));
                    paths.Add(path);
                    scales.Add(MonitorDpi(rect));
                }
                if (bounds.Count == 0) return new WallpaperTile[0];
                Rectangle span = bounds.Aggregate(Rectangle.Union);
                Color background = Color.FromArgb((int)(rgb & 255), (int)((rgb >> 8) & 255), (int)((rgb >> 16) & 255));
                var tiles = new List<WallpaperTile>(bounds.Count);
                for (int i = 0; i < bounds.Count; i++)
                {
                    if (String.IsNullOrEmpty(paths[i]) || !File.Exists(paths[i])) continue;
                    try
                    {
                        using (Image image = Image.FromFile(paths[i]))
                            tiles.Add(CreateTile(image, bounds[i], span, placement, background, scales[i]));
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    catch (ArgumentException) { }
                    catch (ExternalException) { }
                    catch (OutOfMemoryException) { } // GDI+ uses this for invalid or unsupported images.
                }
                return tiles.ToArray();
            }
            catch (COMException) { return new WallpaperTile[0]; }
            catch (InvalidCastException) { return new WallpaperTile[0]; }
            finally { if (desktop != null) Marshal.ReleaseComObject(desktop); }
        }

        private static double MonitorDpi(Native.Rect monitor)
        {
            try { return Native.MonitorScale(Native.MonitorFor(monitor).Handle); }
            catch (System.ComponentModel.Win32Exception) { return 1; }
        }

        internal static WallpaperTile CreateTile(Image image, Rectangle monitor, Rectangle span, Placement placement, Color background)
        { return CreateTile(image, monitor, span, placement, background, 1); }

        internal static WallpaperTile CreateTile(Image image, Rectangle monitor, Rectangle span, Placement placement, Color background, double dpi)
        {
            double sampling = Math.Min(.25, 800.0 / Math.Max(monitor.Width, monitor.Height));
            int width = Math.Max(1, (int)Math.Round(monitor.Width * sampling));
            int height = Math.Max(1, (int)Math.Round(monitor.Height * sampling));
            using (var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            {
                using (Graphics graphics = Graphics.FromImage(bitmap))
                {
                    graphics.Clear(background);
                    graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    double sx = (double)width / monitor.Width, sy = (double)height / monitor.Height;
                    if (placement == Placement.Tile)
                    {
                        using (var texture = new TextureBrush(image, WrapMode.Tile))
                        {
                            texture.ScaleTransform((float)sx, (float)sy);
                            graphics.FillRectangle(texture, 0, 0, width, height);
                        }
                    }
                    else
                    {
                        RectangleF destination = Destination(image.Size, placement == Placement.Span ? span : monitor, placement);
                        graphics.DrawImage(image, new RectangleF((float)((destination.X - monitor.Left) * sx),
                            (float)((destination.Y - monitor.Top) * sy), (float)(destination.Width * sx), (float)(destination.Height * sy)));
                    }
                }
                var raster = new byte[width * height * 4];
                BitmapData data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    for (int y = 0; y < height; y++)
                        Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), raster, y * width * 4, width * 4);
                }
                finally { bitmap.UnlockBits(data); }

                var scratch = new byte[raster.Length];
                int radius = Math.Max(2, (int)Math.Round(24 * sampling));
                for (int i = 0; i < 2; i++)
                {
                    BoxBlur(raster, scratch, width, height, radius, true);
                    BoxBlur(scratch, raster, width, height, radius, false);
                }
                BitmapSource blurred = BitmapSource.Create(width, height, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, raster, width * 4);
                blurred.Freeze();
                CloudGlassMaterial.Blur(raster, scratch, width, height, (double)width / monitor.Width, dpi, BoxBlur);
                return new WallpaperTile(monitor, blurred, CloudGlassMaterial.Tone(raster, false, width, height),
                    CloudGlassMaterial.Tone(raster, true, width, height));
            }
        }

        private static RectangleF Destination(Size image, Rectangle area, Placement placement)
        {
            if (placement == Placement.Stretch) return area;
            double sx = (double)area.Width / image.Width, sy = (double)area.Height / image.Height;
            double factor = placement == Placement.Center ? 1 : placement == Placement.Fit ? Math.Min(sx, sy) : Math.Max(sx, sy);
            float width = (float)(image.Width * factor), height = (float)(image.Height * factor);
            return new RectangleF(area.Left + (area.Width - width) / 2, area.Top + (area.Height - height) / 2, width, height);
        }

        private static void BoxBlur(byte[] input, byte[] output, int width, int height, int radius, bool horizontal)
        {
            int length = horizontal ? width : height, lines = horizontal ? height : width;
            int step = horizontal ? 4 : width * 4, stride = horizontal ? width * 4 : 4;
            int window = 2 * radius + 1;
            for (int line = 0; line < lines; line++)
            {
                int origin = line * stride;
                for (int channel = 0; channel < 3; channel++)
                {
                    int offset = origin + channel;
                    int total = 0;
                    for (int delta = -radius; delta <= radius; delta++)
                        total += input[offset + Limit(delta, length) * step];
                    for (int pixel = 0; pixel < length; pixel++)
                    {
                        output[offset + pixel * step] = (byte)(total / window);
                        total -= input[offset + Limit(pixel - radius, length) * step];
                        total += input[offset + Limit(pixel + radius + 1, length) * step];
                    }
                }
                for (int pixel = 0; pixel < length; pixel++) output[origin + pixel * step + 3] = 255;
            }
        }

        private static int Limit(int value, int length)
        { return Math.Max(0, Math.Min(length - 1, value)); }

        [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDesktopWallpaper
        {
            [PreserveSig] int SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] string path);
            [PreserveSig] int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] out string path);
            [PreserveSig] int GetMonitorDevicePathAt(uint index, [MarshalAs(UnmanagedType.LPWStr)] out string monitor);
            [PreserveSig] int GetMonitorDevicePathCount(out uint count);
            [PreserveSig] int GetMonitorRect([MarshalAs(UnmanagedType.LPWStr)] string monitor, out Native.Rect rect);
            [PreserveSig] int SetBackgroundColor(uint color);
            [PreserveSig] int GetBackgroundColor(out uint color);
            [PreserveSig] int SetPosition(Placement position);
            [PreserveSig] int GetPosition(out Placement position);
        }
    }
}
