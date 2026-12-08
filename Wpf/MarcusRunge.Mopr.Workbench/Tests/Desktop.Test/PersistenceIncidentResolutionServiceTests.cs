using MarcusRunge.Mopr.Workbench.Diagnostics;
using MarcusRunge.Mopr.Workbench.Services.Miras.Enums;
using MarcusRunge.Mopr.Workbench.Services.Miras.Models;
using System;
using System.IO;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Test
{
    public sealed class PersistenceIncidentResolutionServiceTests
    {
        [Fact]
        public void ResolveAfterVerifiedIntegrity_WhenCheckIsClean_RemovesIncident()
        {
            using var context = new ResolutionTestContext();
            context.RecordIncident();
            var result = new MirasOperationResult { Status = MirasOperationStatus.Completed };

            PersistenceIncidentResolutionResult resolution = context.Service.ResolveAfterVerifiedIntegrity(result);

            Assert.True(resolution.IncidentExisted);
            Assert.True(resolution.IntegrityVerified);
            Assert.True(resolution.Resolved);
            Assert.Empty(context.Journal.LoadPending());
        }

        [Theory]
        [InlineData(MirasOperationStatus.CompletedWithIssues)]
        [InlineData(MirasOperationStatus.Blocked)]
        [InlineData(MirasOperationStatus.Incomplete)]
        [InlineData(MirasOperationStatus.Failed)]
        public void ResolveAfterVerifiedIntegrity_WhenCheckIsNotCompleted_KeepsIncident(MirasOperationStatus status)
        {
            using var context = new ResolutionTestContext();
            context.RecordIncident();
            var result = new MirasOperationResult { Status = status };

            PersistenceIncidentResolutionResult resolution = context.Service.ResolveAfterVerifiedIntegrity(result);

            Assert.False(resolution.IntegrityVerified);
            Assert.False(resolution.Resolved);
            Assert.Single(context.Journal.LoadPending());
        }

        [Fact]
        public void ResolveAfterVerifiedIntegrity_WhenCompletedResultContainsIssue_KeepsIncident()
        {
            using var context = new ResolutionTestContext();
            context.RecordIncident();
            var result = new MirasOperationResult { Status = MirasOperationStatus.Completed };
            result.Issues.Add(new MirasIssue());

            PersistenceIncidentResolutionResult resolution = context.Service.ResolveAfterVerifiedIntegrity(result);

            Assert.False(resolution.IntegrityVerified);
            Assert.Single(context.Journal.LoadPending());
        }

        [Fact]
        public void ResolveAfterVerifiedIntegrity_WhenCompletedResultContainsTechnicalError_KeepsIncident()
        {
            using var context = new ResolutionTestContext();
            context.RecordIncident();
            var result = new MirasOperationResult { Status = MirasOperationStatus.Completed };
            result.TechnicalErrors.Add("Technical test error");

            PersistenceIncidentResolutionResult resolution = context.Service.ResolveAfterVerifiedIntegrity(result);

            Assert.False(resolution.IntegrityVerified);
            Assert.Single(context.Journal.LoadPending());
        }

        [Fact]
        public void ResolveAfterVerifiedIntegrity_WhenNoIncidentExists_DoesNothing()
        {
            using var context = new ResolutionTestContext();
            var result = new MirasOperationResult { Status = MirasOperationStatus.Completed };

            PersistenceIncidentResolutionResult resolution = context.Service.ResolveAfterVerifiedIntegrity(result);

            Assert.False(resolution.IncidentExisted);
            Assert.False(resolution.Resolved);
        }

        private sealed class ResolutionTestContext : IDisposable
        {
            private readonly string _directory = Path.Combine(Path.GetTempPath(), $"mopr-p8c3d-{Guid.NewGuid():N}");

            internal ResolutionTestContext()
            {
                string filePath = Path.Combine(_directory, "persistence-incidents.json");
                Journal = new PersistenceConsistencyIncidentJournal(filePath);
                Service = new PersistenceIncidentResolutionService(Journal);
            }

            internal PersistenceConsistencyIncidentJournal Journal { get; }
            internal PersistenceIncidentResolutionService Service { get; }
            internal void RecordIncident() => Journal.RecordConsistencyUncertain("ImagingSession.Save", DateTime.UtcNow);
            public void Dispose() { if (Directory.Exists(_directory)) Directory.Delete(_directory, true); }
        }
    }
}
