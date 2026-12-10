using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Test.Views
{
    public sealed class MainWindowStatusLayoutTests
    {
        private static readonly XNamespace PresentationNamespace = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

        [Fact]
        public void Global_Status_And_User_Information_Should_Own_Separate_Footer_Columns()
        {
            XDocument document = LoadMainWindow();
            XElement footer = document.Descendants(PresentationNamespace + "Border").Single(element => (string?)element.Attribute("Grid.Row") == "1");
            XElement grid = footer.Element(PresentationNamespace + "Grid")!;
            XElement[] columns = grid.Element(PresentationNamespace + "Grid.ColumnDefinitions")!.Elements(PresentationNamespace + "ColumnDefinition").ToArray();
            XElement status = grid.Elements(PresentationNamespace + "StackPanel").Single(element => (string?)element.Attribute("Grid.Column") == "0");
            XElement user = grid.Elements(PresentationNamespace + "StackPanel").Single(element => (string?)element.Attribute("Grid.Column") == "2");
            XElement statusText = status.Element(PresentationNamespace + "TextBlock")!;
            XElement indicator = status.Element(PresentationNamespace + "Ellipse")!;

            Assert.Equal(new[] { "Auto", "*", "Auto" }, columns.Select(column => (string?)column.Attribute("Width")));
            Assert.Equal("Horizontal", (string?)status.Attribute("Orientation"));
            Assert.Equal("Center", (string?)status.Attribute("VerticalAlignment"));
            Assert.Equal("Center", (string?)user.Attribute("VerticalAlignment"));
            Assert.Equal("0,0,8,0", (string?)indicator.Attribute("Margin"));
            Assert.Equal(0, status.Elements().ToList().IndexOf(indicator));
            Assert.Equal(1, status.Elements().ToList().IndexOf(statusText));
            Assert.Equal("{Binding GlobalStatusText}", (string?)statusText.Attribute("Text"));
            Assert.Equal("CharacterEllipsis", (string?)statusText.Attribute("TextTrimming"));
            Assert.Equal("{Binding GlobalStatusText}", (string?)statusText.Attribute("ToolTip"));
            XElement currentUserDisplayName = user.Descendants(PresentationNamespace + "TextBlock").Single(element => (string?)element.Attribute("Text") == "{Binding CurrentUserDisplayName}");
            Assert.Equal("{Binding CurrentUserDisplayName}", (string?)currentUserDisplayName.Attribute("Text"));
            Assert.DoesNotContain(status.Descendants(), element => element.Name == PresentationNamespace + "Button");
            Assert.DoesNotContain(document.Descendants(), element => element.Attributes().Any(attribute => attribute.Name.LocalName is "Canvas.Left" or "Canvas.Top"));
            Assert.DoesNotContain(document.Descendants().Attributes("Margin"), attribute => attribute.Value.Split(',').Any(value => double.TryParse(value, out double margin) && margin < 0));
        }

        private static XDocument LoadMainWindow()
        {
            const string resourceName = "MarcusRunge.Mopr.Workbench.Test.TestData.MainWindow.xaml";
            using Stream stream = typeof(MainWindowStatusLayoutTests).Assembly.GetManifestResourceStream(resourceName)!;
            return XDocument.Load(stream);
        }
    }
}
