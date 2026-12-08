using MarcusRunge.Mopr.Workbench.Application.SingleInstance;
using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Test
{
    public sealed class SingleInstanceCoordinatorTests
    {
        [Fact]
        public async Task TryBecomePrimaryInstance_FirstCoordinator_ReturnsPrimaryInstance()
        {
            SingleInstanceOptions options = CreateOptions();
            await using SingleInstanceCoordinator coordinator = CreateCoordinator(options);
            Assert.Equal(SingleInstanceStartResult.PrimaryInstance, coordinator.TryBecomePrimaryInstance());
        }

        [Fact]
        public async Task TryBecomePrimaryInstance_SecondCoordinator_ReturnsSecondaryInstance()
        {
            SingleInstanceOptions options = CreateOptions();
            await using SingleInstanceCoordinator primary = CreateCoordinator(options);
            await using SingleInstanceCoordinator secondary = CreateCoordinator(options);
            Assert.Equal(SingleInstanceStartResult.PrimaryInstance, primary.TryBecomePrimaryInstance());
            Assert.Equal(SingleInstanceStartResult.SecondaryInstance, secondary.TryBecomePrimaryInstance());
        }

        [Fact]
        public async Task TryBecomePrimaryInstance_DifferentNames_DoNotBlockEachOther()
        {
            await using SingleInstanceCoordinator first = CreateCoordinator(CreateOptions());
            await using SingleInstanceCoordinator second = CreateCoordinator(CreateOptions());
            Assert.Equal(SingleInstanceStartResult.PrimaryInstance, first.TryBecomePrimaryInstance());
            Assert.Equal(SingleInstanceStartResult.PrimaryInstance, second.TryBecomePrimaryInstance());
        }

        [Fact]
        public async Task TryBecomePrimaryInstance_AbandonedMutex_IsRecovered()
        {
            SingleInstanceOptions options = CreateOptions();
            CreateAbandonedMutex(options.MutexName);
            await using SingleInstanceCoordinator coordinator = CreateCoordinator(options);
            Assert.Equal(SingleInstanceStartResult.PrimaryInstance, coordinator.TryBecomePrimaryInstance());
        }

        [Fact]
        public async Task TryBecomePrimaryInstance_RepeatedAttempt_ThrowsInvalidOperationException()
        {
            await using SingleInstanceCoordinator coordinator = CreateCoordinator(CreateOptions());
            Assert.Equal(SingleInstanceStartResult.PrimaryInstance, coordinator.TryBecomePrimaryInstance());
            Assert.Throws<InvalidOperationException>(() => coordinator.TryBecomePrimaryInstance());
        }

        [Fact]
        public async Task ForwardToPrimaryInstanceAsync_ArgumentsAreTransferred()
        {
            SingleInstanceOptions options = CreateOptions();
            var permission = new TestForegroundPermission();
            var received = new TaskCompletionSource<SingleInstanceRequest>(TaskCreationOptions.RunContinuationsAsynchronously);
            await using SingleInstanceCoordinator primary = CreateCoordinator(options);
            await using SingleInstanceCoordinator secondary = CreateCoordinator(options, permission);
            Assert.Equal(SingleInstanceStartResult.PrimaryInstance, primary.TryBecomePrimaryInstance());
            primary.StartListening((request, _) => { received.TrySetResult(request); return Task.CompletedTask; });
            Assert.Equal(SingleInstanceStartResult.SecondaryInstance, secondary.TryBecomePrimaryInstance());
            string[] arguments = [@"C:\Dicom\Study 1", "--import"];
            await secondary.ForwardToPrimaryInstanceAsync(arguments, Xunit.TestContext.Current.CancellationToken);
            SingleInstanceRequest request = await received.Task.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(arguments, request.Arguments);
            Assert.Equal(Environment.ProcessId, permission.AllowedProcessId);
        }

        [Fact]
        public async Task DisposeAsync_ReleasesPrimaryInstanceMarker()
        {
            SingleInstanceOptions options = CreateOptions();
            SingleInstanceCoordinator primary = CreateCoordinator(options);
            Assert.Equal(SingleInstanceStartResult.PrimaryInstance, primary.TryBecomePrimaryInstance());
            await primary.DisposeAsync();
            await using SingleInstanceCoordinator replacement = CreateCoordinator(options);
            Assert.Equal(SingleInstanceStartResult.PrimaryInstance, replacement.TryBecomePrimaryInstance());
        }

        [Fact]
        public async Task DisposeAsync_RepeatedCall_IsSafe()
        {
            SingleInstanceOptions options = CreateOptions();
            SingleInstanceCoordinator coordinator = CreateCoordinator(options);
            Assert.Equal(SingleInstanceStartResult.PrimaryInstance, coordinator.TryBecomePrimaryInstance());
            await coordinator.DisposeAsync();
            await coordinator.DisposeAsync();
            await using SingleInstanceCoordinator replacement = CreateCoordinator(options);
            Assert.Equal(SingleInstanceStartResult.PrimaryInstance, replacement.TryBecomePrimaryInstance());
        }

        [Fact]
        public async Task DisposeAsync_SecondaryCoordinator_DoesNotReleasePrimaryInstanceMarker()
        {
            SingleInstanceOptions options = CreateOptions();
            await using SingleInstanceCoordinator primary = CreateCoordinator(options);
            SingleInstanceCoordinator secondary = CreateCoordinator(options);
            Assert.Equal(SingleInstanceStartResult.PrimaryInstance, primary.TryBecomePrimaryInstance());
            Assert.Equal(SingleInstanceStartResult.SecondaryInstance, secondary.TryBecomePrimaryInstance());
            await secondary.DisposeAsync();
            await using SingleInstanceCoordinator third = CreateCoordinator(options);
            Assert.Equal(SingleInstanceStartResult.SecondaryInstance, third.TryBecomePrimaryInstance());
        }

        [Fact]
        public async Task DisposeAsync_StopsWaitingServerWithoutReportingCancellationAsError()
        {
            var diagnostics = new TestStartupDiagnostics();
            await using SingleInstanceCoordinator coordinator = CreateCoordinator(CreateOptions(), diagnostics: diagnostics);
            Assert.Equal(SingleInstanceStartResult.PrimaryInstance, coordinator.TryBecomePrimaryInstance());
            coordinator.StartListening((_, _) => Task.CompletedTask);
            await coordinator.DisposeAsync();
            Assert.DoesNotContain(diagnostics.Errors, entry => entry.Exception is OperationCanceledException);
        }

        private static SingleInstanceCoordinator CreateCoordinator(SingleInstanceOptions options, TestForegroundPermission? foregroundPermission = null, TestStartupDiagnostics? diagnostics = null) => new(options, diagnostics ?? new TestStartupDiagnostics(), foregroundPermission ?? new TestForegroundPermission());

        private static SingleInstanceOptions CreateOptions()
        {
            string identifier = Guid.NewGuid().ToString("N");
            return new SingleInstanceOptions { MutexName = $@"Local\MOPR.Workbench.Tests.{identifier}", PipeName = $"MOPR.Workbench.Tests.{identifier}", ClientConnectionTimeout = TimeSpan.FromSeconds(10) };
        }

        private static void CreateAbandonedMutex(string mutexName)
        {
            using var acquired = new ManualResetEventSlim(false);
            Exception? ownerException = null;
            var owner = new Thread(() =>
            {
                try
                {
                    using var mutex = new Mutex(false, mutexName);
                    mutex.WaitOne();
                    acquired.Set();
                    // Returning without ReleaseMutex simulates a terminated owner.
                }
                catch (Exception exception)
                {
                    ownerException = exception;
                    acquired.Set();
                }
            }) { IsBackground = true, Name = "MOPR abandoned mutex test owner" };
            owner.Start();
            acquired.Wait();
            owner.Join();
            if (ownerException is not null) throw new InvalidOperationException("The abandoned mutex test could not establish ownership.", ownerException);
        }

        private sealed class TestForegroundPermission : IForegroundPermission
        {
            public int? AllowedProcessId { get; private set; }
            public void AllowPrimaryInstance(int processId) => AllowedProcessId = processId;
        }
    }
}
