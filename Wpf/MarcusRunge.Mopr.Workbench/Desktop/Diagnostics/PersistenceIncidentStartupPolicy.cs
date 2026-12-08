using System;
using System.Collections.Generic;
using System.Linq;

namespace MarcusRunge.Mopr.Workbench.Diagnostics
{
    internal sealed record PersistenceIncidentStartupDecision(bool RequiresMirasAction, int IncidentCount, string? FirstOperation);

    internal static class PersistenceIncidentStartupPolicy
    {
        internal static PersistenceIncidentStartupDecision Evaluate(IReadOnlyList<PersistenceConsistencyIncident> incidents)
        {
            ArgumentNullException.ThrowIfNull(incidents);
            List<PersistenceConsistencyIncident> pending = [.. incidents.Where(value => value.Key == PersistenceConsistencyIncidentJournal.IncidentKey)];
            return new PersistenceIncidentStartupDecision(pending.Count > 0, pending.Count, pending.FirstOrDefault()?.Operation);
        }
    }
}
