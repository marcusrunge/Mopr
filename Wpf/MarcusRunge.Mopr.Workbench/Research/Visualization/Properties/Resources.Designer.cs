#nullable enable

using System.Globalization;
using System.Resources;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Properties;

public static class Resources
{
    private static readonly ResourceManager ResourceManager = new("MarcusRunge.Mopr.Workbench.Research.Visualization.Properties.Resources", typeof(Resources).Assembly);

    public static CultureInfo? Culture { get; set; }
    public static string WindowTitle => GetString(nameof(WindowTitle));
    public static string Header => GetString(nameof(Header));
    public static string ModelSelection => GetString(nameof(ModelSelection));
    public static string Load => GetString(nameof(Load));
    public static string Cancel => GetString(nameof(Cancel));
    public static string FitToModel => GetString(nameof(FitToModel));
    public static string ResetView => GetString(nameof(ResetView));
    public static string CameraControls => GetString(nameof(CameraControls));
    public static string CameraNavigationHelp => GetString(nameof(CameraNavigationHelp));
    public static string Anterior => GetString(nameof(Anterior));
    public static string Posterior => GetString(nameof(Posterior));
    public static string Left => GetString(nameof(Left));
    public static string Right => GetString(nameof(Right));
    public static string Superior => GetString(nameof(Superior));
    public static string Inferior => GetString(nameof(Inferior));
    public static string Wireframe => GetString(nameof(Wireframe));
    public static string CurrentModel => GetString(nameof(CurrentModel));
    public static string VertexCountFormat => GetString(nameof(VertexCountFormat));
    public static string TriangleCountFormat => GetString(nameof(TriangleCountFormat));
    public static string BoundsFormat => GetString(nameof(BoundsFormat));
    public static string Loading => GetString(nameof(Loading));
    public static string Ready => GetString(nameof(Ready));
    public static string Cancelled => GetString(nameof(Cancelled));
    public static string CancelRequested => GetString(nameof(CancelRequested));
    public static string FailedPrefix => GetString(nameof(FailedPrefix));
    public static string LoadFailureMessage => GetString(nameof(LoadFailureMessage));
    public static string RenderingFailurePrefix => GetString(nameof(RenderingFailurePrefix));
    public static string RenderingFailureMessage => GetString(nameof(RenderingFailureMessage));
    public static string NoModelLoaded => GetString(nameof(NoModelLoaded));
    public static string Sphere => GetString(nameof(Sphere));
    public static string Cube => GetString(nameof(Cube));
    public static string Cylinder => GetString(nameof(Cylinder));
    public static string AsymmetricCylinder => GetString(nameof(AsymmetricCylinder));

    private static string GetString(string name) => ResourceManager.GetString(name, Culture) ?? throw new MissingManifestResourceException($"Missing visualization resource '{name}'.");
}
