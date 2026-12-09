using Microsoft.Xaml.Behaviors;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace MarcusRunge.Mopr.Workbench.Core.Behaviors
{
    public partial class KeepWindowOnScreenBehavior : Behavior<Window>
    {
        private bool _isAdjusting;

        protected override void OnAttached()
        {
            base.OnAttached();
            AssociatedObject.SourceInitialized += OnWindowTrigger;
            AssociatedObject.DpiChanged += OnDpiChanged;
            AssociatedObject.StateChanged += OnStateChanged;
            AssociatedObject.SizeChanged += OnWindowTrigger;
        }

        protected override void OnDetaching()
        {
            AssociatedObject.SourceInitialized -= OnWindowTrigger;
            AssociatedObject.DpiChanged -= OnDpiChanged;
            AssociatedObject.StateChanged -= OnStateChanged;
            AssociatedObject.SizeChanged -= OnWindowTrigger;
            base.OnDetaching();
        }

        private void OnWindowTrigger(object? sender, EventArgs e) => FitAndMoveToScreen();

        private void OnDpiChanged(object sender, DpiChangedEventArgs e) => FitAndMoveToScreen();

        private void OnStateChanged(object? sender, EventArgs e)
        {
            if (AssociatedObject.WindowState == WindowState.Normal)
            {
                AssociatedObject.Dispatcher.BeginInvoke(FitAndMoveToScreen);
            }
        }

        private void FitAndMoveToScreen()
        {
            if (_isAdjusting || AssociatedObject.WindowState != WindowState.Normal)
                return;

            _isAdjusting = true;
            try
            {
                var hwnd = new WindowInteropHelper(AssociatedObject).Handle;
                if (hwnd == IntPtr.Zero)
                    return;

                // Monitor-Arbeitsfläche (ohne Taskleiste) in physischen Pixeln abrufen
                IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
                var monitorInfo = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (!GetMonitorInfo(monitor, ref monitorInfo))
                    return;

                RECT workAreaPx = monitorInfo.rcWork;

                // Physische Pixel in WPF-DIPs umrechnen
                var dpi = VisualTreeHelper.GetDpi(AssociatedObject);
                double workLeft = workAreaPx.Left / dpi.DpiScaleX;
                double workTop = workAreaPx.Top / dpi.DpiScaleY;
                double maxWorkWidth = (workAreaPx.Right - workAreaPx.Left) / dpi.DpiScaleX;
                double maxWorkHeight = (workAreaPx.Bottom - workAreaPx.Top) / dpi.DpiScaleY;

                double currentWidth = double.IsNaN(AssociatedObject.Width) ? AssociatedObject.ActualWidth : AssociatedObject.Width;
                double currentHeight = double.IsNaN(AssociatedObject.Height) ? AssociatedObject.ActualHeight : AssociatedObject.Height;

                if (currentWidth <= 0 || currentHeight <= 0)
                    return;

                // Fenster verkleinern, falls es größer als der Bildschirm ist
                if (currentWidth > maxWorkWidth)
                {
                    if (AssociatedObject.SizeToContent is SizeToContent.Width or SizeToContent.WidthAndHeight)
                        AssociatedObject.SizeToContent = AssociatedObject.SizeToContent == SizeToContent.WidthAndHeight
                            ? SizeToContent.Height
                            : SizeToContent.Manual;

                    if (AssociatedObject.MinWidth > maxWorkWidth)
                        AssociatedObject.MinWidth = maxWorkWidth;

                    AssociatedObject.Width = maxWorkWidth;
                    currentWidth = maxWorkWidth;
                }

                if (currentHeight > maxWorkHeight)
                {
                    if (AssociatedObject.SizeToContent is SizeToContent.Height or SizeToContent.WidthAndHeight)
                        AssociatedObject.SizeToContent = AssociatedObject.SizeToContent == SizeToContent.WidthAndHeight
                            ? SizeToContent.Width
                            : SizeToContent.Manual;

                    if (AssociatedObject.MinHeight > maxWorkHeight)
                        AssociatedObject.MinHeight = maxWorkHeight;

                    AssociatedObject.Height = maxWorkHeight;
                    currentHeight = maxWorkHeight;
                }

                // Fenster vollständig in den sichtbaren Bereich schieben
                double maxLeft = workLeft + maxWorkWidth - currentWidth;
                double maxTop = workTop + maxWorkHeight - currentHeight;

                double clampedLeft = Math.Clamp(AssociatedObject.Left, workLeft, Math.Max(workLeft, maxLeft));
                double clampedTop = Math.Clamp(AssociatedObject.Top, workTop, Math.Max(workTop, maxTop));

                if (Math.Abs(AssociatedObject.Left - clampedLeft) > 0.5)
                    AssociatedObject.Left = clampedLeft;

                if (Math.Abs(AssociatedObject.Top - clampedTop) > 0.5)
                    AssociatedObject.Top = clampedTop;
            }
            finally
            {
                _isAdjusting = false;
            }
        }

        private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

        [LibraryImport("user32.dll")]
        private static partial nint MonitorFromWindow(nint windowHandle, uint flags);

        [LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool GetMonitorInfo(nint monitor, ref MONITORINFO monitorInfo);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }
    }
}