using System.Windows.Input;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports
{
    internal enum PolygonInteractionMode
    { None, Move, Vertex }

    internal sealed class PolygonInteractionCursorResolver : RoiInteractionCursorResolverBase
    {
        public static Cursor Resolve(PolygonInteractionMode mode) => mode switch
        {
            PolygonInteractionMode.Move => MoveCursor,
            PolygonInteractionMode.Vertex => VertexMoveCursor,
            _ => Cursors.Arrow
        };
    }
}