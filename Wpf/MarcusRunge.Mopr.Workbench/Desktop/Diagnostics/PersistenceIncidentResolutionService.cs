using MarcusRunge.Mopr.Workbench.Services.Miras.Enums;
using MarcusRunge.Mopr.Workbench.Services.Miras.Models;
using System;
using System.Linq;

namespace MarcusRunge.Mopr.Workbench.Diagnostics
{
    internal sealed record PersistenceIncidentResolutionResult(bool IncidentExisted, bool IntegrityVerified, bool Resolved);

    internal sealed class PersistenceIncidentResolutionService
    {
        private readonly PersistenceConsistencyIncidentJournal _journal;

        internal PersistenceIncidentResolutionService(PersistenceConsistencyIncidentJournal journal) => _journal = journal ?? throw new ArgumentNullException(nameof(journal));

        internal PersistenceIncidentResolutionResult ResolveAfterVerifiedIntegrity(MirasOperationResult result)
        {
            ArgumentNullException.ThrowIfNull(result);
            bool incidentExisted = _journal.LoadPending().Any(value => value.Key == PersistenceConsistencyIncidentJournal.IncidentKey);
            bool integrityVerified = result.Status == MirasOperationStatus.Completed && !result.HasIssues && !result.HasTechnicalErrors;
            if (!incidentExisted || !integrityVerified) return new PersistenceIncidentResolutionResult(incidentExisted, integrityVerified, false);
            _journal.Resolve(PersistenceConsistencyIncidentJournal.IncidentKey);
            bool resolved = !_journal.LoadPending().Any(value => value.Key == PersistenceConsistencyIncidentJournal.IncidentKey);
            return new PersistenceIncidentResolutionResult(true, true, resolved);
        }
    }
}
