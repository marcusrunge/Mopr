using System.Globalization;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Import.Test.ViewModels;

/// <summary>
/// Verifies that culture changes only update import presentation.
/// </summary>
public sealed class ImportViewModelCultureTests
{
    [Fact]
    public void CultureChanged_WhenNoImportIsRunning_UpdatesPresentationWithoutStartingImport()
    {
        var context = new ImportViewModelTestContext();
        var german = CultureInfo.GetCultureInfo("de-DE");
        var english = CultureInfo.GetCultureInfo("en-US");

        Assert.Equal("Import abbrechen", context.ViewModel.CancelImportButtonText);
        Assert.Equal("Gefundene Quellen: 0", context.ViewModel.DriveSearchFoundCountText);

        context.ChangeCulture(english);

        Assert.Equal("Cancel import", context.ViewModel.CancelImportButtonText);
        Assert.Equal("Sources found: 0", context.ViewModel.DriveSearchFoundCountText);
        Assert.False(context.ViewModel.IsImporting);

        context.ChangeCulture(german);

        Assert.Equal("Import abbrechen", context.ViewModel.CancelImportButtonText);
        context.DicomImportService.VerifyNoOtherCalls();
    }
}
