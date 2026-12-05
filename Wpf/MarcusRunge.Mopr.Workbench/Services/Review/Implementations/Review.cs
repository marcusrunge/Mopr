using MarcusRunge.Base;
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
            _reviewService = Implementations.ReviewService.Create(this, CreationLifetime.Scoped);
            _reviewWorkspaceService = ReviewWorkspaceService.Create(this, CreationLifetime.Scoped);
        }
    }
}