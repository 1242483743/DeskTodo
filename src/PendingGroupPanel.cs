using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DesktopTodo
{
    // Draw each group behind its rows so reordering and viewport realization
    // keep working on the original flat list.
    public sealed class PendingGroupPanel : StackPanel
    {
        public static readonly DependencyProperty CardFillProperty = DependencyProperty.Register(
            "CardFill", typeof(Brush), typeof(PendingGroupPanel), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty CardOutlineProperty = DependencyProperty.Register(
            "CardOutline", typeof(Brush), typeof(PendingGroupPanel), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public Brush CardFill { get { return (Brush)GetValue(CardFillProperty); } set { SetValue(CardFillProperty, value); } }
        public Brush CardOutline { get { return (Brush)GetValue(CardOutlineProperty); } set { SetValue(CardOutlineProperty, value); } }
        internal bool CardsEnabled { get; set; }
        private List<Rect> groupCardBounds = new List<Rect>();
        internal IReadOnlyList<Rect> GroupCardBounds { get { return groupCardBounds; } }

        protected override Size ArrangeOverride(Size finalSize)
        {
            Size arranged = base.ArrangeOverride(finalSize);
            if (!CardsEnabled && groupCardBounds.Count == 0) return arranged;
            var frames = new List<Rect>();
            if (CardsEnabled && arranged.Width > 1)
            {
                Grid heading = null, last = null;
                foreach (UIElement child in InternalChildren)
                {
                    Grid row = child as Grid;
                    TodoItem item = row == null ? null : row.Tag as TodoItem;
                    if (heading != null && item != null && !item.IsCompleted) { last = row; continue; }
                    AddCard(frames, heading, last, arranged);
                    heading = UiDrag.IsBoundary(row, "DeskTodo.Group") ? row : null;
                    last = heading;
                }
                AddCard(frames, heading, last, arranged);
            }
            if (!groupCardBounds.SequenceEqual(frames))
            {
                EndFold();
                groupCardBounds = frames;
                InvalidateVisual();
            }
            return arranged;
        }

        private static void AddCard(List<Rect> frames, Grid heading, Grid last, Size space)
        {
            if (heading == null) return;
            const double inset = .5;
            double top = System.Math.Max(inset, VisualTreeHelper.GetOffset(heading).Y - 5);
            double bottom = System.Math.Min(space.Height - inset,
                VisualTreeHelper.GetOffset(last).Y + last.RenderSize.Height + (last == heading ? 4 : 0));
            if (bottom > top) frames.Add(new Rect(inset, top, space.Width - 2 * inset, bottom - top));
        }

        // The list keeps its final layout throughout the transition. The card edge,
        // clipped rows and all subsequent groups share one eased displacement.
        private int movingGroup = -1;
        private RectangleGeometry movingFrame;
        private TranslateTransform following;
        private readonly List<System.Action> restore = new List<System.Action>();

        internal int GroupIndex(Grid heading)
        {
            int index = -1;
            foreach (UIElement child in InternalChildren)
            {
                if (child is Grid && UiDrag.IsBoundary(child as Grid, "DeskTodo.Group")) index++;
                if (child == heading) return index;
            }
            return -1;
        }

        internal double CurrentHeight(int index)
        {
            if (index < 0 || index >= groupCardBounds.Count) return 0;
            return index == movingGroup ? movingFrame.Rect.Height : groupCardBounds[index].Height;
        }

        internal void EndFold()
        {
            if (movingGroup < 0) return;
            foreach (var undo in restore) undo();
            restore.Clear();
            movingGroup = -1;
            movingFrame = null;
            following = null;
            InvalidateVisual();
        }

        internal void AnimateFold(int index, double previousHeight, double viewport)
        {
            if (index < 0 || index >= groupCardBounds.Count || previousHeight <= 0 || viewport < 1) return;
            Rect end = groupCardBounds[index];
            double shift = previousHeight - end.Height;
            if (System.Math.Abs(shift) < 1) return;
            // Never sweep a multi-page list across the window in a fraction of a second.
            shift = System.Math.Sign(shift) * System.Math.Min(System.Math.Abs(shift), viewport);
            var duration = new Duration(System.TimeSpan.FromMilliseconds(shift < 0 ? 190 : 150));
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            movingGroup = index;
            var frame = movingFrame = new RectangleGeometry(end, 11, 11);
            Rect start = end;
            start.Height = shift < 0 ? previousHeight : end.Height + shift;
            frame.Rect = start;
            var edge = new RectAnimation(start, end, duration) { EasingFunction = ease };
            edge.Completed += delegate { if (movingFrame == frame) EndFold(); };
            frame.BeginAnimation(RectangleGeometry.RectProperty, edge);
            following = new TranslateTransform(0, shift);
            following.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(shift, 0, duration) { EasingFunction = ease });
            foreach (UIElement child in InternalChildren)
            {
                UIElement row = child;
                double y = VisualTreeHelper.GetOffset(row).Y;
                if (y < end.Top) continue;
                if (y > end.Bottom)
                {
                    var original = row.RenderTransform;
                    var moved = new TransformGroup { Children = { original, following } };
                    row.RenderTransform = moved;
                    restore.Add(delegate { if (row.RenderTransform == moved) row.RenderTransform = original; });
                }
                else if (shift < 0 && row is Grid && ((Grid)row).Tag is TodoItem && row.Clip == null)
                {
                    var clip = new RectangleGeometry(new Rect(0, end.Top - y, ActualWidth, end.Height));
                    var from = clip.Rect;
                    from.Height = start.Height;
                    var target = clip.Rect;
                    clip.Rect = from;
                    clip.BeginAnimation(RectangleGeometry.RectProperty, new RectAnimation(from, target, duration) { EasingFunction = ease });
                    row.Clip = clip;
                    restore.Add(delegate { if (row.Clip == clip) row.Clip = null; });
                }
            }
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext context)
        {
            base.OnRender(context);
            if (groupCardBounds.Count == 0) return;
            Pen outline = CardOutline == null ? null : new Pen(CardOutline, .8);
            for (int i = 0; i < groupCardBounds.Count; i++)
            {
                if (i == movingGroup) context.DrawGeometry(CardFill, outline, movingFrame);
                else
                {
                    if (i == movingGroup + 1 && following != null) context.PushTransform(following);
                    context.DrawRoundedRectangle(CardFill, outline, groupCardBounds[i], 11, 11);
                }
            }
            if (following != null && movingGroup + 1 < groupCardBounds.Count) context.Pop();
        }
    }
}
