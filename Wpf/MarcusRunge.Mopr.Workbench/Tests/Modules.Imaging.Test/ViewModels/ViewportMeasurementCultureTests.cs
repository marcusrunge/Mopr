using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using System.Globalization;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels;

public sealed class ViewportMeasurementCultureTests
{
    [Fact]
    public void ApplyDisplayCulture_ChangesOnlyPresentation()
    {
        var measurement = new ViewportMeasurementViewModel(10, 20);
        var identity = measurement.Id;
        var created = measurement.CreatedAtUtc;
        var modified = measurement.ModifiedAtUtc;
        var german = CultureInfo.GetCultureInfo("de-DE");
        var english = CultureInfo.GetCultureInfo("en-US");

        measurement.ApplyDisplayCulture(german);
        Assert.Equal("Messung", measurement.DisplayTitle);
        measurement.ApplyDisplayCulture(english);
        Assert.Equal("Measurement", measurement.DisplayTitle);
        Assert.Equal(identity, measurement.Id);
        Assert.Equal(created, measurement.CreatedAtUtc);
        Assert.Equal(modified, measurement.ModifiedAtUtc);
    }
}
