using System;
using System.Windows;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports
{
    internal readonly record struct AnnotationOverlayGeometry(Point Anchor, Point LabelOrigin, Rect LabelBounds)
    {
        internal const double LabelHorizontalOffset = 18.0;
        internal const double LabelVerticalOffset = -18.0;
        internal const double MarkerRadius = 5.0;
        internal const double MaximumLabelWidth = 280.0;
        internal const double TextHorizontalPadding = 8.0;
        internal const double TextVerticalPadding = 6.0;

        internal bool Contains(Point hostPoint, double tolerance)
        {
            Rect expandedLabel = LabelBounds;
            expandedLabel.Inflate(tolerance, tolerance);
            return expandedLabel.Contains(hostPoint) || (hostPoint - Anchor).Length <= MarkerRadius + tolerance;
        }

        internal static AnnotationOverlayGeometry Create(Point anchor, Size labelSize, Size viewportSize)
        {
            double width = Math.Min(Math.Max(1.0, labelSize.Width + TextHorizontalPadding * 2.0), MaximumLabelWidth);
            double height = Math.Max(1.0, labelSize.Height + TextVerticalPadding * 2.0);
            double x = anchor.X + LabelHorizontalOffset;
            if (x + width > viewportSize.Width) x = Math.Max(0.0, anchor.X - LabelHorizontalOffset - width);
            double y = anchor.Y + LabelVerticalOffset - height;
            if (y < 0.0) y = Math.Min(Math.Max(0.0, viewportSize.Height - height), anchor.Y - LabelVerticalOffset);
            return new AnnotationOverlayGeometry(anchor, new Point(x, y), new Rect(x, y, width, height));
        }
    }
}
