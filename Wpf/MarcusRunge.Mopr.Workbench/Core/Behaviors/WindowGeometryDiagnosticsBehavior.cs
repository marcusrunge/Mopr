using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace MarcusRunge.Mopr.Workbench.Core.Behaviors;

/// <summary>
/// Measures WPF, DWM, native window, client, monitor, and work-area geometry for a window.
/// </summary>
public static partial class WindowGeometryDiagnosticsBehavior
{
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached("IsEnabled", typeof(bool), typeof(WindowGeometryDiagnosticsBehavior), new PropertyMetadata(false, OnIsEnabledChanged));
    public static readonly DependencyProperty DiagnosticNameProperty = DependencyProperty.RegisterAttached("DiagnosticName", typeof(string), typeof(WindowGeometryDiagnosticsBehavior), new PropertyMetadata(string.Empty));
    private static readonly DependencyPropertyKey DiagnosticTextPropertyKey = DependencyProperty.RegisterAttachedReadOnly("DiagnosticText", typeof(string), typeof(WindowGeometryDiagnosticsBehavior), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty DiagnosticTextProperty = DiagnosticTextPropertyKey.DependencyProperty;

    private const int DwmwaExtendedFrameBounds = 9;
    private const int WmDpiChanged = 0x02E0;
    private const int WmWindowPositionChanged = 0x0047;
    private const uint MonitorDefaultToNearest = 2;

    public static bool GetIsEnabled(DependencyObject dependencyObject) => (bool)dependencyObject.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject dependencyObject, bool value) => dependencyObject.SetValue(IsEnabledProperty, value);
    public static string GetDiagnosticName(DependencyObject dependencyObject) => (string)dependencyObject.GetValue(DiagnosticNameProperty);
    public static void SetDiagnosticName(DependencyObject dependencyObject, string value) => dependencyObject.SetValue(DiagnosticNameProperty, value);
    public static string GetDiagnosticText(DependencyObject dependencyObject) => (string)dependencyObject.GetValue(DiagnosticTextProperty);

    private static void OnIsEnabledChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs eventArgs)
    {
        if (dependencyObject is not FrameworkElement element) throw new InvalidOperationException($"{nameof(WindowGeometryDiagnosticsBehavior)} can only be attached to a {nameof(FrameworkElement)}.");
        if ((bool)eventArgs.NewValue) { element.Loaded += OnLoaded; element.Unloaded += OnUnloaded; if (element.IsLoaded) Attach(element); }
        else { element.Loaded -= OnLoaded; element.Unloaded -= OnUnloaded; Detach(element); }
    }

    private static void OnLoaded(object sender, RoutedEventArgs eventArgs) => Attach((FrameworkElement)sender);
    private static void OnUnloaded(object sender, RoutedEventArgs eventArgs) => Detach((FrameworkElement)sender);

    private static void Attach(FrameworkElement element)
    {
        Window? window = Window.GetWindow(element);
        if (window is null) return;
        element.SetValue(WindowProperty, window);
        window.SourceInitialized -= OnSourceInitialized;
        window.SourceInitialized += OnSourceInitialized;
        window.StateChanged -= OnStateChanged;
        window.StateChanged += OnStateChanged;
        if (new WindowInteropHelper(window).Handle != nint.Zero) Connect(element, window);
    }

    private static void Connect(FrameworkElement element, Window window)
    {
        nint handle = new WindowInteropHelper(window).Handle;
        if (handle == nint.Zero || HwndSource.FromHwnd(handle) is not HwndSource source) return;
        if (element.GetValue(SourceProperty) is HwndSource oldSource) oldSource.RemoveHook(WindowProcedure);
        element.SetValue(HandleProperty, handle);
        element.SetValue(SourceProperty, source);
        source.AddHook(WindowProcedure);
        QueueMeasure(element, "Connect");
    }

    private static void Detach(FrameworkElement element)
    {
        if (element.GetValue(WindowProperty) is Window window) { window.SourceInitialized -= OnSourceInitialized; window.StateChanged -= OnStateChanged; }
        if (element.GetValue(SourceProperty) is HwndSource source) source.RemoveHook(WindowProcedure);
        element.ClearValue(WindowProperty); element.ClearValue(SourceProperty); element.ClearValue(HandleProperty);
    }

    private static void OnSourceInitialized(object? sender, EventArgs eventArgs)
    {
        if (sender is not Window window) return;
        foreach (FrameworkElement element in FindElements(window)) Connect(element, window);
    }

    private static void OnStateChanged(object? sender, EventArgs eventArgs)
    {
        if (sender is not Window window) return;
        foreach (FrameworkElement element in FindElements(window)) QueueMeasure(element, "StateChanged");
    }

    private static FrameworkElement[] FindElements(Window window)
    {
        if (window.Content is not DependencyObject root) return [];
        var values = new System.Collections.Generic.List<FrameworkElement>();
        Visit(root, values);
        return [.. values];
    }

    private static void Visit(DependencyObject value, System.Collections.Generic.List<FrameworkElement> values)
    {
        if (value is FrameworkElement element && GetIsEnabled(element)) values.Add(element);
        for (int index = 0; index < System.Windows.Media.VisualTreeHelper.GetChildrenCount(value); index++) Visit(System.Windows.Media.VisualTreeHelper.GetChild(value, index), values);
    }

    private static void QueueMeasure(FrameworkElement element, string reason) => _ = element.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Measure(element, reason));

    private static void Measure(FrameworkElement element, string reason)
    {
        if (element.GetValue(WindowProperty) is not Window window) return;
        nint handle = new WindowInteropHelper(window).Handle;
        if (handle == nint.Zero || !TryReadGeometry(handle, out Geometry geometry)) return;
        Point contentOrigin = element.PointToScreen(new Point(0, 0));
        uint dpi = GetDpiForWindow(handle);
        double scale = dpi > 0 ? dpi / 96.0 : 1.0;
        string name = string.IsNullOrWhiteSpace(GetDiagnosticName(element)) ? window.GetType().Name : GetDiagnosticName(element);
        string text = string.Create(CultureInfo.InvariantCulture, $"{name} | {window.WindowState} | DPI {dpi} | W {geometry.Window} | DWM {geometry.Extended} | Client {geometry.Client} | Work {geometry.Work} | Content {contentOrigin.X:0},{contentOrigin.Y:0} | A {element.ActualWidth:0.0}x{element.ActualHeight:0.0} | M {element.Margin.Left:0.0},{element.Margin.Top:0.0},{element.Margin.Right:0.0},{element.Margin.Bottom:0.0} | Insets px W-DWM {geometry.Extended.Left - geometry.Window.Left},{geometry.Extended.Top - geometry.Window.Top},{geometry.Window.Right - geometry.Extended.Right},{geometry.Window.Bottom - geometry.Extended.Bottom} | Client-DWM {geometry.Client.Left - geometry.Extended.Left},{geometry.Client.Top - geometry.Extended.Top},{geometry.Extended.Right - geometry.Client.Right},{geometry.Extended.Bottom - geometry.Client.Bottom} | DIP {scale:0.###} | {reason}");
        element.SetValue(DiagnosticTextPropertyKey, text);
        AppendLog(text);
    }

    private static bool TryReadGeometry(nint handle, out Geometry geometry)
    {
        geometry = default;
        if (!GetWindowRect(handle, out NativeRectangle windowRectangle)) return false;
        if (DwmGetWindowAttribute(handle, DwmwaExtendedFrameBounds, out NativeRectangle extendedRectangle, Marshal.SizeOf<NativeRectangle>()) < 0) return false;
        if (!GetClientRect(handle, out NativeRectangle localClient)) return false;
        var clientTopLeft = new NativePoint(localClient.Left, localClient.Top); var clientBottomRight = new NativePoint(localClient.Right, localClient.Bottom);
        if (!ClientToScreen(handle, ref clientTopLeft) || !ClientToScreen(handle, ref clientBottomRight)) return false;
        nint monitor = MonitorFromWindow(handle, MonitorDefaultToNearest);
        var monitorInfo = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (monitor == nint.Zero || !GetMonitorInfo(monitor, ref monitorInfo)) return false;
        geometry = new Geometry(windowRectangle, extendedRectangle, new NativeRectangle(clientTopLeft.X, clientTopLeft.Y, clientBottomRight.X, clientBottomRight.Y), monitorInfo.Monitor, monitorInfo.Work);
        return true;
    }

    private static void AppendLog(string text)
    {
        try
        {
            string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MOPR", "Diagnostics");
            Directory.CreateDirectory(directory);
            File.AppendAllText(Path.Combine(directory, "window-geometry.log"), $"{DateTimeOffset.Now:O} {text}{Environment.NewLine}", Encoding.UTF8);
        }
        catch { }
    }

    private static nint WindowProcedure(nint handle, int message, nint wordParameter, nint longParameter, ref bool handled)
    {
        if (message is not WmDpiChanged and not WmWindowPositionChanged) return nint.Zero;
        Window? window = HwndSource.FromHwnd(handle)?.RootVisual as Window;
        if (window is null) return nint.Zero;
        foreach (FrameworkElement element in FindElements(window)) QueueMeasure(element, message == WmDpiChanged ? "WM_DPICHANGED" : "WM_WINDOWPOSCHANGED");
        return nint.Zero;
    }

    private static readonly DependencyProperty WindowProperty = DependencyProperty.RegisterAttached("Window", typeof(Window), typeof(WindowGeometryDiagnosticsBehavior));
    private static readonly DependencyProperty SourceProperty = DependencyProperty.RegisterAttached("Source", typeof(HwndSource), typeof(WindowGeometryDiagnosticsBehavior));
    private static readonly DependencyProperty HandleProperty = DependencyProperty.RegisterAttached("Handle", typeof(nint), typeof(WindowGeometryDiagnosticsBehavior));

    [LibraryImport("dwmapi.dll")] private static partial int DwmGetWindowAttribute(nint windowHandle, int attribute, out NativeRectangle attributeValue, int attributeSize);
    [LibraryImport("user32.dll")] private static partial uint GetDpiForWindow(nint windowHandle);
    [LibraryImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetWindowRect(nint windowHandle, out NativeRectangle rectangle);
    [LibraryImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetClientRect(nint windowHandle, out NativeRectangle rectangle);
    [LibraryImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool ClientToScreen(nint windowHandle, ref NativePoint point);
    [LibraryImport("user32.dll")] private static partial nint MonitorFromWindow(nint windowHandle, uint flags);
    [LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetMonitorInfo(nint monitor, ref MonitorInfo monitorInfo);

    [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public NativePoint(int x, int y) { X = x; Y = y; } public int X; public int Y; }
    [StructLayout(LayoutKind.Sequential)] private struct NativeRectangle { public NativeRectangle(int left, int top, int right, int bottom) { Left = left; Top = top; Right = right; Bottom = bottom; } public int Left; public int Top; public int Right; public int Bottom; public override readonly string ToString() => $"{Left},{Top},{Right},{Bottom}"; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct MonitorInfo { public int Size; public NativeRectangle Monitor; public NativeRectangle Work; public uint Flags; }
    private readonly record struct Geometry(NativeRectangle Window, NativeRectangle Extended, NativeRectangle Client, NativeRectangle Monitor, NativeRectangle Work);
}
