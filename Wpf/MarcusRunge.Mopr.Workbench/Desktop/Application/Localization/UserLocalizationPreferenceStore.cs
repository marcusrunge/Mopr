using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;
using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MarcusRunge.Mopr.Workbench.Application.Localization;

internal sealed class UserLocalizationPreferenceStore(IUserLocalizationPreferencePathProvider pathProvider) : IUserLocalizationPreferenceStore
{
    private const long MaximumPreferenceFileLength = 65_536;
    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNameCaseInsensitive = true, WriteIndented = true };
    private readonly IUserLocalizationPreferencePathProvider _pathProvider = pathProvider ?? throw new ArgumentNullException(nameof(pathProvider));

    public async Task<string?> LoadCultureNameAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!File.Exists(_pathProvider.PreferenceFilePath)) return null;
        var fileInfo = new FileInfo(_pathProvider.PreferenceFilePath);
        if (fileInfo.Length > MaximumPreferenceFileLength) throw new InvalidDataException("The MOPR user-preference file exceeds the supported size.");
        await using var stream = new FileStream(_pathProvider.PreferenceFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var preferences = await JsonSerializer.DeserializeAsync<UserPreferences>(stream, SerializerOptions, cancellationToken).ConfigureAwait(false) ?? throw new InvalidDataException("The MOPR user-preference file is empty.");
        if (preferences.Version != UserPreferences.CurrentVersion) throw new InvalidDataException($"The MOPR user-preference version '{preferences.Version}' is not supported.");
        return preferences.CultureName;
    }

    public async Task SaveCultureNameAsync(string cultureName, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cultureName);
        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(_pathProvider.PreferenceDirectoryPath);
        var temporaryPath = Path.Combine(_pathProvider.PreferenceDirectoryPath, $".{Path.GetFileName(_pathProvider.PreferenceFilePath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(stream, new UserPreferences { CultureName = cultureName }, SerializerOptions, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
            File.Move(temporaryPath, _pathProvider.PreferenceFilePath, true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }
}
