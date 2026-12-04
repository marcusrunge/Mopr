using MarcusRunge.Mopr.Workbench.Contracts.Application.Lifetime.Services;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Repository.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Review.Bases;
using Microsoft.Extensions.Logging;

namespace MarcusRunge.Mopr.Workbench.Services.Review.Implementations
{
    // Concrete internal module implementation that wires up services for this module instance.
    internal class Review : ReviewBase
    {
        internal Review(ILogger? logger, IApplication application, ILifetimeService? lifetimeService, IPersistence persistence, IRepository repository) : base(logger, application, lifetimeService, persistence, repository)
        {
            // What happens here:
            // - The assembly constructor performs "composition" for this module instance by creating and assigning
            //   the concrete service implementations to the protected backing fields defined in the base class.

            // Service creation pattern:
            // - Each service is created via its static Create(...) factory.
            // - The current assembly instance ('this') is passed as the base/context argument so the service can:
            //   - access assembly-provided dependencies,
            //   - register itself with module state,
            //   - or use the assembly as an initialization context.

            // Ordering / intention:
            // - Services are created in a defined order (A, then B, then I).
            // - This can be important if later services assume earlier services exist or if initialization
            //   side-effects are expected in that sequence.

            // Resulting state:
            // - After the constructor finishes, the assembly's ServiceA/ServiceB/ServiceI accessors
            //   (exposed by the base class / interfaces) return these created instances.
            // - The assembly is therefore "ready for use" regarding these service references.

            _serviceA = Implementations.ServiceA.Create(this);
            _serviceB = Implementations.ServiceB.Create(this);
            _serviceI = Implementations.ServiceI.Create(this);
        }
    }
}