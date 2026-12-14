using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Converters;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using System;
using System.Globalization;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Converters;

public sealed class MeasurementTitleCultureConverterTests
{
    [Theory]
    [InlineData("de-DE", "Messung")]
    [InlineData("en-US", "Measurement")]
    public void Length_UsesExplicitCultureWithoutChangingMeasurement(string cultureName, string expected)
    {
        var measurement = new ViewportMeasurementViewModel(10, 20);
        var culture = CultureInfo.GetCultureInfo(cultureName);
        var converter = new MeasurementTitleCultureConverter();
        Assert.Equal(expected, converter.Convert([measurement, culture], typeof(string), null!, culture));
        Assert.Equal(MeasurementType.Length, measurement.MeasurementType);
    }
}
