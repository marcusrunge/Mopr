using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using System.Windows;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Infrastructure.Viewports
{
    public sealed class AnnotationOverlayGeometryTests
    {
        [Fact]
        public void Create_Should_Keep_Label_Inside_Viewport_At_Right_Edge()
        {
            AnnotationOverlayGeometry geometry = AnnotationOverlayGeometry.Create(new Point(490, 150), new Size(160, 40), new Size(500, 300));

            Assert.True(geometry.LabelBounds.Left >= 0);
            Assert.True(geometry.LabelBounds.Right <= 500);
            Assert.True(geometry.LabelBounds.Bottom <= 300);
        }

        [Fact]
        public void Contains_Should_Accept_Marker_And_Label()
        {
            AnnotationOverlayGeometry geometry = AnnotationOverlayGeometry.Create(new Point(100, 100), new Size(120, 30), new Size(500, 300));

            Assert.True(geometry.Contains(new Point(100, 100), 2));
            Assert.True(geometry.Contains(new Point(geometry.LabelBounds.Left + 5, geometry.LabelBounds.Top + 5), 2));
            Assert.False(geometry.Contains(new Point(450, 280), 2));
        }

        [Fact]
        public void Label_Size_Should_Remain_Independent_Of_Image_Zoom()
        {
            AnnotationOverlayGeometry first = AnnotationOverlayGeometry.Create(new Point(100, 100), new Size(120, 30), new Size(500, 300));
            AnnotationOverlayGeometry second = AnnotationOverlayGeometry.Create(new Point(200, 200), new Size(120, 30), new Size(500, 300));

            Assert.Equal(first.LabelBounds.Size, second.LabelBounds.Size);
        }
    }
}
