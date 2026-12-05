using System.Windows.Input;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports
{
    internal sealed class AnnotationInteractionCursorResolver : RoiInteractionCursorResolverBase
    {
        private AnnotationInteractionCursorResolver()
        { }

        internal static Cursor ResolveMove() => MoveCursor;
    }
}