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
        private static WallpaperTile[] cachedTiles;
        private static int revision, cacheRevision = -1;
        private readonly TodoWindow view;
        private readonly Border card;
        private HwndSource source;
        private Brush tint, composite;
        private WallpaperTile[] tiles;
        private int tilesRevision = -1;
        private Rect lastScreen;
        private int lastAmount;
        private bool queued, loading, detached, capturing;
        internal bool Active { get { return composite != null && card.Background == composite; } }
        internal Rect SampleBounds { get { return lastScreen; } }

        internal WallpaperBackdrop(TodoWindow view)
        {
            this.view = view;
            card = view.Control<Border>("Card");
            view.Window.SourceInitialized += SourceInitialized;
            view.Window.IsVisibleChanged += VisibilityChanged;
            view.Window.Closed += delegate { Close(); };
            card.SizeChanged += delegate { Request(); };
        }

        internal void SetMaterial()
        {
            tint = card.Background;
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
                cachedTiles = null; revision++;
                if (!detached) Request();
            }));
        }

        private void Load()
        {
            if (loading || detached) return;
            loading = true;
            int generation = revision;
            var worker = new Thread(delegate()
            {
                WallpaperTile[] images = WallpaperTiles.Load();
                if (view.Window.Dispatcher.HasShutdownStarted) return;
                view.Window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    loading = false;
                    if (detached) return;
                    if (generation != revision) { Request(); return; }
                    tiles = cachedTiles = images;
                    tilesRevision = cacheRevision = generation;
                    composite = null;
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
            bool enabled = view.Window.IsVisible && view.State.DesktopMode && view.Desktop.IsAttached &&
                ThemeAppearance.HasTranslucentCard(view.State.FrostedGlass);
            if (enabled && tilesRevision != revision)
            {
                tiles = cacheRevision == revision ? cachedTiles : null;
                tilesRevision = revision;
                composite = null;
            }
            if (enabled && tiles == null) Load();
            if (!enabled || tiles == null || tiles.Length == 0 || tint == null ||
                card.ActualWidth <= 0 || card.ActualHeight <= 0 || PresentationSource.FromVisual(card) == null)
            {
                RestoreTint();
                return false;
            }

            Point topLeft, bottomRight;
            try
            {
                topLeft = card.PointToScreen(new Point());
                bottomRight = card.PointToScreen(new Point(card.ActualWidth, card.ActualHeight));
            }
            catch (InvalidOperationException) { RestoreTint(); return false; }
            Rect screen = new Rect(topLeft, bottomRight);
            int amount = view.State.WindowOpacityPercent;
            if (composite == null || lastScreen != screen || lastAmount != amount)
            {
                double blend = (view.State.DarkMode ? .23 : .32) + (100 - amount) * .002;
                composite = Compose(tint, tiles, screen, blend);
                lastScreen = screen; lastAmount = amount;
            }
            if (composite == null) { RestoreTint(); return false; }
            if (card.Background != composite)
            {
                card.Background = composite;
                view.RefreshOpacityLabel();
            }
            card.Opacity = 1;
            return true;
        }

        private void RestoreTint()
        {
            if (tint != null && card.Background != tint) card.Background = tint;
            composite = null;
            card.Opacity = view.State.WindowOpacityPercent / 100.0;
            view.RefreshOpacityLabel();
        }

        internal IDisposable SolidDuringCapture()
        {
            if (!Active) return null;
            capturing = true;
            card.Background = tint;
            return new CaptureLease(this);
        }

        private sealed class CaptureLease : IDisposable
        {
            private readonly WallpaperBackdrop backdrop;
            internal CaptureLease(WallpaperBackdrop backdrop) { this.backdrop = backdrop; }
            public void Dispose() { backdrop.capturing = false; backdrop.Refresh(); }
        }

        internal static Brush Compose(Brush tint, WallpaperTile[] tiles, Rect screen, double blend)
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
                    drawing.DrawImage(tile.Image, plane);
                    drawing.Pop();
                    hasImage = true;
                }
                drawing.Pop();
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
