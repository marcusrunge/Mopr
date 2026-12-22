using MarcusRunge.Mopr.Workbench.Contracts.Application.Administration.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Configuration.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Identity.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Security.Services;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.Dialog;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.Identity;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.Import;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.Media;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.RepositoryAdministration;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.RepositoryRecovery;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.Studies;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.SystemCheck;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.UserAdministration;
using MarcusRunge.Mopr.Workbench.Services.Core.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Miras.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Repository.Contracts;
using Microsoft.Extensions.Logging;
using System.Reflection;

namespace MarcusRunge.Mopr.Workbench.Services.Application.Bases
{
    internal abstract class ApplicationBase(ILogger? logger, IImagingService? imagingService, IAdministrativeAuthorizationService? administrativeAuthorizationService, IOperatingSystemIdentityProvider? operatingSystemIdentityProvider, IPersistence? persistence, IRepository? repository, IMachineConfigurationService machineConfigurationService, IMiras miras) : IApplicationBase, IApplication
    {
        protected IDialogService? _dialogService;
        protected IIdentityService? _identityService;
        protected IImagingSessionApplicationService? _imagingSession;
        protected IImportService? _importService;
        protected IMediaService? _mediaService;
        protected IRepositoryLocationAdministrationService? _repositoryAdministration;
        protected IRepositoryRecoveryActionService? _repositoryRecovery;
        protected IStudiesService? _studiesService;
        protected ISystemCheckService? _systemCheck;
        protected IUserAdministrationService? _userAdministration;

        private readonly Lock _exceptionThrownLock = new();
        private Action<Exception>? _exceptionThrown;

        public event Action<Exception> ExceptionThrown
        {
            add
            {
                lock (_exceptionThrownLock)
                {
                    _exceptionThrown += value;
                }
            }
            remove
            {
                lock (_exceptionThrownLock)
                {
                    _exceptionThrown -= value;
                }
            }
        }

        IAdministrativeAuthorizationService? IApplicationBase.AdministrativeAuthorizationService => administrativeAuthorizationService;

        IAuditIdentityProvider? IApplicationBase.AuditIdentityProvider => (_identityService as IIdentityServiceBase)?.AuditIdentityProvider;

        public IDialogService? DialogService => _dialogService;

        public IIdentityService? IdentityService => _identityService;

        public IImagingSessionApplicationService? ImagingSession => _imagingSession;

        public IImportService? ImportService => _importService;

        ILogger? IApplicationBase.Logger => logger;

        IImagingService? IApplicationBase.ImagingService => imagingService;

        IMachineConfigurationService IApplicationBase.MachineConfigurationService => machineConfigurationService;

        public IMediaService? MediaService => _mediaService;

        IMiras IApplicationBase.Miras => miras;

        IOperatingSystemIdentityProvider? IApplicationBase.OperatingSystemIdentityProvider => operatingSystemIdentityProvider;

        IPersistence? IApplicationBase.Persistence => persistence;

        public IPersistenceOperationState? PersistenceOperationState => persistence?.OperationState;

        IRepository? IApplicationBase.Repository => repository;

        public IRepositoryLocationAdministrationService? RepositoryAdministration => _repositoryAdministration;

        IRepositoryLocationAdministrationService? IApplicationBase.RepositoryAdministration => _repositoryAdministration;

        public IRepositoryRecoveryActionService? RepositoryRecovery => _repositoryRecovery;

        public IStudiesService? StudiesService => _studiesService;
        public ISystemCheckService? SystemCheck => _systemCheck;

        public IUserAdministrationService? UserAdministration => _userAdministration;

        void IApplicationBase.OnExceptionThrown(Exception exception) => ReportException(exception);

        /// <inheritdoc/>
        public void ReportException(Exception exception)
        {
            ArgumentNullException.ThrowIfNull(exception);

            logger?.LogError(exception, "Exception thrown in {AssemblyName}", Assembly.GetCallingAssembly().GetName().Name);

            Action<Exception>? handlers;

            lock (_exceptionThrownLock)
            {
                handlers = _exceptionThrown;
            }

            if (handlers is null) return;

            foreach (var handler in handlers.GetInvocationList().Cast<Action<Exception>>())
            {
                try
                {
                    handler(exception);
                }
                catch (Exception callbackException)
                {
                    logger?.LogError(callbackException, "Exception thrown by ExceptionThrown event handler.");
                }
            }
        }
    }
}