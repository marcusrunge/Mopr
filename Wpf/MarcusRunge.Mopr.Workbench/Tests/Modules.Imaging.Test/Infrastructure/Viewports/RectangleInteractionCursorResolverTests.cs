using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using System.Windows.Input;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Infrastructure.Viewports
{
    public sealed class RectangleInteractionCursorResolverTests
    {
        [Fact]
        public void Move_Should_Use_SizeAll() => Assert.Same(Cursors.SizeAll, RectangleInteractionCursorResolver.Resolve(RectangleInteractionMode.Move));

        [Fact]
        public void Rotate_Should_Use_Hand() => Assert.Same(Cursors.Hand, RectangleInteractionCursorResolver.Resolve(RectangleInteractionMode.Rotate));

        [Fact]
        public void Vertical_Resize_Should_Use_SizeNS()
        {
            Assert.Same(Cursors.SizeNS, RectangleInteractionCursorResolver.Resolve(RectangleInteractionMode.Resize, RectangleResizeHandle.North));
            Assert.Same(Cursors.SizeNS, RectangleInteractionCursorResolver.Resolve(RectangleInteractionMode.Resize, RectangleResizeHandle.South));
        }

        [Fact]
        public void Horizontal_Resize_Should_Use_SizeWE()
        {
            Assert.Same(Cursors.SizeWE, RectangleInteractionCursorResolver.Resolve(RectangleInteractionMode.Resize, RectangleResizeHandle.East));
            Assert.Same(Cursors.SizeWE, RectangleInteractionCursorResolver.Resolve(RectangleInteractionMode.Resize, RectangleResizeHandle.West));
        }

        [Fact]
        public void NorthEast_SouthWest_Resize_Should_Use_SizeNESW()
        {
            Assert.Same(Cursors.SizeNESW, RectangleInteractionCursorResolver.Resolve(RectangleInteractionMode.Resize, RectangleResizeHandle.NorthEast));
            Assert.Same(Cursors.SizeNESW, RectangleInteractionCursorResolver.Resolve(RectangleInteractionMode.Resize, RectangleResizeHandle.SouthWest));
        }

        [Fact]
        public void NorthWest_SouthEast_Resize_Should_Use_SizeNWSE()
        {
            Assert.Same(Cursors.SizeNWSE, RectangleInteractionCursorResolver.Resolve(RectangleInteractionMode.Resize, RectangleResizeHandle.NorthWest));
            Assert.Same(Cursors.SizeNWSE, RectangleInteractionCursorResolver.Resolve(RectangleInteractionMode.Resize, RectangleResizeHandle.SouthEast));
        }

        [Fact]
        public void None_Should_Use_Arrow() => Assert.Same(Cursors.Arrow, RectangleInteractionCursorResolver.Resolve(RectangleInteractionMode.None));
    }
}
