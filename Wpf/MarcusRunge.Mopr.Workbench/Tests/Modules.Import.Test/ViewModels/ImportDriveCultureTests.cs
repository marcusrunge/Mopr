using MarcusRunge.Mopr.Workbench.Services.Application.Models.Import;
using Moq;
using System.Globalization;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Import.Test.ViewModels;

/// <summary>
/// Verifies that drive labels change language without refreshing operating-system drives.
/// </summary>
public sealed class ImportDriveCultureTests
{
    [Fact]
    public async Task CultureChanged_WhenDrivesAreListed_ReprojectsLabelsWithoutRefreshingDrives()
    {
        var context = new ImportViewModelTestContext();
        context.SetDrives(new DicomImportDriveInfo(@"E:\", DriveType.Removable, false), new DicomImportDriveInfo(@"I:\", DriveType.CDRom, true));
        context.ViewModel.OnDialogOpened(new DialogParameters());
        await ImportViewModelTestContext.WaitUntilAsync(() => !context.ViewModel.IsRefreshingDrives, TestContext.Current.CancellationToken);

        Assert.Equal(2, context.ViewModel.AvailableDrives.Count);
        var removable = context.ViewModel.AvailableDrives[0];
        var optical = context.ViewModel.AvailableDrives[1];
        Assert.Equal(@"E:\", removable.RootPath);
        Assert.Equal("Wechseldatenträger (E:\\)", removable.DisplayName);
        Assert.Equal("Kein zugängliches Medium", removable.StatusText);
        Assert.Equal("Optisches Medium (I:\\)", optical.DisplayName);
        Assert.Equal("Bereit", optical.StatusText);

        context.ChangeCulture(CultureInfo.GetCultureInfo("en-US"));
        Assert.Equal("Removable medium (E:\\)", removable.DisplayName);
        Assert.Equal("No accessible medium", removable.StatusText);
        Assert.Equal("Optical medium (I:\\)", optical.DisplayName);
        Assert.Equal("Ready", optical.StatusText);
        Assert.Same(removable, context.ViewModel.AvailableDrives[0]);
        Assert.Same(optical, context.ViewModel.AvailableDrives[1]);

        context.ChangeCulture(CultureInfo.GetCultureInfo("de-DE"));
        Assert.Equal("Wechseldatenträger (E:\\)", removable.DisplayName);
        Assert.Equal("Bereit", optical.StatusText);
        context.DriveProvider.Verify(provider => provider.GetDrivesAsync(It.IsAny<CancellationToken>()), Moq.Times.Once);
        context.DicomImportService.VerifyNoOtherCalls();
    }
}