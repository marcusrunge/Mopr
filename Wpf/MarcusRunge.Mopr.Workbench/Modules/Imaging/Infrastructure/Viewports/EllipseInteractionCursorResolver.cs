using System.Windows.Input;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports
{
    internal sealed class EllipseInteractionCursorResolver : RoiInteractionCursorResolverBase
    {
        private EllipseInteractionCursorResolver()
        {
        }

        internal static string GetResourceFileName(EllipseInteractionMode mode, EllipseResizeHandle resizeHandle = default) => mode switch
        {
            EllipseInteractionMode.Move => "RectangleMove.cur",
            EllipseInteractionMode.Rotate => "RectangleRotate.cur",
            EllipseInteractionMode.Resize => resizeHandle switch
            {
                EllipseResizeHandle.North or EllipseResizeHandle.South => "RectangleResizeVertical.cur",
                EllipseResizeHandle.East or EllipseResizeHandle.West => "RectangleResizeHorizontal.cur",
                EllipseResizeHandle.NorthEast or EllipseResizeHandle.SouthWest => "RectangleResizeNesw.cur",
                EllipseResizeHandle.NorthWest or EllipseResizeHandle.SouthEast => "RectangleResizeNwse.cur",
                _ => string.Empty
            },
            _ => string.Empty
        };

        internal static Cursor Resolve(EllipseInteractionMode mode, EllipseResizeHandle resizeHandle = default) => mode switch
        {
            EllipseInteractionMode.Move => MoveCursor,
            EllipseInteractionMode.Rotate => RotateCursor,
            EllipseInteractionMode.Resize => ResolveResize(resizeHandle),
            _ => Cursors.Arrow
        };

        private static Cursor ResolveResize(EllipseResizeHandle resizeHandle) => resizeHandle switch
        {
            EllipseResizeHandle.North or EllipseResizeHandle.South => ResizeVerticalCursor,
            EllipseResizeHandle.East or EllipseResizeHandle.West => ResizeHorizontalCursor,
            EllipseResizeHandle.NorthEast or EllipseResizeHandle.SouthWest => ResizeNeswCursor,
            EllipseResizeHandle.NorthWest or EllipseResizeHandle.SouthEast => ResizeNwseCursor,
            _ => Cursors.Arrow
        };
    }
}