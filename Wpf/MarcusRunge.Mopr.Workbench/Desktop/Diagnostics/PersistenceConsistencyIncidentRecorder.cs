using System;

namespace MarcusRunge.Mopr.Workbench.Diagnostics
{
    internal sealed class PersistenceConsistencyIncidentRecorder
    {
        private readonly PersistenceConsistencyIncidentJournal _journal;
        private readonly Action<Exception> _reportJournalFailure;
        private readonly Func<DateTime> _utcNow;

        internal PersistenceConsistencyIncidentRecorder(PersistenceConsistencyIncidentJournal journal, Action<Exception> reportJournalFailure, Func<DateTime>? utcNow = null)
        {
            _journal = journal ?? throw new ArgumentNullException(nameof(journal));
            _reportJournalFailure = reportJournalFailure ?? throw new ArgumentNullException(nameof(reportJournalFailure));
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        internal void Record(PersistenceFailureClassification classification)
        {
            ArgumentNullException.ThrowIfNull(classification);
            if (classification.Severity != PersistenceFailureSeverity.ConsistencyUncertain) return;

            try
            {
                _journal.RecordConsistencyUncertain(classification.Operation, _utcNow());
            }
            catch (Exception exception)
            {
                // Journal failures must never recurse through the Persistence exception pipeline.
                _reportJournalFailure(exception);
            }
        }
    }
}
