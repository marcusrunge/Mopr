using MarcusRunge.Mopr.Workbench.Contracts.Application.Lifetime.Services;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Repository.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Review.Bases;
using Microsoft.Extensions.Logging;

namespace MarcusRunge.Mopr.Workbench.Services.Review.Implementations
{
    internal sealed class Review : ReviewBase
    {
        internal Review(ILogger? logger, IApplication application, ILifetimeService? lifetimeService, IPersistence persistence, IRepository repository) : base(logger, application, lifetimeService, persistence, repository)
        {
            var currentUserContext = application.IdentityService?.CurrentUserContext ?? throw new InvalidOperationException("The current-user context is not available for review operations.");
            var reviewStore = persistence.Review ?? throw new InvalidOperationException("The review persistence store is not available.");
            _reviewService = new ReviewService(currentUserContext, reviewStore);
        }
    }
}