using System.Runtime.CompilerServices;

namespace MarcusRunge.Mopr.Workbench.Research.Benchmark;

public static class StabilityRetentionDiagnostics
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static WeakReference<T> CreateWeakReference<T>(Func<T> allocate) where T : class
    {
        ArgumentNullException.ThrowIfNull(allocate);
        T target = allocate() ?? throw new InvalidOperationException("Retention diagnostic allocation returned null.");
        return new WeakReference<T>(target);
    }

    public static bool IsCollectedAfterForcedDiagnosticGc<T>(WeakReference<T> reference) where T : class
    {
        ArgumentNullException.ThrowIfNull(reference);
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
        return !reference.TryGetTarget(out _);
    }
}
