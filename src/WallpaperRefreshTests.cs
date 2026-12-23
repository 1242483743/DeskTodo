using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Drawing;

namespace DesktopTodo
{
    internal static class WallpaperRefreshTests
    {
        internal static void Run(Action<bool, string> verify)
        {
            var cache = new WallpaperRefresh<WallpaperTile>();
            var bounds = new Rectangle(0, 0, 64, 64);
            var sample = new Rect(0, 0, 32, 32);
            var oldImage = new[] { new WallpaperTile(bounds, MakeImage(100)) };
            var newImage = new[] { new WallpaperTile(bounds, MakeImage(220)) };
            int first = cache.Revision;
            verify(cache.NeedsLoad && cache.Tiles == null, "wallpaper first load starts without a cached image");
            verify(cache.Complete(first, oldImage) && !cache.NeedsLoad, "first valid wallpaper is available");
            cache.Invalidate();
            int stale = cache.Revision;
            verify(cache.NeedsLoad && Object.ReferenceEquals(cache.Tiles, oldImage) &&
                WallpaperBackdrop.Compose(System.Windows.Media.Brushes.White, cache.Tiles, sample, .32) != null,
                "wallpaper refresh preserves a composable old frame, not the white tint");
            cache.Invalidate();
            verify(!cache.Complete(stale, newImage) && Object.ReferenceEquals(cache.Tiles, oldImage), "out-of-order wallpaper does not overwrite the visible frame");
            verify(cache.Complete(cache.Revision, new WallpaperTile[0]) && Object.ReferenceEquals(cache.Tiles, oldImage) && !cache.NeedsLoad,
                "failed wallpaper read preserves the previous frame without spinning");
            cache.Invalidate();
            verify(cache.Complete(cache.Revision, newImage) && Object.ReferenceEquals(cache.Tiles, newImage), "successful refresh swaps to the new wallpaper");

            // Known worst cases: a bright/dark split, negative desktop coordinates, and each supported opacity end.
            var cloudBounds = new Rectangle(-80, 0, 80, 80);
            var cloudSample = new Rect(-72, 8, 64, 64);
            WallpaperTile cloud;
            using (var artwork = new Bitmap(80, 80))
            {
                using (var g = Graphics.FromImage(artwork))
                {
                    g.Clear(System.Drawing.Color.White);
                    g.FillRectangle(System.Drawing.Brushes.DarkBlue, 0, 0, 40, 80);
                }
                cloud = WallpaperTiles.CreateTile(artwork, cloudBounds, cloudBounds, WallpaperTiles.Placement.Stretch, System.Drawing.Color.Black, 1.75);
            }
            var swatch = System.Windows.Media.Color.FromRgb(130, 175, 212);
            verify(cloud.CloudImage(false).IsFrozen && cloud.CloudImage(true).IsFrozen &&
                cloud.CloudImage(false) != cloud.CloudImage(true),
                "cloud glass keeps separate immutable light and dark wallpaper tiles");
            foreach (bool dark in new[] { false, true })
            {
                var image = new[] { cloud };
                foreach (double opacity in new[] { 0.30, 1.0 })
                {
                    var paint = WallpaperBackdrop.ComposeCloudGlass(swatch, image, cloudSample, dark, opacity);
                    var visual = new DrawingVisual();
                    using (var dc = visual.RenderOpen()) dc.DrawRectangle(paint, null, new Rect(0, 0, 64, 64));
                    var rendered = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32);
                    rendered.Render(visual);
                    var pixels = new byte[64 * 64 * 4];
                    rendered.CopyPixels(pixels, 64 * 4, 0);
                    bool sealedBackground = true;
                    for (int i = 3; i < pixels.Length; i += 4) sealedBackground &= pixels[i] == 255;
                    verify(paint.IsFrozen && sealedBackground && pixels[16 * 64 * 4 + 16 * 4 + 2] != pixels[16 * 64 * 4 + 48 * 4 + 2],
                        "cloud glass shows blurred wallpaper but no desktop detail at " + opacity + " opacity, dark=" + dark);
                }
            }
            verify(WallpaperBackdrop.ComposeCloudGlass(swatch, new[] {cloud}, new Rect(90, 90, 40, 40), false, 1) == null,
                "cloud glass can fall back when its physical region has no intersecting wallpaper");
        }
        static BitmapSource MakeImage(byte pixel)
        {
            var b = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new[] { pixel, pixel, pixel, (byte)255 }, 4);
            b.Freeze(); return b;
        }
    }
}
