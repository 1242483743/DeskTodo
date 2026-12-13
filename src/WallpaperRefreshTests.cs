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
        }
        static BitmapSource MakeImage(byte pixel)
        {
            var b = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new[] { pixel, pixel, pixel, (byte)255 }, 4);
            b.Freeze(); return b;
        }
    }
}
