using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;
using MarcusRunge.Mopr.Workbench.Core.Mvvm;
using MarcusRunge.Mopr.Workbench.Modules.Import.Properties;
using MarcusRunge.Mopr.Workbench.Services.Application.Models.Import;
using System.IO;
using System.Windows;

namespace MarcusRunge.Mopr.Workbench.Modules.Import.ViewModels
{
    /// <summary>
    /// Represents an operating-system drive available for DICOM import-source selection.
    /// </summary>
    public sealed class ImportDriveItemViewModel : ViewModelBase
    {
        private readonly IApplicationCultureService _cultureService;

        public ImportDriveItemViewModel(DicomImportDriveInfo drive, IApplicationCultureService cultureService)
        {
            ArgumentNullException.ThrowIfNull(drive);
            _cultureService = cultureService ?? throw new ArgumentNullException(nameof(cultureService));
            RootPath = drive.RootPath;
            DriveType = drive.DriveType;
            IsReady = drive.IsReady;
            WeakEventManager<IApplicationCultureService, ApplicationCultureChangedEventArgs>.AddHandler(_cultureService, nameof(IApplicationCultureService.CultureChanged), OnCultureChanged);
        }

        public string DisplayName => $"{Localize(GetDriveTypeResourceKey(DriveType))} ({RootPath})";
        public DriveType DriveType { get; }
        public bool IsReady { get; }
        public string RootPath { get; }
        public string StatusText => Localize(IsReady ? nameof(Resources.ImportDriveStatusReady) : nameof(Resources.ImportDriveStatusNotReady));

        private string Localize(string key) => Resources.ResourceManager.GetString(key, _cultureService.CurrentCulture) ?? throw new InvalidOperationException($"Missing import-drive resource '{key}'.");

        private static string GetDriveTypeResourceKey(DriveType driveType) => driveType switch
        {
            DriveType.CDRom => nameof(Resources.ImportDriveTypeOpticalMedia),
            DriveType.Network => nameof(Resources.ImportDriveTypeNetworkDrive),
            DriveType.Ram => nameof(Resources.ImportDriveTypeVirtualDrive),
            DriveType.Removable => nameof(Resources.ImportDriveTypeRemovableMedia),
            DriveType.Fixed => nameof(Resources.ImportDriveTypeLocalDrive),
            _ => nameof(Resources.ImportDriveTypeOther)
        };

        private void OnCultureChanged(object? sender, ApplicationCultureChangedEventArgs e)
        {
            // Preserve the drive descriptor and selection; only its presentation changes.
            RaisePropertyChanged(nameof(DisplayName));
            RaisePropertyChanged(nameof(StatusText));
        }
    }
}
