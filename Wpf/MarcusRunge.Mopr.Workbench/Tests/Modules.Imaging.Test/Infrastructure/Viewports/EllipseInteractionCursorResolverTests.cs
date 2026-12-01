using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using System.Windows.Input;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Infrastructure.Viewports
{
    public sealed class EllipseInteractionCursorResolverTests
    {
        [Fact]
        public void Move_Should_Use_Professional_Roi_Cursor()
        {
            Cursor cursor = EllipseInteractionCursorResolver.Resolve(EllipseInteractionMode.Move);

            Assert.NotNull(cursor);
            Assert.NotSame(Cursors.SizeAll, cursor);
            Assert.NotSame(Cursors.Arrow, cursor);
        }

        [Fact]
        public void Rotate_Should_Use_Professional_Roi_Cursor()
        {
            Cursor cursor = EllipseInteractionCursorResolver.Resolve(EllipseInteractionMode.Rotate);

            Assert.NotNull(cursor);
            Assert.NotSame(Cursors.Hand, cursor);
            Assert.NotSame(Cursors.Arrow, cursor);
        }

        [Theory]
        [InlineData((int)EllipseResizeHandle.North)]
        [InlineData((int)EllipseResizeHandle.South)]
        [InlineData((int)EllipseResizeHandle.East)]
        [InlineData((int)EllipseResizeHandle.West)]
        [InlineData((int)EllipseResizeHandle.NorthEast)]
        [InlineData((int)EllipseResizeHandle.NorthWest)]
        [InlineData((int)EllipseResizeHandle.SouthEast)]
        [InlineData((int)EllipseResizeHandle.SouthWest)]
        public void Resize_Should_Use_Professional_Roi_Cursor(int handleValue)
        {
            Cursor cursor = EllipseInteractionCursorResolver.Resolve(EllipseInteractionMode.Resize, (EllipseResizeHandle)handleValue);

            Assert.NotNull(cursor);
            Assert.NotSame(Cursors.Arrow, cursor);
        }

        [Fact]
        public void None_Should_Use_Arrow_Cursor()
        {
            Cursor cursor = EllipseInteractionCursorResolver.Resolve(EllipseInteractionMode.None);

            Assert.Same(Cursors.Arrow, cursor);
        }
    }
}