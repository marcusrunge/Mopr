using System;
using System.IO;
using System.Windows.Input;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports
{
    internal abstract class RoiInteractionCursorResolverBase
    {
        private const string CursorAssetRoot = "/MarcusRunge.Mopr.Workbench.Modules.Imaging;component/Assets/Cursors";

        protected static Cursor MoveCursor { get; } = LoadCursor("RectangleMove.cur");
        protected static Cursor ResizeHorizontalCursor { get; } = LoadCursor("RectangleResizeHorizontal.cur");
        protected static Cursor ResizeNeswCursor { get; } = LoadCursor("RectangleResizeNesw.cur");
        protected static Cursor ResizeNwseCursor { get; } = LoadCursor("RectangleResizeNwse.cur");
        protected static Cursor ResizeVerticalCursor { get; } = LoadCursor("RectangleResizeVertical.cur");
        protected static Cursor RotateCursor { get; } = LoadCursor("RectangleRotate.cur");
        protected static Cursor VertexMoveCursor { get; } = LoadCursor("PolygonVertex.cur");

        private static Cursor LoadCursor(string fileName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
            Uri resourceUri = new($"{CursorAssetRoot}/{fileName}", UriKind.Relative);
            System.Windows.Resources.StreamResourceInfo resource = System.Windows.Application.GetResourceStream(resourceUri) ?? throw new InvalidOperationException($"The ROI interaction cursor resource '{resourceUri}' could not be loaded.");
            using Stream stream = resource.Stream;
            return new Cursor(stream);
        }
    }
}
