using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;
using System.Windows;
using MarcusRunge.Mopr.Workbench.Services.Application.Enums;
using MarcusRunge.Mopr.Workbench.Services.Application.Models.Import;

namespace MarcusRunge.Mopr.Workbench.Modules.Import.ViewModels
{
    /// <summary>
    /// Provides the user-facing representation of a DICOM import result.
    /// </summary>
    public sealed class ImportResultViewModel : BindableBase
    {
        private readonly IApplicationCultureService _cultureService;
        private string? _messageResourceKey;
        public ImportResultViewModel(IApplicationCultureService cultureService)
        {
            _cultureService = cultureService ?? throw new ArgumentNullException(nameof(cultureService));
            WeakEventManager<IApplicationCultureService, ApplicationCultureChangedEventArgs>.AddHandler(_cultureService, nameof(IApplicationCultureService.CultureChanged), OnCultureChanged);
        }

        private int _discoveredFiles;
        private int _existingFiles;
        private int _failedFiles;
        private int _importableFiles;
        private int _importedFiles;
        private bool _isSuccessful;
        private string _message = string.Empty;
        private int _skippedFiles;
        private DicomImportStatus _status;
        private int _validDicomFiles;

        public int DiscoveredFiles
        {
            get => _discoveredFiles;
            private set => SetProperty(ref _discoveredFiles, value);
        }

        public int ExistingFiles
        {
            get => _existingFiles;
            private set => SetProperty(ref _existingFiles, value);
        }

        public int FailedFiles
        {
            get => _failedFiles;
            private set => SetProperty(ref _failedFiles, value);
        }

        public int ImportableFiles
        {
            get => _importableFiles;
            private set => SetProperty(ref _importableFiles, value);
        }

        public int ImportedFiles
        {
            get => _importedFiles;
            private set => SetProperty(ref _importedFiles, value);
        }

        public bool IsSuccessful
        {
            get => _isSuccessful;
            private set => SetProperty(ref _isSuccessful, value);
        }

        public string Message
        {
            get => _message;
            private set => SetProperty(ref _message, value);
        }

        public int OtherSkippedFiles => Math.Max(0, SkippedFiles - ExistingFiles);

        public int SkippedFiles
        {
            get => _skippedFiles;
            private set => SetProperty(ref _skippedFiles, value);
        }

        public DicomImportStatus Status
        {
            get => _status;
            private set => SetProperty(ref _status, value);
        }

        public int ValidDicomFiles
        {
            get => _validDicomFiles;
            private set => SetProperty(ref _validDicomFiles, value);
        }

        public void Apply(DicomImportResult result)
        {
            ArgumentNullException.ThrowIfNull(result);

            Status = result.Status;
            IsSuccessful = result.IsSuccessful;
            DiscoveredFiles = result.DiscoveredFiles;
            ValidDicomFiles = result.ValidDicomFiles;
            ImportableFiles = result.ImportableFiles;
            ImportedFiles = result.ImportedFiles;
            ExistingFiles = result.ExistingFiles;
            SkippedFiles = result.SkippedFiles;
            RaisePropertyChanged(nameof(OtherSkippedFiles));
            FailedFiles = result.FailedFiles;
            _messageResourceKey = GetMessageResourceKey(result);
            Message = Localize(_messageResourceKey);
        }

        private string Localize(string key) => Properties.Resources.ResourceManager.GetString(key, _cultureService.CurrentCulture) ?? throw new InvalidOperationException($"Missing import-result resource '{key}'.");

        private void OnCultureChanged(object? sender, ApplicationCultureChangedEventArgs e)
        {
            // Keep the completed result immutable and update only its localized projection.
            if (_messageResourceKey is not null) Message = Localize(_messageResourceKey);
        }

        private static string GetMessageResourceKey(DicomImportResult result)
        {
            if (result.ImportedFiles == 0 && result.FailedFiles == 0 && result.ImportableFiles > 0 && result.ExistingFiles == result.ImportableFiles) return nameof(Properties.Resources.ImportResultNoNewImages);
            if (result.ValidDicomFiles == 0) return nameof(Properties.Resources.ImportResultNoValidDicomFiles);

            return result.Status switch
            {
                DicomImportStatus.Completed => nameof(Properties.Resources.ImportResultCompleted),
                DicomImportStatus.CompletedWithSkippedFiles => nameof(Properties.Resources.ImportResultCompletedWithSkippedFiles),
                DicomImportStatus.CompletedWithErrors => nameof(Properties.Resources.ImportResultCompletedWithErrors),
                DicomImportStatus.Canceled => nameof(Properties.Resources.ImportResultCanceled),
                DicomImportStatus.SourceMissing => nameof(Properties.Resources.ImportResultSourceMissing),
                DicomImportStatus.SourceUnavailable => nameof(Properties.Resources.ImportResultSourceUnavailable),
                DicomImportStatus.SourceTypeUnsupported => nameof(Properties.Resources.ImportResultSourceTypeUnsupported),
                DicomImportStatus.DefaultRepositoryMissing => nameof(Properties.Resources.ImportResultDefaultRepositoryMissing),
                DicomImportStatus.RepositoryUnavailable => nameof(Properties.Resources.ImportResultRepositoryUnavailable),
                DicomImportStatus.AuditIdentityUnavailable => nameof(Properties.Resources.ImportResultAuditIdentityUnavailable),
                _ => nameof(Properties.Resources.ImportResultFailed)
            };
        }
    }
}