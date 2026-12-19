using MarcusRunge.Mopr.Workbench.Modules.Import.ViewModels;
using MarcusRunge.Mopr.Workbench.Services.Application.Enums;
using MarcusRunge.Mopr.Workbench.Services.Application.Models.Import;
using System.Globalization;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Import.Test.ViewModels;

/// <summary>
/// Ensures completed import results are reprojected without changing their underlying data.
/// </summary>
public sealed class ImportResultCultureTests
{
    [Theory]
    [InlineData(DicomImportStatus.Completed, "All importable DICOM files were imported successfully.", "Alle importierbaren DICOM-Dateien wurden erfolgreich importiert.")]
    [InlineData(DicomImportStatus.CompletedWithErrors, "The import finished, but some files could not be imported.", "Der Import wurde abgeschlossen, einige Dateien konnten jedoch nicht importiert werden.")]
    public void CultureChanged_WhenResultExists_UpdatesOnlyMessage(DicomImportStatus status, string englishExpected, string germanExpected)
    {
        var context = new ImportViewModelTestContext();
        var result = new ImportResultViewModel(context.CultureService.Object);
        result.Apply(new DicomImportResult(status, discoveredFiles: 12, validDicomFiles: 10, importableFiles: 10, importedFiles: 8, failedFiles: 2));

        var initialMessage = result.Message;
        var initialStatus = result.Status;
        var initialImported = result.ImportedFiles;
        var initialFailed = result.FailedFiles;

        context.ChangeCulture(CultureInfo.GetCultureInfo("en-US"));
        Assert.Equal(englishExpected, result.Message);
        context.ChangeCulture(CultureInfo.GetCultureInfo("de-DE"));
        Assert.Equal(germanExpected, result.Message);
        Assert.Equal(initialMessage, result.Message);
        Assert.Equal(initialStatus, result.Status);
        Assert.Equal(initialImported, result.ImportedFiles);
        Assert.Equal(initialFailed, result.FailedFiles);
        context.DicomImportService.VerifyNoOtherCalls();
    }
}
