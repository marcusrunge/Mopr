using System.Windows.Input;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports
{
    internal sealed class FreehandInteractionCursorResolver : RoiInteractionCursorResolverBase
    {
        public static Cursor Resolve(PolygonInteractionMode mode) => mode switch
        {
            PolygonInteractionMode.Move => MoveCursor,
            PolygonInteractionMode.Vertex => VertexMoveCursor,
            _ => Cursors.Arrow
        };
    }
}
