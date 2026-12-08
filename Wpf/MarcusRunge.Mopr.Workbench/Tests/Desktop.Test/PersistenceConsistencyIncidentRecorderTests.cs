using MarcusRunge.Mopr.Workbench.Diagnostics;
using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Test
{
    public sealed class PersistenceConsistencyIncidentRecorderTests
    {
        [Fact]
        public void Record_WhenFailureIsNotConsistencyUncertain_DoesNotCreateJournal()
        {
            using var context = new RecorderTestContext();

            context.Recorder.Record(new PersistenceFailureClassification("Review.Update", PersistenceFailureSeverity.OperationFailure));
            context.Recorder.Record(new PersistenceFailureClassification("Study.Update", PersistenceFailureSeverity.InfrastructureFailure));

            Assert.False(File.Exists(context.FilePath));
            Assert.Empty(context.ReportedJournalFailures);
        }

        [Fact]
        public void Record_WhenConsistencyIsUncertain_CreatesDurableIncident()
        {
            using var context = new RecorderTestContext();

            context.Recorder.Record(new PersistenceFailureClassification("ImagingSession.Save", PersistenceFailureSeverity.ConsistencyUncertain));
            PersistenceConsistencyIncident incident = Assert.Single(context.Journal.LoadPending());

            Assert.Equal(PersistenceConsistencyIncidentJournal.IncidentKey, incident.Key);
            Assert.Equal("ImagingSession.Save", incident.Operation);
            Assert.Equal(context.UtcNow, incident.FirstDetectedAtUtc);
            Assert.Equal(1, incident.OccurrenceCount);
            Assert.Empty(context.ReportedJournalFailures);
        }

        [Fact]
        public void Record_WhenConsistencyFailureRepeats_DeduplicatesIncident()
        {
            using var context = new RecorderTestContext();
            var classification = new PersistenceFailureClassification("DicomImport.Persist", PersistenceFailureSeverity.ConsistencyUncertain);

            context.Recorder.Record(classification);
            context.Recorder.Record(classification);
            PersistenceConsistencyIncident incident = Assert.Single(context.Journal.LoadPending());

            Assert.Equal(2, incident.OccurrenceCount);
        }

        [Fact]
        public void Record_WhenJournalWriteFails_ReportsFailureWithoutThrowing()
        {
            using var context = new RecorderTestContext(useDirectoryAsFilePath: true);

            Exception? exception = Record.Exception(() => context.Recorder.Record(new PersistenceFailureClassification("ImagingSession.Save", PersistenceFailureSeverity.ConsistencyUncertain)));

            Assert.Null(exception);
            Assert.Single(context.ReportedJournalFailures);
        }

        private sealed class RecorderTestContext : IDisposable
        {
            private readonly string _directory = Path.Combine(Path.GetTempPath(), $"mopr-p8c3b-{Guid.NewGuid():N}");

            internal RecorderTestContext(bool useDirectoryAsFilePath = false)
            {
                Directory.CreateDirectory(_directory);
                FilePath = useDirectoryAsFilePath ? _directory : Path.Combine(_directory, "persistence-incidents.json");
                Journal = new PersistenceConsistencyIncidentJournal(FilePath);
                Recorder = new PersistenceConsistencyIncidentRecorder(Journal, ReportedJournalFailures.Add, () => UtcNow);
            }

            internal string FilePath { get; }
            internal PersistenceConsistencyIncidentJournal Journal { get; }
            internal PersistenceConsistencyIncidentRecorder Recorder { get; }
            internal DateTime UtcNow { get; } = new(2026, 12, 8, 15, 15, 0, DateTimeKind.Utc);
            internal List<Exception> ReportedJournalFailures { get; } = [];

            public void Dispose() { if (Directory.Exists(_directory)) Directory.Delete(_directory, true); }
        }
    }
}
