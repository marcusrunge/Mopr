using MarcusRunge.Mopr.Workbench.Contracts.Application.Lifetime.Services;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Repository.Contracts;
using Microsoft.Extensions.Logging;

namespace MarcusRunge.Mopr.Workbench.Services.Review.Contracts
{
    /// <summary>
    /// Internal base contract for exposing services to internal consumers.
    /// </summary>
    internal interface IReviewBase
    {
        /// <summary>
        /// Gets the IServiceI instance used for internal assembly operations.
        /// </summary>
        IServiceI? ServiceI { get; }

        /// <summary>
        /// Gets the IApplication instance used for application-level operations within the module.
        /// </summary>
        internal IApplication Application { get; }

        /// <summary>
        /// Gets the ILifetimeService instance used for lifetime management within the module.
        /// </summary>
        internal ILifetimeService? LifetimeService { get; }

        /// <summary>
        /// Gets the ILogger instance used for logging within the module.
        /// </summary>
        internal ILogger? Logger { get; }

        /// <summary>
        /// Gets the IPersistence instance used for persistence operations within the module.
        /// </summary>
        internal IPersistence Persistence { get; }

        /// <summary>
        /// Gets the IRepository instance used for repository operations within the module.
        /// </summary>
        internal IRepository Repository { get; }

        /// <summary>
        /// Called when [exception thrown].
        /// </summary>
        /// <param name="exception">The exception.</param>
        internal void OnExceptionThrown(Exception exception);
    }
}