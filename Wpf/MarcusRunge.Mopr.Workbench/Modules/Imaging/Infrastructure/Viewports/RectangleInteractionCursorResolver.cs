using System.Windows.Input;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports
{
    internal sealed class RectangleInteractionCursorResolver : RoiInteractionCursorResolverBase
    {
        private RectangleInteractionCursorResolver()
        {
        }

        internal static string GetResourceFileName(RectangleInteractionMode mode, RectangleResizeHandle resizeHandle = default) => mode switch
        {
            RectangleInteractionMode.Move => "RectangleMove.cur",
            RectangleInteractionMode.Rotate => "RectangleRotate.cur",
            RectangleInteractionMode.Resize => resizeHandle switch
            {
                RectangleResizeHandle.North or RectangleResizeHandle.South => "RectangleResizeVertical.cur",
                RectangleResizeHandle.East or RectangleResizeHandle.West => "RectangleResizeHorizontal.cur",
                RectangleResizeHandle.NorthEast or RectangleResizeHandle.SouthWest => "RectangleResizeNesw.cur",
                RectangleResizeHandle.NorthWest or RectangleResizeHandle.SouthEast => "RectangleResizeNwse.cur",
                _ => string.Empty
            },
            _ => string.Empty
        };

        internal static Cursor Resolve(RectangleInteractionMode mode, RectangleResizeHandle resizeHandle = default) => mode switch
        {
            RectangleInteractionMode.Move => MoveCursor,
            RectangleInteractionMode.Rotate => RotateCursor,
            RectangleInteractionMode.Resize => ResolveResize(resizeHandle),
            _ => Cursors.Arrow
        };

        private static Cursor ResolveResize(RectangleResizeHandle resizeHandle) => resizeHandle switch
        {
            RectangleResizeHandle.North or RectangleResizeHandle.South => ResizeVerticalCursor,
            RectangleResizeHandle.East or RectangleResizeHandle.West => ResizeHorizontalCursor,
            RectangleResizeHandle.NorthEast or RectangleResizeHandle.SouthWest => ResizeNeswCursor,
            RectangleResizeHandle.NorthWest or RectangleResizeHandle.SouthEast => ResizeNwseCursor,
            _ => Cursors.Arrow
        };
    }
}