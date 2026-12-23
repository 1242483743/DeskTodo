using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace DesktopTodo
{
    public sealed partial class TodoWindow
    {
        private const double CompletedRowMinHeight = 38;
        private const int CompletedFillBatch = 8;
        private FrameworkElement completedSpace;
        private Grid completedDock;
        private Expander completedSection;
        private ToggleButton completedHeader;
        private SectionReveal completedReveal;
        private ScrollViewer completedPendingScroll;
        private FrameworkElement[] completedMovingElements;
        private TranslateTransform completedOffset;
        private RectangleGeometry completedPendingClip;
        private int completedMotionVersion;
        private DispatcherOperation completedPageFill;
        private List<TodoItem> completedPageItems;
        private int preparedCompletedCount;

        private void InitializeCompletedReveal()
        {
            completedSpace = Control<FrameworkElement>("CompletedLayoutSpace");
            completedDock = Control<Grid>("CompletedDock");
            completedPendingScroll = Control<ScrollViewer>("PendingScroll");
            completedSection = Control<Expander>("CompletedSection");
            completedSection.ApplyTemplate();
            completedHeader = (ToggleButton)completedSection.Template.FindName("HeaderToggle", completedSection);
            completedReveal = (SectionReveal)completedSection.Template.FindName("ExpandedContent", completedSection);
            completedMovingElements = new FrameworkElement[]
            {
                completedHeader, (FrameworkElement)completedReveal.Child,
                Control<Button>("ClearCompletedButton"), Control<Border>("CompletedDivider")
            };
            completedSection.Expanded += CompletedDisclosureChanged;
            completedSection.Collapsed += CompletedDisclosureChanged;
            completedDock.SizeChanged += delegate
            {
                if (completedOffset == null) ReserveCompletedSpace();
                else if (completedOffset.HasAnimatedProperties) FinishCompletedReveal();
            };
            completedDock.IsVisibleChanged += delegate
            {
                if (completedDock.IsVisible) QueueCompletedPage();
                else { PauseCompletedPage(); FinishCompletedReveal(); }
                if (completedOffset == null) ReserveCompletedSpace();
            };
            Window.Closed += delegate { CancelCompletedPage(); };
        }

        private void CompletedDisclosureChanged(object sender, RoutedEventArgs e)
        {
            if (e.OriginalSource != completedSection) return;
            PauseCompletedPage();
            int version = ++completedMotionVersion;
            bool opening = completedSection.IsExpanded;
            if (opening && !CompactSearch) completedPendingScroll.ScrollToTop();
            bool canAnimate = completedDock.IsVisible && completedDock.ActualHeight > 0 && MotionEnabled;
            bool needsLayout = completedOffset == null;
            double start = needsLayout ? 0 : completedOffset.Y;
            if (needsLayout) completedOffset = new TranslateTransform();

            bool newlyOpened = opening && !completedReveal.IsExpanded;
            if (newlyOpened)
            {
                PrepareCompletedPage(canAnimate);
                completedReveal.SetExpanded(true, false, 0);
            }
            if (!canAnimate)
            {
                FinishCompletedReveal();
                return;
            }

            if (needsLayout)
            {
                // The dock is already sized to its open state. Keep the pending
                // list at its folded viewport size while painting the transition.
                // On a compact card reserve the real bounds first, so history never covers a pending hit target.
                bool compact = completedPendingScroll.ActualHeight < 2.5 * CompletedRowMinHeight;
                completedSpace.Height = FoldedCompletedSpace();
                completedDock.UpdateLayout();
                if (compact)
                {
                    completedSpace.Height = completedDock.ActualHeight + completedDock.Margin.Top;
                    completedDock.UpdateLayout();
                }
            }
            double extent = completedReveal.ActualHeight;
            if (newlyOpened) start = extent;
            double end = opening ? 0 : extent;
            if (extent < 1 || Math.Abs(end - start) < 1)
            {
                FinishCompletedReveal();
                return;
            }

            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var duration = new Duration(TimeSpan.FromMilliseconds(
                Math.Max(70, (opening ? 230 : 175) * Math.Abs(end - start) / extent)));
            var motion = new DoubleAnimation(start, end, duration) { EasingFunction = ease };
            motion.Completed += delegate { if (version == completedMotionVersion) FinishCompletedReveal(); };
            completedOffset.BeginAnimation(TranslateTransform.YProperty, null);
            completedOffset.Y = start;
            foreach (FrameworkElement element in completedMovingElements) element.RenderTransform = completedOffset;

            Rect clipStart = CompletedPendingBounds(extent - start);
            Rect clipEnd = CompletedPendingBounds(extent - end);
            if (completedPendingClip == null) completedPendingClip = new RectangleGeometry();
            completedPendingClip.BeginAnimation(RectangleGeometry.RectProperty, null);
            completedPendingClip.Rect = clipStart;
            completedPendingScroll.Clip = completedPendingClip;
            completedPendingClip.BeginAnimation(RectangleGeometry.RectProperty,
                new RectAnimation(clipStart, clipEnd, duration) { EasingFunction = ease });
            completedOffset.BeginAnimation(TranslateTransform.YProperty, motion);
        }

        private Rect CompletedPendingBounds(double covered)
        {
            double reserved = Math.Max(0, completedSpace.Height - FoldedCompletedSpace());
            return new Rect(0, 0, completedPendingScroll.ActualWidth,
                Math.Max(0, completedPendingScroll.ActualHeight - Math.Max(0, covered - reserved)));
        }

        private void FinishCompletedReveal()
        {
            if (completedOffset == null) return;
            ++completedMotionVersion;
            completedOffset.BeginAnimation(TranslateTransform.YProperty, null);
            foreach (FrameworkElement element in completedMovingElements) element.RenderTransform = Transform.Identity;
            completedOffset = null;
            if (completedPendingClip != null)
            {
                completedPendingClip.BeginAnimation(RectangleGeometry.RectProperty, null);
                completedPendingClip = null;
                completedPendingScroll.Clip = null;
            }

            if (completedSection.IsExpanded) QueueCompletedPage();
            else
            {
                CancelCompletedPage();
                completedReveal.SetExpanded(false, false, 0);
                completedVisibleLimit = CompletedPageSize;
                Control<StackPanel>("CompletedList").Children.Clear();
                PruneRowCache();
            }
            ReserveCompletedSpace();
            // Commit the new viewport at the start of the list, even on a reversed transition.
            if (completedSection.IsExpanded && !CompactSearch) completedPendingScroll.ScrollToTop();
        }

        private void PrepareCompletedPage(bool animate)
        {
            if (CompactSearch) return;
            SizeCompletedArea();
            var history = Control<ScrollViewer>("CompletedScroll");
            completedPageItems = VisibleCompleted().ToList();
            int firstScreen = (int)Math.Ceiling(history.MaxHeight / CompletedRowMinHeight) + 1;
            int limit = animate ? Math.Min(firstScreen, completedVisibleLimit) : completedVisibleLimit;
            ShowCompletedRows(limit);
            history.ScrollToHome();
        }

        private void ShowCompletedRows(int limit)
        {
            preparedCompletedCount = Math.Min(limit, completedPageItems.Count);
            var rows = new List<UIElement>();
            AppendCompletedPage(rows, completedPageItems, limit);
            ReconcileRows(Control<StackPanel>("CompletedList"), rows);
            if (preparedCompletedCount >= Math.Min(completedVisibleLimit, completedPageItems.Count))
                completedPageItems = null;
        }

        private void QueueCompletedPage()
        {
            if (completedPageItems == null || completedPageFill != null ||
                completedOffset != null || !completedSection.IsExpanded || !completedDock.IsVisible) return;
            completedPageFill = Window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate
            {
                completedPageFill = null;
                ShowCompletedRows(Math.Min(completedVisibleLimit, preparedCompletedCount + CompletedFillBatch));
                QueueCompletedPage();
            }));
        }

        private void PauseCompletedPage()
        {
            if (completedPageFill == null) return;
            completedPageFill.Abort();
            completedPageFill = null;
        }

        private void CancelCompletedPage()
        {
            PauseCompletedPage();
            completedPageItems = null;
        }

        private double FoldedCompletedSpace()
        {
            return (completedHeader.ActualHeight > 0 ? completedHeader.ActualHeight : 48) + completedDock.Margin.Top;
        }

        private void ReserveCompletedSpace()
        {
            double height = completedSection.IsExpanded && completedDock.ActualHeight > 0
                ? completedDock.ActualHeight + completedDock.Margin.Top : FoldedCompletedSpace();
            completedSpace.Height = completedDock.Visibility == Visibility.Visible ? height : 0;
        }
    }
}
