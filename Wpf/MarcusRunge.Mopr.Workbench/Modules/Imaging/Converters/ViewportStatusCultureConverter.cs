using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Properties;
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using CoreResources = MarcusRunge.Mopr.Workbench.Services.Core.Properties.Resources;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Converters;

/// <summary>
/// Resolves viewport tool and layout labels from the selected application culture.
/// </summary>
public sealed class ViewportStatusCultureConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 2 || values[1] is not CultureInfo currentCulture) return DependencyProperty.UnsetValue;
        if (parameter is not string kind) return DependencyProperty.UnsetValue;
        return kind switch
        {
            "Tool" when values[0] is ImagingTool tool => FormatTool(tool, currentCulture),
            "Viewport" when values[0] is string viewportId => FormatViewport(viewportId, currentCulture),
            "Layout" when values[0] is ImagingLayout layout => System.ComponentModel.TypeDescriptor.GetConverter(typeof(ImagingLayout)).ConvertToString(null, currentCulture, layout) ?? layout.ToString(),
            _ => DependencyProperty.UnsetValue
        };
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => [Binding.DoNothing, Binding.DoNothing];

    private static string FormatViewport(string viewportId, CultureInfo culture)
    {
        // Viewport IDs are stable identities; descriptor titles were localized only at creation time.
        var key = viewportId switch
        {
            "Single.Main" => "ImagingLayoutService_SingleMain",
            "Asc.Axial" or "Mpr.Axial" => "ImagingLayoutService_Axial",
            "Asc.Sagittal" or "Mpr.Sagittal" => "ImagingLayoutService_Sagittal",
            "Asc.Coronal" or "Mpr.Coronal" => "ImagingLayoutService_Coronal",
            "Mpr.Preview3D" => "ImagingLayoutService_3dPreview",
            "TwoByTwo.Viewport1" => "ImagingLayoutService_ViewPort_TwoByTwo_1",
            "TwoByTwo.Viewport2" => "ImagingLayoutService_ViewPort_TwoByTwo_2",
            "TwoByTwo.Viewport3" => "ImagingLayoutService_ViewPort_TwoByTwo_3",
            "TwoByTwo.Viewport4" => "ImagingLayoutService_ViewPort_TwoByTwo_4",
            _ => null
        };
        var title = key is null ? "-" : CoreResources.ResourceManager.GetString(key, culture) ?? throw new InvalidOperationException($"Missing viewport resource '{key}'.");
        var prefix = Resources.ResourceManager.GetString("Viewer_ViewPort", culture) ?? throw new InvalidOperationException("Missing viewport label resource.");
        return $"{prefix}: {title}";
    }

    private static string FormatTool(ImagingTool tool, CultureInfo culture)
    {
        var key = tool switch
        {
            ImagingTool.WindowLevel => "Viewer_Tool_WindowLevel",
            ImagingTool.Zoom => "Viewer_Tool_Zoom",
            ImagingTool.Pan => "Viewer_Tool_Pan",
            ImagingTool.Crosshair => "Viewer_Tool_Crosshair",
            ImagingTool.Measure => "Viewer_Tool_Measure",
            _ => "Viewer_Tool_None"
        };
        var name = Resources.ResourceManager.GetString(key, culture) ?? throw new InvalidOperationException($"Missing imaging resource '{key}'.");
        var format = Resources.ResourceManager.GetString("Viewer_ActiveToolFormat", culture) ?? throw new InvalidOperationException("Missing imaging tool format resource.");
        return string.Format(culture, format, name);
    }
}
