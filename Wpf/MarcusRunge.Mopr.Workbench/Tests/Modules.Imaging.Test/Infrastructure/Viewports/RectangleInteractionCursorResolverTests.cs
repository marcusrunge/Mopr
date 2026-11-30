using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Infrastructure.Viewports
{
    public sealed class RectangleInteractionCursorResolverTests
    {
        [Fact]
        public void Move_Should_Use_Custom_Move_Resource() => Assert.Equal("RectangleMove.cur", RectangleInteractionCursorResolver.GetResourceFileName(RectangleInteractionMode.Move));

        [Fact]
        public void Rotate_Should_Use_Custom_Rotate_Resource() => Assert.Equal("RectangleRotate.cur", RectangleInteractionCursorResolver.GetResourceFileName(RectangleInteractionMode.Rotate));

        [Fact]
        public void Vertical_Resize_Should_Use_Shared_Custom_Resource()
        {
            Assert.Equal("RectangleResizeVertical.cur", RectangleInteractionCursorResolver.GetResourceFileName(RectangleInteractionMode.Resize, RectangleResizeHandle.North));
            Assert.Equal("RectangleResizeVertical.cur", RectangleInteractionCursorResolver.GetResourceFileName(RectangleInteractionMode.Resize, RectangleResizeHandle.South));
        }

        [Fact]
        public void Horizontal_Resize_Should_Use_Shared_Custom_Resource()
        {
            Assert.Equal("RectangleResizeHorizontal.cur", RectangleInteractionCursorResolver.GetResourceFileName(RectangleInteractionMode.Resize, RectangleResizeHandle.East));
            Assert.Equal("RectangleResizeHorizontal.cur", RectangleInteractionCursorResolver.GetResourceFileName(RectangleInteractionMode.Resize, RectangleResizeHandle.West));
        }

        [Fact]
        public void Diagonal_Resize_Should_Use_The_Corresponding_Custom_Resource()
        {
            Assert.Equal("RectangleResizeNesw.cur", RectangleInteractionCursorResolver.GetResourceFileName(RectangleInteractionMode.Resize, RectangleResizeHandle.NorthEast));
            Assert.Equal("RectangleResizeNesw.cur", RectangleInteractionCursorResolver.GetResourceFileName(RectangleInteractionMode.Resize, RectangleResizeHandle.SouthWest));
            Assert.Equal("RectangleResizeNwse.cur", RectangleInteractionCursorResolver.GetResourceFileName(RectangleInteractionMode.Resize, RectangleResizeHandle.NorthWest));
            Assert.Equal("RectangleResizeNwse.cur", RectangleInteractionCursorResolver.GetResourceFileName(RectangleInteractionMode.Resize, RectangleResizeHandle.SouthEast));
        }

        [Fact]
        public void Unsupported_Target_Should_Not_Claim_A_Custom_Resource()
        {
            Assert.Empty(RectangleInteractionCursorResolver.GetResourceFileName(RectangleInteractionMode.None));
        }
    }
}
