using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace DesktopTodo
{
    // Keep a light, accurately measured slot for offscreen tasks. Only rows near
    // the viewport own checkboxes, text controls, menus and their handlers. Slots
    // remain in the original StackPanel so group boundaries and drag insertion
    // indices/targets retain exactly the existing interaction model.
    internal sealed class ViewportTaskRow : Grid
    {
        private readonly Func<Grid> build;
        private readonly Func<double, double> estimate;
        private double measuredWidth = -1, estimatedHeight = 40;
        internal Grid Body { get { return Children.OfType<Grid>().FirstOrDefault(); } }
        internal ViewportTaskRow(object item, Func<Grid> build, Func<double, double> estimate)
        { Tag = item; Background = Brushes.Transparent; this.build = build; this.estimate = estimate; }
        internal void RefreshEstimate() { measuredWidth = -1; InvalidateMeasure(); }
        protected override Size MeasureOverride(Size available)
        {
            if (Body != null) return base.MeasureOverride(available);
            double width = Double.IsInfinity(available.Width) ? 300 : Math.Max(1, available.Width);
            if (Math.Abs(width - measuredWidth) > .1)
            { measuredWidth = width; estimatedHeight = Math.Max(38, estimate(width)); }
            return new Size(width, estimatedHeight);
        }
        internal void Realize()
        { if (Body == null) { Children.Add(build()); InvalidateMeasure(); } }
        internal void Recycle()
        {
            Grid body = Body;
            if (body == null || IsKeyboardFocusWithin || IsMouseCaptureWithin ||
                (body.ContextMenu != null && body.ContextMenu.IsOpen)) return;
            // Keep the last precise height while offscreen. Width changes cause
            // a fresh text-only measurement, including multiline task content.
            if (ActualHeight > 0) estimatedHeight = ActualHeight;
            Children.Clear(); InvalidateMeasure();
        }
    }

    internal sealed class ViewportRows : IDisposable
    {
        private readonly ScrollViewer scroll;
        private List<ViewportTaskRow> rows = new List<ViewportTaskRow>();
        private DispatcherOperation queued;
        private bool disposed;
        internal int RealizedCount { get { return rows.Count(r => r.Body != null); } }
        internal ViewportRows(ScrollViewer scroll)
        {
            this.scroll = scroll;
            scroll.ScrollChanged += Scrolled; scroll.SizeChanged += Sized;
            scroll.IsVisibleChanged += Visible;
        }
        internal void SetRows(IEnumerable<ViewportTaskRow> value) { rows = value.ToList(); Request(); }
        private void Scrolled(object sender, ScrollChangedEventArgs e) { Request(); }
        private void Sized(object sender, SizeChangedEventArgs e) { Request(); }
        private void Visible(object sender, DependencyPropertyChangedEventArgs e) { Request(); }
        internal void Request()
        {
            if (disposed || queued != null) return;
            queued = scroll.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate { queued = null; Update(); }));
        }
        internal void Update()
        {
            if (disposed) return;
            if (!scroll.IsVisible)
            { if (!UiDrag.IsActive) foreach (ViewportTaskRow row in rows) row.Recycle(); return; }
            if (scroll.ActualHeight <= 0 || scroll.ViewportHeight <= 0) return;
            double buffer = Math.Max(120, scroll.ActualHeight * .7);
            foreach (ViewportTaskRow row in rows)
            {
                if (!row.IsVisible || row.ActualHeight <= 0) continue;
                Rect bounds;
                try { bounds = row.TransformToAncestor(scroll).TransformBounds(new Rect(0, 0, row.ActualWidth, row.ActualHeight)); }
                catch (InvalidOperationException) { continue; }
                if (bounds.Bottom >= -buffer && bounds.Top <= scroll.ActualHeight + buffer) row.Realize();
                else if (!UiDrag.IsActive) row.Recycle();
            }
        }
        public void Dispose()
        {
            if (disposed) return; disposed = true;
            if (queued != null) { queued.Abort(); queued = null; }
            scroll.ScrollChanged -= Scrolled; scroll.SizeChanged -= Sized; scroll.IsVisibleChanged -= Visible;
            rows.Clear();
        }
    }
}
