using MarcusRunge.Mopr.Workbench.Modules.Imaging.Properties;
using System.Globalization;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels;

public sealed class PropertiesPanelCultureResourceTests
{
    [Theory]
    [InlineData("en-US", "Modality", "Description")]
    [InlineData("de-DE", "Modalität", "Beschreibung")]
    public void ResourceManager_ResolvesExplicitCultureIndependentlyOfThreadCulture(string cultureName, string expectedModality, string expectedDescription)
    {
        var requestedCulture = CultureInfo.GetCultureInfo(cultureName);
        Assert.Equal(expectedModality, Resources.ResourceManager.GetString("PropertiesPanel_Modality", requestedCulture));
        Assert.Equal(expectedDescription, Resources.ResourceManager.GetString("PropertiesPanel_Description", requestedCulture));
    }
}
