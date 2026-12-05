using MarcusRunge.Mopr.Workbench.Contracts.Application.Lifetime.Services;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Repository.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Review.Contracts;
using Microsoft.Extensions.Logging;
using System.Reflection;

namespace MarcusRunge.Mopr.Workbench.Services.Review.Bases
{
    internal abstract class ReviewBase(ILogger? logger, IApplication application, ILifetimeService? lifetimeService, IPersistence persistence, IRepository repository) : IReviewBase, IReview
    {
        protected IReviewService? _reviewService;
        protected IReviewWorkspaceService? _reviewWorkspaceService;
        private readonly Lock _exceptionThrownLock = new();
        private Action<Exception>? _exceptionThrown;

        public event Action<Exception> ExceptionThrown
        {
            add { lock (_exceptionThrownLock) _exceptionThrown += value; }
            remove { lock (_exceptionThrownLock) _exceptionThrown -= value; }
        }

        IApplication IReviewBase.Application => application;
        ILifetimeService? IReviewBase.LifetimeService => lifetimeService;
        ILogger? IReviewBase.Logger => logger;
        IPersistence IReviewBase.Persistence => persistence;
        IRepository IReviewBase.Repository => repository;
        public IReviewService? ReviewService => _reviewService;
        public IReviewWorkspaceService? WorkspaceService => _reviewWorkspaceService;

        void IReviewBase.OnExceptionThrown(Exception exception)
        {
            logger?.LogError(exception, "Exception thrown in {AssemblyName}", Assembly.GetCallingAssembly().GetName().Name);
            Action<Exception>? handlers;
            lock (_exceptionThrownLock) handlers = _exceptionThrown;
            if (handlers is null) return;
            foreach (Action<Exception> handler in handlers.GetInvocationList().Cast<Action<Exception>>())
            {
                try { handler(exception); }
                catch (Exception callbackException) { logger?.LogError(callbackException, "Exception thrown by ExceptionThrown event handler."); }
            }
        }
    }
}