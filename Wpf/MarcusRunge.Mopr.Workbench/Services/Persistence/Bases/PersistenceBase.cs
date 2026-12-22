using MarcusRunge.Mopr.Workbench.Contracts.Application.Lifetime.Services;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contexts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Implementations;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Reflection;

namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Bases
{
    /// <summary>
    /// Provides the shared infrastructure for the Persistence module.
    /// </summary>
    internal abstract class PersistenceBase : IPersistenceBase, IPersistence
    {
        private const string PersistenceReportedKey = "MOPR.Persistence.Reported";
        private const string PersistenceOperationKey = "MOPR.Persistence.Operation";

        protected IDicomImportPersistenceService? _dicomImport;
        protected IInstanceRepository? _instance;
        protected IImportedSeriesRepository? _importedSeries;
        protected IImagingSessionPersistenceService? _imagingSession;
        protected IPersistenceIntegrityService? _integrity;
        protected IMeasurementRepository? _measurement;
        protected IReviewRepository? _review;
        protected IRepositoryLocationRepository? _repositoryLocation;
        protected ISeriesRepository? _series;
        protected IStudyRepository? _study;
        protected IStudyCatalogRepository? _studyCatalog;
        protected IUnrealObjectRepository? _unrealObject;
        protected IUserRepository? _user;

        private readonly ILifetimeService _applicationLifetime;
        private readonly Lock _configurationSynchronization = new();
        private readonly Lock _exceptionThrownLock = new();
        private readonly SemaphoreSlim _initializationSemaphore = new(1, 1);
        private readonly PersistenceOperationState _operationState = new();
        private readonly ILogger? _logger;
        private readonly IDisposable? _persistenceConfigurationSubscription;
        private readonly CancellationTokenRegistration _shutdownRegistration;
        private IDbContextFactory<PersistenceDbContext>? _dbContextFactory;
        private Action<Exception>? _exceptionThrown;
        private Task _initialization = Task.CompletedTask;
        private PersistenceConfiguration? _persistenceConfiguration;
        private ServiceProvider? _serviceProvider;

        internal PersistenceBase(ILogger? logger, ILifetimeService? applicationLifetime, IObservable<PersistenceConfiguration>? persistenceConfigurationObservable)
        {
            _logger = logger;
            _applicationLifetime = applicationLifetime ?? throw new ArgumentNullException(nameof(applicationLifetime), "Application lifetime cannot be null.");

            // Shutdown prevents further configuration notifications and releases
            // the provider after in-flight operations receive the stopping token.
            _shutdownRegistration = _applicationLifetime.ApplicationStopping.Register(DisposePersistenceInfrastructure);

            // BehaviorSubject delivers its current value synchronously. The queued
            // task represents initialization of the matching published configuration.
            _persistenceConfigurationSubscription = persistenceConfigurationObservable?.Subscribe(QueueConfigurationInitialization);
        }

        /// <inheritdoc/>
        public event Action<Exception> ExceptionThrown
        {
            add
            {
                lock (_exceptionThrownLock) _exceptionThrown += value;
            }
            remove
            {
                lock (_exceptionThrownLock) _exceptionThrown -= value;
            }
        }

        /// <inheritdoc/>
        ILifetimeService? IPersistenceBase.ApplicationLifetime => _applicationLifetime;

        /// <inheritdoc/>
        PersistenceConfiguration? IPersistenceBase.Configuration => _persistenceConfiguration;

        /// <inheritdoc/>
        public IDicomImportPersistenceService? DicomImport => _dicomImport;

        /// <inheritdoc/>
        public Task Initialization
        {
            get
            {
                lock (_configurationSynchronization) return _initialization;
            }
        }

        /// <inheritdoc/>
        public IInstanceRepository? Instance => _instance;

        /// <inheritdoc/>
        public IImportedSeriesRepository? ImportedSeries => _importedSeries;

        /// <inheritdoc/>
        public IImagingSessionPersistenceService? ImagingSession => _imagingSession;

        /// <inheritdoc/>
        public IPersistenceIntegrityService? Integrity => _integrity;

        /// <inheritdoc/>
        ILogger? IPersistenceBase.Logger => _logger;

        /// <inheritdoc/>
        public IMeasurementRepository? Measurement => _measurement;
        public IReviewRepository? Review => _review;

        /// <inheritdoc/>
        public IRepositoryLocationRepository? RepositoryLocation => _repositoryLocation;

        /// <inheritdoc/>
        public IPersistenceOperationState OperationState => _operationState;

        public ISeriesRepository? Series => _series;

        /// <inheritdoc/>
        public IStudyRepository? Study => _study;

        /// <inheritdoc/>
        public IStudyCatalogRepository? StudyCatalog => _studyCatalog;

        /// <inheritdoc/>
        public IUnrealObjectRepository? UnrealObject => _unrealObject;

        /// <inheritdoc/>
        public IUserRepository? User => _user;

        /// <inheritdoc/>
        private PersistenceDbContext CreateTrackedDbContext(IDbContextFactory<PersistenceDbContext> factory)
        {
            // Register before constructing the context so concurrent observers never see a gap.
            var lease = _operationState.BeginOperation();
            try
            {
                var context = factory.CreateDbContext();
                try
                {
                    context.AttachOperationLease(lease);
                    return context;
                }
                catch
                {
                    context.Dispose();
                    throw;
                }
            }
            catch
            {
                lease.Dispose();
                throw;
            }
        }

        PersistenceDbContext IPersistenceBase.CreateDbContext()
        {
            var dbContextFactory = _dbContextFactory ?? throw new InvalidOperationException("Persistence has not been configured.");
            return CreateTrackedDbContext(dbContextFactory);
        }

        /// <inheritdoc/>
        async Task IPersistenceBase.InitializeDatabaseAsync(CancellationToken cancellationToken)
        {
            await _initializationSemaphore.WaitAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                var dbContextFactory = _dbContextFactory ?? throw new InvalidOperationException("Persistence has not been configured.");
                await using var context = CreateTrackedDbContext(dbContextFactory);

                if (!context.Database.IsRelational())
                {
                    // Relational migration APIs are unavailable for the EF Core
                    // in-memory provider used by integration tests.
                    await context.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);
                    return;
                }

                var pendingMigrations = await context.Database.GetPendingMigrationsAsync(cancellationToken).ConfigureAwait(false);
                if (pendingMigrations.Any()) await context.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);

                // A successful server connection alone does not prove that the MOPR
                // schema exists. At least one applied migration is required before
                // repository contracts may access application tables.
                var appliedMigrations = await context.Database.GetAppliedMigrationsAsync(cancellationToken).ConfigureAwait(false);
                if (!appliedMigrations.Any()) throw new InvalidOperationException("Persistence initialization completed without an applied database migration.");
            }
            finally
            {
                _initializationSemaphore.Release();
            }
        }

        /// <inheritdoc/>
        async Task IPersistenceBase.ExecuteAsync(string operation, Func<CancellationToken, Task> action, CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operation);
            ArgumentNullException.ThrowIfNull(action);

            try
            {
                await action(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (DbUpdateConcurrencyException)
            {
                throw;
            }
            catch (Exception exception)
            {
                ((IPersistenceBase)this).ReportExceptionOnce(exception, operation);
                throw;
            }
        }

        /// <inheritdoc/>
        async Task<T> IPersistenceBase.ExecuteAsync<T>(string operation, Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operation);
            ArgumentNullException.ThrowIfNull(action);

            try
            {
                return await action(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (DbUpdateConcurrencyException)
            {
                throw;
            }
            catch (Exception exception)
            {
                ((IPersistenceBase)this).ReportExceptionOnce(exception, operation);
                throw;
            }
        }

        /// <inheritdoc/>
        void IPersistenceBase.ReportExceptionOnce(Exception exception, string operation)
        {
            ArgumentNullException.ThrowIfNull(exception);
            ArgumentException.ThrowIfNullOrWhiteSpace(operation);

            lock (exception.Data)
            {
                if (exception.Data.Contains(PersistenceReportedKey)) return;
                exception.Data[PersistenceReportedKey] = true;
                exception.Data[PersistenceOperationKey] = operation;
            }

            ((IPersistenceBase)this).OnExceptionThrown(exception);
        }

        /// <inheritdoc/>
        void IPersistenceBase.OnExceptionThrown(Exception exception)
        {
            _logger?.LogError(exception, "Exception thrown in {AssemblyName}", Assembly.GetCallingAssembly().GetName().Name);

            Action<Exception>? handlers;
            lock (_exceptionThrownLock) handlers = _exceptionThrown;

            if (handlers is null) return;

            // Subscriber exceptions are isolated so every registered diagnostics
            // consumer receives the original Persistence exception.
            foreach (var handler in handlers.GetInvocationList().Cast<Action<Exception>>())
            {
                try
                {
                    handler(exception);
                }
                catch (Exception callbackException)
                {
                    _logger?.LogError(callbackException, "Exception thrown by ExceptionThrown event handler.");
                }
            }
        }

        /// <inheritdoc/>
        async Task<PersistenceConnectionTestResult> IPersistenceBase.TestConnectionAsync(CancellationToken cancellationToken)
        {
            try
            {
                var dbContextFactory = _dbContextFactory ?? throw new InvalidOperationException("Persistence has not been configured.");
                await using var context = CreateTrackedDbContext(dbContextFactory);
                var isSuccessful = await context.Database.CanConnectAsync(cancellationToken).ConfigureAwait(false);
                return CreateConnectionTestResult(isSuccessful);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                ((IPersistenceBase)this).OnExceptionThrown(exception);
                return CreateConnectionTestFailure(exception);
            }
        }

        /// <inheritdoc/>
        public async Task<PersistenceConnectionTestResult> TestConnectionAsync(PersistenceConfiguration configuration, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(configuration);
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(configuration.ConnectionString))
            {
                return new PersistenceConnectionTestResult
                {
                    IsSuccessful = false,
                    Message = "The connection string must not be empty."
                };
            }

            try
            {
                if (configuration.Mode == PersistenceMode.InMemory) return await TestConnectionCoreAsync(configuration, ensureCreated: true, cancellationToken).ConfigureAwait(false);

                var targetDatabaseResult = await TestConnectionCoreAsync(configuration, ensureCreated: false, cancellationToken).ConfigureAwait(false);
                if (targetDatabaseResult.IsSuccessful) return targetDatabaseResult;

                // A missing target database is valid during first-time setup. The
                // master connection confirms that the configured SQL Server or
                // LocalDB instance and authentication method are available without
                // creating persistent application data during validation.
                var serverConfiguration = CreateServerConnectionTestConfiguration(configuration);
                return await TestConnectionCoreAsync(serverConfiguration, ensureCreated: false, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                ((IPersistenceBase)this).OnExceptionThrown(exception);
                return CreateConnectionTestFailure(exception);
            }
        }

        private static void ConfigureDatabase(DbContextOptionsBuilder options, PersistenceConfiguration configuration)
        {
            switch (configuration.Mode)
            {
                case PersistenceMode.InMemory:
                    // The connection string is the logical database name for
                    // isolated test databases using the in-memory provider.
                    options.UseInMemoryDatabase(configuration.ConnectionString);
                    break;

                case PersistenceMode.SqlServer:
                default:
                    options.UseSqlServer(configuration.ConnectionString);
                    break;
            }
        }

        private static PersistenceConnectionTestResult CreateConnectionTestFailure(Exception exception) => new()
        {
            IsSuccessful = false,
            Message = exception.Message,
            Exception = exception
        };

        private static PersistenceConnectionTestResult CreateConnectionTestResult(bool isSuccessful) => new()
        {
            IsSuccessful = isSuccessful,
            Message = isSuccessful ? "Connection successful." : "Connection failed."
        };

        private static PersistenceConfiguration CreateServerConnectionTestConfiguration(PersistenceConfiguration configuration)
        {
            var connectionStringBuilder = new SqlConnectionStringBuilder(configuration.ConnectionString)
            {
                InitialCatalog = "master"
            };

            return new PersistenceConfiguration
            {
                ConnectionString = connectionStringBuilder.ConnectionString,
                Mode = PersistenceMode.SqlServer
            };
        }

        private async Task<PersistenceConnectionTestResult> TestConnectionCoreAsync(PersistenceConfiguration configuration, bool ensureCreated, CancellationToken cancellationToken)
        {
            var services = new ServiceCollection();
            services.AddDbContextFactory<PersistenceDbContext>(options => ConfigureDatabase(options, configuration));

            using var serviceProvider = services.BuildServiceProvider();
            var dbContextFactory = serviceProvider.GetRequiredService<IDbContextFactory<PersistenceDbContext>>();
            await using var context = CreateTrackedDbContext(dbContextFactory);

            if (ensureCreated) await context.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);

            var isSuccessful = await context.Database.CanConnectAsync(cancellationToken).ConfigureAwait(false);
            return CreateConnectionTestResult(isSuccessful);
        }

        private async Task ApplyConfigurationAfterAsync(Task previousInitialization, PersistenceConfiguration configuration, CancellationToken cancellationToken)
        {
            try
            {
                // Configuration changes are applied in publication order. Waiting
                // also prevents disposal while the earlier provider is still used.
                try
                {
                    await previousInitialization.ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }
                catch
                {
                    // A failed earlier configuration must not permanently prevent
                    // a later valid configuration from restoring Persistence.
                }

                cancellationToken.ThrowIfCancellationRequested();

                if (string.IsNullOrWhiteSpace(configuration.ConnectionString) || IsCurrentConfiguration(configuration)) return;

                RebuildDbContextFactory(configuration);

                // A configuration becomes current only after its database schema
                // has been initialized successfully. Failed or canceled migrations
                // must remain retryable with the same configuration.
                await ((IPersistenceBase)this).InitializeDatabaseAsync(cancellationToken).ConfigureAwait(false);
                _persistenceConfiguration = configuration;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                ((IPersistenceBase)this).OnExceptionThrown(exception);
                throw;
            }
        }

        private void DisposePersistenceInfrastructure()
        {
            try
            {
                _persistenceConfigurationSubscription?.Dispose();
            }
            catch (ObjectDisposedException)
            {
                // Concurrent shutdown may already have disposed the subscription.
            }

            try
            {
                _serviceProvider?.Dispose();
            }
            catch (ObjectDisposedException)
            {
                // Provider disposal is idempotent from the application perspective.
            }
        }

        private bool IsCurrentConfiguration(PersistenceConfiguration configuration)
        {
            var currentConfiguration = _persistenceConfiguration;
            return currentConfiguration is not null
                && currentConfiguration.Mode == configuration.Mode
                && string.Equals(currentConfiguration.ConnectionString, configuration.ConnectionString, StringComparison.Ordinal);
        }

        private void QueueConfigurationInitialization(PersistenceConfiguration configuration)
        {
            lock (_configurationSynchronization) _initialization = ApplyConfigurationAfterAsync(_initialization, configuration, _applicationLifetime.ApplicationStopping);
        }

        private void RebuildDbContextFactory(PersistenceConfiguration configuration)
        {
            var services = new ServiceCollection();
            services.AddDbContextFactory<PersistenceDbContext>(options => ConfigureDatabase(options, configuration));

            var previousServiceProvider = _serviceProvider;
            var newServiceProvider = services.BuildServiceProvider();

            try
            {
                var newDbContextFactory = newServiceProvider.GetRequiredService<IDbContextFactory<PersistenceDbContext>>();
                _serviceProvider = newServiceProvider;
                _dbContextFactory = newDbContextFactory;
            }
            catch
            {
                newServiceProvider.Dispose();
                throw;
            }

            previousServiceProvider?.Dispose();
        }
    }
}