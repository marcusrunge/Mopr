using MarcusRunge.Mopr.Workbench.Diagnostics;
using System;
using System.Collections.Generic;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Test
{
    public sealed class PersistenceIncidentStartupPolicyTests
    {
        [Fact]
        public void Evaluate_WhenNoIncidentExists_AllowsNormalMirasRouting()
        {
            PersistenceIncidentStartupDecision result = PersistenceIncidentStartupPolicy.Evaluate([]);
            Assert.False(result.RequiresMirasAction);
            Assert.Equal(0, result.IncidentCount);
            Assert.Null(result.FirstOperation);
        }

        [Fact]
        public void Evaluate_WhenPersistenceIncidentExists_RequiresMirasAction()
        {
            DateTime detectedAtUtc = new(2026, 12, 8, 15, 30, 0, DateTimeKind.Utc);
            IReadOnlyList<PersistenceConsistencyIncident> incidents = [new PersistenceConsistencyIncident(PersistenceConsistencyIncidentJournal.IncidentKey, "ImagingSession.Save", detectedAtUtc, detectedAtUtc, 1)];

            PersistenceIncidentStartupDecision result = PersistenceIncidentStartupPolicy.Evaluate(incidents);

            Assert.True(result.RequiresMirasAction);
            Assert.Equal(1, result.IncidentCount);
            Assert.Equal("ImagingSession.Save", result.FirstOperation);
        }

        [Fact]
        public void Evaluate_WhenUnrelatedIncidentExists_IgnoresIt()
        {
            DateTime detectedAtUtc = DateTime.UtcNow;
            IReadOnlyList<PersistenceConsistencyIncident> incidents = [new PersistenceConsistencyIncident("Other.Key", "Other.Operation", detectedAtUtc, detectedAtUtc, 1)];

            PersistenceIncidentStartupDecision result = PersistenceIncidentStartupPolicy.Evaluate(incidents);

            Assert.False(result.RequiresMirasAction);
        }

        [Fact]
        public void Evaluate_DoesNotMutateOrResolveIncident()
        {
            DateTime detectedAtUtc = DateTime.UtcNow;
            var incident = new PersistenceConsistencyIncident(PersistenceConsistencyIncidentJournal.IncidentKey, "DicomImport.Persist", detectedAtUtc, detectedAtUtc, 2);
            IReadOnlyList<PersistenceConsistencyIncident> incidents = [incident];

            PersistenceIncidentStartupPolicy.Evaluate(incidents);

            Assert.Same(incident, Assert.Single(incidents));
            Assert.Equal(2, incident.OccurrenceCount);
        }
    }
}
