using MarcusRunge.Mopr.Workbench.Contracts.Application.Lifetime.Services;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Repository.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Review.Contracts;
using Microsoft.Extensions.Logging;

namespace MarcusRunge.Mopr.Workbench.Services.Review
{
    /// <summary>
    /// Defines a factory contract for creating a clean architecture module instance.
    /// </summary>
    public interface IReviewFactory
    {
        /// <summary>
        /// Creates (or returns) a module instance.
        /// </summary>
        IReview Create();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ReviewFactory"/> class.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="application">The application.</param>
    /// <param name="lifetimeService">The lifetime service.</param>
    /// <param name="persistence">The persistence.</param>
    /// <param name="repository">The repository.</param>
    public class ReviewFactory(ILogger? logger, IApplication application, ILifetimeService lifetimeService, IPersistence persistence, IRepository repository) : IReviewFactory
    {
        // Stores the singleton-like module instance created by this factory (lazy-created).
        private static IReview? _moduleInstance;
        // Application reference for potential application-level operations; cannot be null.
        private readonly IApplication _application = application ?? throw new ArgumentNullException(nameof(application));
        // Lifetime service reference for potential lifetime operations; cannot be null.
        private readonly ILifetimeService? _lifetimeService = lifetimeService ?? throw new ArgumentNullException(nameof(lifetimeService));

        // Logger reference for potential logging; can be null if not provided.
        private readonly ILogger? _logger = logger;
        // Persistence service reference for potential persistence operations; cannot be null.
        private readonly IPersistence _persistence = persistence ?? throw new ArgumentNullException(nameof(persistence));
        // Repository service reference for potential repository operations; cannot be null.
        private readonly IRepository _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        /// <summary>
        /// Initializes a new instance of the <see cref="ReviewFactory"/> class.
        /// </summary>
        /// <param name="application">The application.</param>
        /// <param name="lifetimeService">The lifetime service.</param>
        /// <param name="persistence">The persistence.</param>
        /// <param name="repository">The repository.</param>
        public ReviewFactory(IApplication application, ILifetimeService lifetimeService, IPersistence persistence, IRepository repository) : this(logger: null, application, lifetimeService, persistence, repository)
        {
        }

        /// <inheritdoc/>
        public IReview Create() =>
            /* What happens here:
               - Lazy initialization of the instance.
               - If _moduleInstance is null, a new Implementations.MarcusRunge.Mopr.Workbench.Services.Review is created and cached.
               - If it is already set, the cached module instance is returned.

               Purpose/intent:
               - Ensures consumers get a single shared module instance per process/app-domain-like context,
                 created on first demand. */
            _moduleInstance ??= new Implementations.Review(_logger, _application, _lifetimeService, _persistence, _repository);
    }
}