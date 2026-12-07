using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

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

        protected override void OnRender(DrawingContext context)
        {
            base.OnRender(context);
            if (groupCardBounds.Count == 0) return;
            Pen outline = CardOutline == null ? null : new Pen(CardOutline, .9);
            foreach (Rect frame in groupCardBounds) context.DrawRoundedRectangle(CardFill, outline, frame, 10, 10);
        }
    }
}
