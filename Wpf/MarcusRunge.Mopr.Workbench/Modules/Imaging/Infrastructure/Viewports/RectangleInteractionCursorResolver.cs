using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Resources;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports
{
    /// <summary>
    /// Maps rectangle interactions to a consistent embedded cursor family and preserves Windows cursors as safe fallbacks.
    /// </summary>
    internal static class RectangleInteractionCursorResolver
    {
        private const string CursorBaseUri = "pack://application:,,,/MarcusRunge.Mopr.Workbench.Modules.Imaging;component/Assets/Cursors/";
        private static readonly Lazy<Cursor> MoveCursor = CreateLazyCursor("RectangleMove.cur", Cursors.SizeAll);
        private static readonly Lazy<Cursor> ResizeHorizontalCursor = CreateLazyCursor("RectangleResizeHorizontal.cur", Cursors.SizeWE);
        private static readonly Lazy<Cursor> ResizeNeswCursor = CreateLazyCursor("RectangleResizeNesw.cur", Cursors.SizeNESW);
        private static readonly Lazy<Cursor> ResizeNwseCursor = CreateLazyCursor("RectangleResizeNwse.cur", Cursors.SizeNWSE);
        private static readonly Lazy<Cursor> ResizeVerticalCursor = CreateLazyCursor("RectangleResizeVertical.cur", Cursors.SizeNS);
        private static readonly Lazy<Cursor> RotateCursor = CreateLazyCursor("RectangleRotate.cur", Cursors.Hand);

        internal static Cursor Resolve(RectangleInteractionMode mode, RectangleResizeHandle resizeHandle = default) => mode switch
        {
            RectangleInteractionMode.Move => MoveCursor.Value,
            RectangleInteractionMode.Rotate => RotateCursor.Value,
            RectangleInteractionMode.Resize => resizeHandle switch
            {
                RectangleResizeHandle.North or RectangleResizeHandle.South => ResizeVerticalCursor.Value,
                RectangleResizeHandle.East or RectangleResizeHandle.West => ResizeHorizontalCursor.Value,
                RectangleResizeHandle.NorthEast or RectangleResizeHandle.SouthWest => ResizeNeswCursor.Value,
                RectangleResizeHandle.NorthWest or RectangleResizeHandle.SouthEast => ResizeNwseCursor.Value,
                _ => Cursors.Arrow
            },
            _ => Cursors.Arrow
        };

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

        private static Lazy<Cursor> CreateLazyCursor(string fileName, Cursor fallback) => new(() => LoadCursor(fileName, fallback));

        private static Cursor LoadCursor(string fileName, Cursor fallback)
        {
            try
            {
                Uri resourceUri = new($"{CursorBaseUri}{fileName}", UriKind.Absolute);
                StreamResourceInfo? resource = Application.GetResourceStream(resourceUri);
                if (resource == null) return fallback;
                using Stream stream = resource.Stream;
                return new Cursor(stream);
            }
            catch (Exception exception) when (exception is IOException or ArgumentException or InvalidOperationException or NotSupportedException)
            {
                // Cursor feedback must never block imaging interaction when an embedded visual asset is unavailable.
                return fallback;
            }
        }
    }
}
