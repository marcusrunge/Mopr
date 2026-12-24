using MarcusRunge.Mopr.Workbench.Modules.Imaging.Views;
using Prism.Mvvm;
using System;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Xml.Linq;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Views
{
    public sealed class ImagingCommandBarLayoutTests
    {
        private static readonly XNamespace PresentationNamespace = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        private static readonly XNamespace XamlNamespace = "http://schemas.microsoft.com/winfx/2006/xaml";

        [Fact]
        public void All_Imaging_Commands_Should_Use_A_Wrapping_Panel_Without_Horizontal_Scrolling()
        {
            XDocument document = LoadView("ImagingCommandBarView.xaml");
            XElement commandPanel = document.Descendants(PresentationNamespace + "WrapPanel").Single(element => element.Descendants(PresentationNamespace + "ToggleButton").Any(button => (string?)button.Attribute(XamlNamespace + "Name") == "StudyMenuToggleButton"));
            XElement study = commandPanel.Descendants(PresentationNamespace + "ToggleButton").Single(element => (string?)element.Attribute(XamlNamespace + "Name") == "StudyMenuToggleButton");
            XElement synchronization = commandPanel.Descendants(PresentationNamespace + "ToggleButton").Single(element => (string?)element.Attribute(XamlNamespace + "Name") == "SynchronizationToggleButton");
            XElement measurementSelector = commandPanel.Descendants(PresentationNamespace + "ComboBox").Single(element => ((string?)element.Attribute("ItemsSource"))?.Contains("MeasurementTypes", StringComparison.Ordinal) == true);
            XElement selectorGroup = measurementSelector.Parent!;

            Assert.Same(commandPanel, study.Ancestors(PresentationNamespace + "WrapPanel").First());
            Assert.Same(commandPanel, synchronization.Ancestors(PresentationNamespace + "WrapPanel").First());
            Assert.Equal(PresentationNamespace + "StackPanel", selectorGroup.Name);
            Assert.Contains(selectorGroup.Elements(PresentationNamespace + "TextBlock"), element => element.Attribute("Text") is not null);
            Assert.DoesNotContain(document.Descendants(PresentationNamespace + "ScrollViewer"), element => (string?)element.Attribute("HorizontalScrollBarVisibility") is "Auto" or "Visible");
            Assert.DoesNotContain(document.Descendants().Attributes(), attribute => attribute.Value.Contains("StatusText", StringComparison.Ordinal));
            Assert.DoesNotContain(document.Descendants(), element => element.Attributes().Any(attribute => attribute.Name.LocalName is "Canvas.Left" or "Canvas.Top"));
        }

        [Fact]
        public void Wrapping_Panel_Should_Grow_Vertically_When_Available_Width_Decreases()
        {
            RunOnSta(() =>
            {
                var panel = new WrapPanel { ItemHeight = 42 };
                for (int index = 0; index < 12; index++) panel.Children.Add(new Button { Width = 120, Height = 42 });

                panel.Measure(new Size(2560, double.PositiveInfinity));
                double wideHeight = panel.DesiredSize.Height;
                panel.Measure(new Size(900, double.PositiveInfinity));
                double narrowHeight = panel.DesiredSize.Height;

                Assert.True(narrowHeight > wideHeight, $"Expected wrapping to increase height: wide={wideHeight}, narrow={narrowHeight}.");
            });
        }

        [Fact]
        public void Angle_Mode_Selector_And_Overlay_Should_Use_The_Shared_Semantic_Brushes()
        {
            XDocument theme = LoadView("WorkbenchTheme.xaml");
            XElement innerBrush = theme.Descendants(PresentationNamespace + "SolidColorBrush").Single(element => (string?)element.Attribute(XamlNamespace + "Key") == "MeasurementInnerAngleBrush");
            XElement reflexBrush = theme.Descendants(PresentationNamespace + "SolidColorBrush").Single(element => (string?)element.Attribute(XamlNamespace + "Key") == "MeasurementReflexAngleBrush");
            XDocument properties = LoadView("PropertiesPanelView.xaml");
            XElement modeSelector = properties.Descendants(PresentationNamespace + "ComboBox").Single(element => ((string?)element.Attribute("SelectedItem"))?.Contains("SelectedMeasurement.AngleMode", StringComparison.Ordinal) == true);
            XElement template = modeSelector.Element(PresentationNamespace + "ComboBox.ItemTemplate")!.Element(PresentationNamespace + "DataTemplate")!;
            string overlay = LoadText("MeasurementOverlayControl.cs");

            Assert.Equal("#60E1EB", (string?)innerBrush.Attribute("Color"));
            Assert.Equal("#FFB547", (string?)reflexBrush.Attribute("Color"));
            Assert.Contains("MeasurementInnerAngleBrush", template.ToString());
            Assert.Contains("MeasurementReflexAngleBrush", template.ToString());
            Assert.Contains("EnumDescriptionValueConverter", template.ToString());
            Assert.Contains("MeasurementInnerAngleBrush", overlay);
            Assert.Contains("MeasurementReflexAngleBrush", overlay);
        }

        private static T FindVisual<T>(DependencyObject root, Predicate<T> predicate) where T : DependencyObject
        {
            if (root is T match && predicate(match)) return match;
            for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            {
                T? result = FindVisual(VisualTreeHelper.GetChild(root, index), predicate);
                if (result != null) return result;
            }
            throw new InvalidOperationException($"A visual of type '{typeof(T).Name}' matching the requested condition was not found.");
        }

        private static void RunOnSta(Action action)
        {
            Exception? exception = null;
            var thread = new Thread(() =>
            {
                try
                {
                    action();
                }
                catch (Exception error)
                {
                    exception = error;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (exception != null) ExceptionDispatchInfo.Capture(exception).Throw();
        }

        private static XDocument LoadView(string fileName)
        {
            using Stream stream = GetResourceStream(fileName);
            return XDocument.Load(stream);
        }

        private static string LoadText(string fileName)
        {
            using StreamReader reader = new(GetResourceStream(fileName));
            return reader.ReadToEnd();
        }

        private static Stream GetResourceStream(string fileName)
        {
            string resourceName = $"MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.TestData.{fileName}";
            return typeof(ImagingCommandBarLayoutTests).Assembly.GetManifestResourceStream(resourceName) ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' was not found.");
        }

        private sealed class CommandBarViewModel
        {
        }
    }
}
