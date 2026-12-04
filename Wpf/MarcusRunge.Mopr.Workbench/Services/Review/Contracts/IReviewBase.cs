using MarcusRunge.Mopr.Workbench.Contracts.Application.Lifetime.Services;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Repository.Contracts;
using Microsoft.Extensions.Logging;

namespace MarcusRunge.Mopr.Workbench.Services.Review.Contracts
{
    internal interface IReviewBase
    {
        IApplication Application { get; }
        ILifetimeService? LifetimeService { get; }
        ILogger? Logger { get; }
        IPersistence Persistence { get; }
        IRepository Repository { get; }

        void OnExceptionThrown(Exception exception);
    }
}