using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels;
using MarcusRunge.Toolbox.Localization.Wpf;
using System.Globalization;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Converters
{
    public sealed class EnumDescriptionValueConverterTests
    {
        private readonly EnumDescriptionValueConverter _converter = new();

        private enum FallbackType
        {
            First
        }

        [Fact]
        public void Convert_Should_Handle_Enum_Without_Localized_Description()
        {
            Assert.Equal(nameof(FallbackType.First), _converter.Convert(FallbackType.First, typeof(string), null, CultureInfo.InvariantCulture));
        }

        [Fact]
        public void Convert_Should_Return_NonEnum_Values_Unchanged()
        {
            object value = new();

            Assert.Same(value, _converter.Convert(value, typeof(string), null, CultureInfo.InvariantCulture));
        }

        [Fact]
        public void Convert_Should_Return_Null_Without_Throwing_For_Null()
        {
            Assert.Null(_converter.Convert(null, typeof(string), null, CultureInfo.InvariantCulture));
        }

        [Theory]
        [InlineData(MeasurementType.Length, "de-DE", "Länge")]
        [InlineData(MeasurementType.Angle, "de-DE", "Winkel")]
        [InlineData(MeasurementType.Length, "en-US", "Length")]
        [InlineData(MeasurementType.Angle, "en-US", "Angle")]
        public void Convert_Should_Use_Localized_Enum_Description(MeasurementType value, string cultureName, string expected)
        {
            CultureInfo originalCulture = CultureInfo.CurrentCulture;
            CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo culture = CultureInfo.GetCultureInfo(cultureName);
                CultureInfo.CurrentCulture = culture;
                CultureInfo.CurrentUICulture = culture;

                Assert.Equal(expected, _converter.Convert(value, typeof(string), null, culture));
            }
            finally
            {
                CultureInfo.CurrentCulture = originalCulture;
                CultureInfo.CurrentUICulture = originalUiCulture;
            }
        }

        [Fact]
        public void Measurement_Type_Selection_Should_Retain_The_Enum_Value()
        {
            var context = new ImagingCommandBarViewModelTestContext();

            context.ViewModel.ActiveMeasurementType = MeasurementType.Rectangle;

            Assert.Equal(MeasurementType.Rectangle, context.MeasurementTypeSelectionService.ActiveMeasurementType);
            Assert.Equal(MeasurementType.Rectangle, context.ViewModel.ActiveMeasurementType);
            Assert.Equal([MeasurementType.Length, MeasurementType.Angle, MeasurementType.Ellipse, MeasurementType.Rectangle, MeasurementType.Polygon, MeasurementType.Freehand, MeasurementType.Annotation], context.ViewModel.MeasurementTypes);
            Assert.All(context.ViewModel.MeasurementTypes, value => Assert.IsType<MeasurementType>(value));
        }
    }
}