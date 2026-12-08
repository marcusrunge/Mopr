using MarcusRunge.Mopr.Workbench.Diagnostics;
using System;
using System.IO;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Test
{
    public sealed class PersistenceConsistencyIncidentJournalTests
    {
        [Fact]
        public void RecordConsistencyUncertain_WhenIncidentDoesNotExist_PersistsSanitizedIncident()
        {
            using var context = new JournalTestContext();
            DateTime detectedAtUtc = new(2026, 12, 8, 14, 30, 0, DateTimeKind.Utc);

            PersistenceConsistencyIncident incident = context.Journal.RecordConsistencyUncertain("ImagingSession.Save", detectedAtUtc);
            PersistenceConsistencyIncident reloaded = Assert.Single(context.Journal.LoadPending());

            Assert.Equal(PersistenceConsistencyIncidentJournal.IncidentKey, incident.Key);
            Assert.Equal("ImagingSession.Save", reloaded.Operation);
            Assert.Equal(detectedAtUtc, reloaded.FirstDetectedAtUtc);
            Assert.Equal(detectedAtUtc, reloaded.LastDetectedAtUtc);
            Assert.Equal(1, reloaded.OccurrenceCount);
            Assert.DoesNotContain("Exception", File.ReadAllText(context.FilePath), StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void RecordConsistencyUncertain_WhenIncidentAlreadyExists_DeduplicatesAndIncrementsCount()
        {
            using var context = new JournalTestContext();
            DateTime firstAtUtc = new(2026, 12, 8, 14, 30, 0, DateTimeKind.Utc);
            DateTime secondAtUtc = firstAtUtc.AddMinutes(5);
            context.Journal.RecordConsistencyUncertain("ImagingSession.Save", firstAtUtc);

            context.Journal.RecordConsistencyUncertain("DicomImport.Persist", secondAtUtc);
            PersistenceConsistencyIncident incident = Assert.Single(context.Journal.LoadPending());

            Assert.Equal("ImagingSession.Save", incident.Operation);
            Assert.Equal(firstAtUtc, incident.FirstDetectedAtUtc);
            Assert.Equal(secondAtUtc, incident.LastDetectedAtUtc);
            Assert.Equal(2, incident.OccurrenceCount);
        }

        [Fact]
        public void Resolve_WhenIncidentExists_RemovesOnlyMatchingIncident()
        {
            using var context = new JournalTestContext();
            context.Journal.RecordConsistencyUncertain("ImagingSession.Save", DateTime.UtcNow);

            context.Journal.Resolve(PersistenceConsistencyIncidentJournal.IncidentKey);

            Assert.Empty(context.Journal.LoadPending());
        }

        [Fact]
        public void LoadPending_WhenJournalDoesNotExist_ReturnsEmptyCollection()
        {
            using var context = new JournalTestContext();
            Assert.Empty(context.Journal.LoadPending());
        }

        private sealed class JournalTestContext : IDisposable
        {
            private readonly string _directory = Path.Combine(Path.GetTempPath(), $"mopr-p8c3-{Guid.NewGuid():N}");
            internal JournalTestContext() { FilePath = Path.Combine(_directory, "persistence-incidents.json"); Journal = new PersistenceConsistencyIncidentJournal(FilePath); }
            internal string FilePath { get; }
            internal PersistenceConsistencyIncidentJournal Journal { get; }
            public void Dispose() { if (Directory.Exists(_directory)) Directory.Delete(_directory, true); }
        }
    }
}
