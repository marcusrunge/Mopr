using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace MarcusRunge.Mopr.Workbench.Diagnostics
{
    internal sealed record PersistenceConsistencyIncident(string Key, string Operation, DateTime FirstDetectedAtUtc, DateTime LastDetectedAtUtc, int OccurrenceCount);

    internal sealed class PersistenceConsistencyIncidentJournal
    {
        internal const string IncidentKey = "Persistence.TransactionRollbackFailed";
        private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.General) { WriteIndented = true };
        private readonly object _sync = new();
        private readonly string _filePath;

        internal PersistenceConsistencyIncidentJournal(string filePath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
            _filePath = filePath;
        }

        internal static PersistenceConsistencyIncidentJournal CreateDefault()
        {
            string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MarcusRunge", "MOPR", "MIRAS");
            return new PersistenceConsistencyIncidentJournal(Path.Combine(directory, "persistence-incidents.json"));
        }

        internal IReadOnlyList<PersistenceConsistencyIncident> LoadPending()
        {
            lock (_sync)
            {
                if (!File.Exists(_filePath)) return [];
                string json = File.ReadAllText(_filePath);
                return JsonSerializer.Deserialize<List<PersistenceConsistencyIncident>>(json, SerializerOptions) ?? [];
            }
        }

        internal PersistenceConsistencyIncident RecordConsistencyUncertain(string operation, DateTime detectedAtUtc)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operation);
            DateTime normalizedDetectedAtUtc = detectedAtUtc.Kind == DateTimeKind.Utc ? detectedAtUtc : detectedAtUtc.ToUniversalTime();

            lock (_sync)
            {
                List<PersistenceConsistencyIncident> incidents = [.. LoadPendingUnsafe()];
                int index = incidents.FindIndex(value => value.Key == IncidentKey);
                PersistenceConsistencyIncident incident = index >= 0
                    ? incidents[index] with { LastDetectedAtUtc = normalizedDetectedAtUtc, OccurrenceCount = incidents[index].OccurrenceCount + 1 }
                    : new PersistenceConsistencyIncident(IncidentKey, operation, normalizedDetectedAtUtc, normalizedDetectedAtUtc, 1);
                if (index >= 0) incidents[index] = incident; else incidents.Add(incident);
                SaveAtomically(incidents);
                return incident;
            }
        }

        internal void Resolve(string key)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            lock (_sync)
            {
                List<PersistenceConsistencyIncident> incidents = [.. LoadPendingUnsafe()];
                if (incidents.RemoveAll(value => value.Key == key) == 0) return;
                SaveAtomically(incidents);
            }
        }

        private IReadOnlyList<PersistenceConsistencyIncident> LoadPendingUnsafe()
        {
            if (!File.Exists(_filePath)) return [];
            string json = File.ReadAllText(_filePath);
            return JsonSerializer.Deserialize<List<PersistenceConsistencyIncident>>(json, SerializerOptions) ?? [];
        }

        private void SaveAtomically(IReadOnlyList<PersistenceConsistencyIncident> incidents)
        {
            string? directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
            string temporaryPath = $"{_filePath}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllText(temporaryPath, JsonSerializer.Serialize(incidents, SerializerOptions));
                File.Move(temporaryPath, _filePath, true);
            }
            finally
            {
                if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
            }
        }
    }
}
