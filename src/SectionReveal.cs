using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace DesktopTodo
{
    public sealed class SectionReveal : Decorator
    {
        private static readonly DependencyProperty FractionProperty = DependencyProperty.Register(
            "Fraction", typeof(double), typeof(SectionReveal), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));
        private int version;

        public SectionReveal()
        {
            ClipToBounds = true;
            Visibility = Visibility.Collapsed;
            IsVisibleChanged += delegate { if (!IsVisible) Finish(); };
        }

        internal bool IsExpanded { get; private set; }
        internal bool IsOpening { get { return IsExpanded && HasAnimatedProperties; } }
        internal bool IsClosing { get { return !IsExpanded && HasAnimatedProperties; } }
        internal double Fraction { get { return (double)GetValue(FractionProperty); } }

        internal void SetExpanded(bool expanded, bool animate, int milliseconds)
        {
            double start = Fraction;
            double end = expanded ? 1 : 0;
            int token = ++version;
            IsExpanded = expanded;
            if (!animate || Math.Abs(end - start) < .001)
            {
                Complete();
                return;
            }

            Visibility = Visibility.Visible;
            IsHitTestVisible = expanded;
            BeginAnimation(FractionProperty, null);
            SetValue(FractionProperty, start);
            var reveal = new DoubleAnimation(start, end, TimeSpan.FromMilliseconds(Math.Max(60, milliseconds * Math.Abs(end - start))))
            { EasingFunction = new QuadraticEase { EasingMode = expanded ? EasingMode.EaseOut : EasingMode.EaseInOut } };
            reveal.Completed += delegate { if (version == token) Complete(); };
            BeginAnimation(FractionProperty, reveal);
        }

        internal void Finish()
        {
            if (HasAnimatedProperties) Complete();
        }

        private void Complete()
        {
            ++version;
            BeginAnimation(FractionProperty, null);
            SetValue(FractionProperty, IsExpanded ? 1.0 : 0.0);
            IsHitTestVisible = IsExpanded;
            Visibility = IsExpanded ? Visibility.Visible : Visibility.Collapsed;
        }

        protected override Size MeasureOverride(Size constraint)
        {
            if (Child == null) return new Size();
            // Keep the content at its natural layout and reserve only the revealed portion.
            Child.Measure(new Size(constraint.Width, double.PositiveInfinity));
            return new Size(Child.DesiredSize.Width, Child.DesiredSize.Height * Fraction);
        }

        protected override Size ArrangeOverride(Size size)
        {
            if (Child != null) Child.Arrange(new Rect(0, 0, size.Width, Child.DesiredSize.Height));
            return size;
        }
    }
}
