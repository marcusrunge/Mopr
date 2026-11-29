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
        public void All_Imaging_Commands_Should_Share_One_Responsive_ScrollViewer()
        {
            XDocument document = LoadView("ImagingCommandBarView.xaml");
            XElement rootGrid = document.Root!.Element(PresentationNamespace + "Grid")!;
            XElement scrollViewer = rootGrid.Elements(PresentationNamespace + "ScrollViewer").Single();
            XElement commandPanel = scrollViewer.Element(PresentationNamespace + "StackPanel")!;
            XElement study = commandPanel.Elements(PresentationNamespace + "ToggleButton").Single(element => (string?)element.Attribute(XamlNamespace + "Name") == "StudyMenuToggleButton");
            XElement synchronization = commandPanel.Elements(PresentationNamespace + "ToggleButton").Single(element => (string?)element.Attribute(XamlNamespace + "Name") == "SynchronizationToggleButton");

            Assert.Empty(rootGrid.Elements(PresentationNamespace + "Grid.ColumnDefinitions"));
            Assert.Equal("Auto", (string?)scrollViewer.Attribute("HorizontalScrollBarVisibility"));
            Assert.Equal("Disabled", (string?)scrollViewer.Attribute("VerticalScrollBarVisibility"));
            Assert.DoesNotContain(document.Descendants().Attributes(), attribute => attribute.Value.Contains("StatusText", StringComparison.Ordinal));
            Assert.Same(scrollViewer, study.Ancestors(PresentationNamespace + "ScrollViewer").Single());
            Assert.Same(scrollViewer, synchronization.Ancestors(PresentationNamespace + "ScrollViewer").Single());
            Assert.DoesNotContain(document.Descendants(), element => element.Attributes().Any(attribute => attribute.Name.LocalName is "Canvas.Left" or "Canvas.Top"));
            Assert.DoesNotContain(document.Descendants().Attributes("Margin"), attribute => attribute.Value.Split(',').Any(value => double.TryParse(value, out double margin) && margin < 0));
        }

        [Fact]
        public void Initial_Command_Position_And_Responsive_Scroll_Should_Behave_At_Requested_Sizes_And_Scales()
        {
            RunOnSta(() =>
            {
                foreach (double physicalWidth in new[] { 1280.0, 1600.0, 1920.0, 2560.0 })
                {
                    foreach (double scale in new[] { 1.0, 1.25, 1.5 })
                    {
                        double logicalWidth = physicalWidth / scale;
                        ViewModelLocationProvider.Register<ImagingCommandBarView>(() => new CommandBarViewModel());
                        var view = new ImagingCommandBarView { Width = logicalWidth, Height = 52 };
                        view.Measure(new Size(logicalWidth, 52));
                        view.Arrange(new Rect(0, 0, logicalWidth, 52));
                        view.UpdateLayout();

                        var scrollViewer = FindVisual<ScrollViewer>(view, _ => true);
                        var study = Assert.IsType<ToggleButton>(view.FindName("StudyMenuToggleButton"));
                        var synchronization = Assert.IsType<ToggleButton>(view.FindName("SynchronizationToggleButton"));
                        double studyLeft = study.TranslatePoint(new Point(0, 0), scrollViewer).X;
                        double studyRight = study.TranslatePoint(new Point(study.ActualWidth, 0), scrollViewer).X;
                        double syncRight = synchronization.TranslatePoint(new Point(synchronization.ActualWidth, 0), scrollViewer).X;

                        Assert.Equal(0, scrollViewer.HorizontalOffset);
                        Assert.True(studyLeft >= -0.1, $"The first command starts clipped at {physicalWidth}px/{scale:P0}.");
                        Assert.True(studyRight <= scrollViewer.ViewportWidth + 0.1, $"The first command is not fully visible at {physicalWidth}px/{scale:P0}.");

                        if (scrollViewer.ExtentWidth > scrollViewer.ViewportWidth + 0.1)
                        {
                            scrollViewer.ScrollToHorizontalOffset(scrollViewer.ExtentWidth);
                            view.UpdateLayout();
                            syncRight = synchronization.TranslatePoint(new Point(synchronization.ActualWidth, 0), scrollViewer).X;
                            Assert.True(syncRight <= scrollViewer.ViewportWidth + 0.1, $"Synchronization cannot be reached at {physicalWidth}px/{scale:P0}: sync={syncRight}, offset={scrollViewer.HorizontalOffset}, viewport={scrollViewer.ViewportWidth}, extent={scrollViewer.ExtentWidth}.");
                            view.Width = 2560 / scale;
                            view.Measure(new Size(view.Width, 52));
                            view.Arrange(new Rect(0, 0, view.Width, 52));
                            view.UpdateLayout();
                            studyLeft = study.TranslatePoint(new Point(0, 0), scrollViewer).X;
                            studyRight = study.TranslatePoint(new Point(study.ActualWidth, 0), scrollViewer).X;
                            syncRight = synchronization.TranslatePoint(new Point(synchronization.ActualWidth, 0), scrollViewer).X;
                            Assert.Equal(0, scrollViewer.HorizontalOffset);
                            Assert.True(scrollViewer.ExtentWidth <= scrollViewer.ViewportWidth + 0.1, $"The commands should fit after widening at {physicalWidth}px/{scale:P0}.");
                            Assert.True(studyLeft >= -0.1 && studyRight <= scrollViewer.ViewportWidth + 0.1, $"The first command remains clipped after widening at {physicalWidth}px/{scale:P0}.");
                            Assert.True(syncRight <= scrollViewer.ViewportWidth + 0.1, $"Synchronization remains clipped after widening at {physicalWidth}px/{scale:P0}.");
                        }
                        else
                        {
                            Assert.True(syncRight <= scrollViewer.ViewportWidth + 0.1, $"The final command is clipped despite sufficient width at {physicalWidth}px/{scale:P0}.");
                        }
                    }
                }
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
