using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace DesktopTodo
{
    // A screen-aligned wallpaper sample painted as the card's background. The
    // card remains the only visible WPF surface and keeps its native drag proxy.
    internal sealed class WallpaperBackdrop
    {
        private static readonly WallpaperRefresh<WallpaperTile> Cache = new WallpaperRefresh<WallpaperTile>();
        private readonly TodoWindow view;
        private readonly Border card;
        private HwndSource source;
        private Brush tint, originalEdge, cloudTint, composite;
        private readonly FrameworkElement content;
        private bool? styledDark;
        private WallpaperTile[] sampledTiles;
        private Rect lastScreen;
        private int lastAmount;
        private bool queued, loading, detached, capturing;
        internal bool Active { get { return composite != null && card.Background == composite; } }
        internal bool UsingCloudSurface { get { return Active || (cloudTint != null && card.Background == cloudTint); } }
        internal Rect SampleBounds { get { return lastScreen; } }

        internal WallpaperBackdrop(TodoWindow view)
        {
            this.view = view;
            card = view.Control<Border>("Card");
            content = view.Control<FrameworkElement>("CardContent");
            view.Window.SourceInitialized += SourceInitialized;
            view.Window.IsVisibleChanged += VisibilityChanged;
            view.Window.Closed += delegate { Close(); };
            card.SizeChanged += delegate { Request(); };
        }

        internal void SetMaterial()
        {
            tint = card.Background;
            originalEdge = card.BorderBrush;
            var swatch = (Color)ColorConverter.ConvertFromString(ThemeCatalog.Get(view.State.ThemeId).Swatch);
            cloudTint = ThemeAppearance.HasTranslucentCard(view.State.FrostedGlass)
                ? MakeCloudTint(swatch, view.State.DarkMode) : null;
            styledDark = null;
            composite = null;
        }

        private void SourceInitialized(object sender, EventArgs args)
        {
            source = PresentationSource.FromVisual(view.Window) as HwndSource;
            if (source != null) source.AddHook(WindowMessage);
            SystemEvents.DisplaySettingsChanged += DesktopChanged;
            SystemEvents.UserPreferenceChanged += PreferenceChanged;
        }

        private IntPtr WindowMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == 0x0047 || message == 0x007D || message == 0x02E0) Request();
            return IntPtr.Zero;
        }

        private void VisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
        { if (view.Window.IsVisible) Request(); }

        private void PreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category == UserPreferenceCategory.Desktop || e.Category == UserPreferenceCategory.General)
                DesktopChanged(sender, e);
            else if (e.Category == UserPreferenceCategory.Accessibility && !view.Window.Dispatcher.HasShutdownStarted)
                view.Window.Dispatcher.BeginInvoke(new Action(delegate { if (!detached) view.ApplyTheme(); }));
        }

        private void DesktopChanged(object sender, EventArgs e)
        {
            if (view.Window.Dispatcher.HasShutdownStarted) return;
            view.Window.Dispatcher.BeginInvoke(new Action(delegate
            {
                if (detached) return;
                Cache.Invalidate();
                Request();
            }));
        }

        private void Load()
        {
            if (loading || detached) return;
            loading = true;
            int generation = Cache.Revision;
            var worker = new Thread(delegate()
            {
                WallpaperTile[] images;
                try { images = WallpaperTiles.Load(); }
                catch (Exception error) { System.Diagnostics.Trace.WriteLine("Wallpaper unavailable: " + error.Message); images = null; }
                if (view.Window.Dispatcher.HasShutdownStarted) return;
                view.Window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    loading = false;
                    if (detached) return;
                    Cache.Complete(generation, images);
                    Request();
                }));
            });
            worker.IsBackground = true;
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
        }

        internal void Request()
        {
            if (detached || queued || view.Window.Dispatcher.HasShutdownStarted) return;
            queued = true;
            view.Window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
            {
                queued = false;
                Refresh();
            }));
        }

        internal bool Refresh()
        {
            if (capturing || detached || view.MovePreviewActive) return false;
            bool enabled = cloudTint != null && view.Window.IsVisible && view.State.DesktopMode && view.Desktop.IsAttached &&
                ThemeAppearance.HasTranslucentCard(view.State.FrostedGlass);
            if (enabled && Cache.NeedsLoad) Load();
            var tiles = Cache.Tiles;
            if (!enabled) { RestoreTint(); return false; }
            if (tiles == null || tiles.Length == 0 || tint == null ||
                card.ActualWidth <= 0 || card.ActualHeight <= 0 || PresentationSource.FromVisual(card) == null)
            {
                UseCloudFallback();
                return true;
            }

            Point topLeft, bottomRight;
            try
            {
                using (new Native.PhysicalDpiScope())
                {
                    topLeft = card.PointToScreen(new Point());
                    bottomRight = card.PointToScreen(new Point(card.ActualWidth, card.ActualHeight));
                }
            }
            catch (InvalidOperationException) { UseCloudFallback(); return true; }
            Rect screen = new Rect(topLeft, bottomRight);
            int amount = view.State.WindowOpacityPercent;
            if (composite == null || sampledTiles != tiles || lastScreen != screen || lastAmount != amount)
            {
                composite = ComposeCloudPaint(cloudTint, tiles, screen, view.State.DarkMode, amount / 100.0);
                sampledTiles = tiles; lastScreen = screen; lastAmount = amount;
            }
            if (composite == null) { UseCloudFallback(); return true; }
            if (card.Background != composite)
            {
                card.Background = composite;
                view.RefreshOpacityLabel();
            }
            StyleCloudGlass(view.State.DarkMode);
            card.Opacity = 1;
            return true;
        }

        private void UseCloudFallback()
        {
            // Never let desktop details show through while the first wallpaper is loading or unavailable.
            // The wallpaper cache continues to reuse the last valid frame on refresh failures.
            card.Background = cloudTint;
            StyleCloudGlass(view.State.DarkMode);
            card.Opacity = 1;
            composite = null;
            sampledTiles = null;
            view.RefreshOpacityLabel();
        }

        private void RestoreTint()
        {
            if (tint != null && card.Background != tint) card.Background = tint;
            if (originalEdge != null && card.BorderBrush != originalEdge) card.BorderBrush = originalEdge;
            ClearCloudInks();
            composite = null;
            sampledTiles = null;
            card.Opacity = view.State.WindowOpacityPercent / 100.0;
            view.RefreshOpacityLabel();
        }

        // Apply A's ink weights only while an opaque cloud surface is actually painted.
        private void StyleCloudGlass(bool dark)
        {
            if (styledDark == dark) return;
            card.BorderBrush = CloudGlassMaterial.Rim(dark);
            content.Resources["TextBrush"] = Ink(dark ? "#F4F9FF" : "#20374B");
            content.Resources["MutedBrush"] = Ink(dark ? "#D3E2EF" : "#314961");
            styledDark = dark;
        }

        private void ClearCloudInks()
        {
            // CardContent has no declared local theme ink keys; removing these exposes the Window keys.
            if (content.Resources.Contains("TextBrush")) content.Resources.Remove("TextBrush");
            if (content.Resources.Contains("MutedBrush")) content.Resources.Remove("MutedBrush");
            styledDark = null;
        }

        private static SolidColorBrush Ink(string color)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            brush.Freeze();
            return brush;
        }

        internal IDisposable SolidDuringCapture()
        {
            if (!Active) return null;
            capturing = true;
            card.Background = cloudTint ?? tint;
            return new CaptureLease(this);
        }

        private sealed class CaptureLease : IDisposable
        {
            private readonly WallpaperBackdrop backdrop;
            internal CaptureLease(WallpaperBackdrop backdrop) { this.backdrop = backdrop; }
            public void Dispose() { backdrop.capturing = false; backdrop.Refresh(); }
        }

        private static Brush MakeCloudTint(Color swatch, bool dark)
        {
            var fill = new SolidColorBrush(CloudGlassMaterial.SurfaceTint(swatch, false, dark));
            fill.Freeze();
            return fill;
        }

        internal static Brush ComposeCloudGlass(Color swatch, WallpaperTile[] tiles, Rect screen, bool dark, double opacity)
        { return ComposeCloudPaint(MakeCloudTint(swatch, dark), tiles, screen, dark, opacity); }

        private static Brush ComposeCloudPaint(Brush fill, WallpaperTile[] tiles, Rect screen, bool dark, double opacity)
        {
            return ComposeSample(fill, tiles, screen, CloudGlassMaterial.Blend(dark, opacity), dark);
        }

        internal static Brush Compose(Brush tint, WallpaperTile[] tiles, Rect screen, double blend)
        { return ComposeSample(tint, tiles, screen, blend, null); }

        private static Brush ComposeSample(Brush tint, WallpaperTile[] tiles, Rect screen, double blend, bool? dark)
        {
            if (screen.Width <= 0 || screen.Height <= 0) return null;
            var group = new DrawingGroup();
            bool hasImage = false;
            using (DrawingContext drawing = group.Open())
            {
                var extent = new Rect(0, 0, screen.Width, screen.Height);
                drawing.DrawRectangle(tint, null, extent);
                drawing.PushOpacity(blend);
                foreach (WallpaperTile tile in tiles)
                {
                    var plane = new Rect(tile.Bounds.X, tile.Bounds.Y, tile.Bounds.Width, tile.Bounds.Height);
                    Rect visible = Rect.Intersect(plane, screen);
                    if (visible.IsEmpty || visible.Width <= 0 || visible.Height <= 0) continue;
                    visible.Offset(-screen.X, -screen.Y);
                    plane.Offset(-screen.X, -screen.Y);
                    drawing.PushClip(new RectangleGeometry(visible));
                    drawing.DrawImage(dark.HasValue ? tile.CloudImage(dark.Value) : tile.Image, plane);
                    drawing.Pop();
                    hasImage = true;
                }
                drawing.Pop();
                if (dark.HasValue) CloudGlassMaterial.Finish(drawing, extent, dark.Value);
            }
            if (!hasImage) return null;
            var brush = new DrawingBrush(group) { Stretch = Stretch.Fill };
            brush.Freeze();
            return brush;
        }

        private void Close()
        {
            detached = true;
            if (source != null && !source.IsDisposed) source.RemoveHook(WindowMessage);
            SystemEvents.DisplaySettingsChanged -= DesktopChanged;
            SystemEvents.UserPreferenceChanged -= PreferenceChanged;
        }
    }
}
