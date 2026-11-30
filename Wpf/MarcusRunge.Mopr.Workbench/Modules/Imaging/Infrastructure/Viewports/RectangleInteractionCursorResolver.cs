using System.Windows.Input;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports
{
    /// <summary>
    /// Maps the authoritative rectangle interaction target to the corresponding WPF cursor.
    /// </summary>
    internal static class RectangleInteractionCursorResolver
    {
        internal static Cursor Resolve(RectangleInteractionMode mode, RectangleResizeHandle resizeHandle = default) => mode switch
        {
            RectangleInteractionMode.Move => Cursors.SizeAll,
            RectangleInteractionMode.Rotate => Cursors.Hand,
            RectangleInteractionMode.Resize => resizeHandle switch
            {
                RectangleResizeHandle.North or RectangleResizeHandle.South => Cursors.SizeNS,
                RectangleResizeHandle.East or RectangleResizeHandle.West => Cursors.SizeWE,
                RectangleResizeHandle.NorthEast or RectangleResizeHandle.SouthWest => Cursors.SizeNESW,
                RectangleResizeHandle.NorthWest or RectangleResizeHandle.SouthEast => Cursors.SizeNWSE,
                _ => Cursors.Arrow
            },
            _ => Cursors.Arrow
        };
    }
}
