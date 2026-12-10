using System;
using System.IO;

namespace MarcusRunge.Mopr.Workbench.Application.Localization;

internal sealed class UserLocalizationPreferencePathProvider : IUserLocalizationPreferencePathProvider
{
    public UserLocalizationPreferencePathProvider() : this(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)) { }

    internal UserLocalizationPreferencePathProvider(string localApplicationDataPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(localApplicationDataPath);
        PreferenceDirectoryPath = Path.Combine(localApplicationDataPath, "MarcusRunge", "MOPR");
        PreferenceFilePath = Path.Combine(PreferenceDirectoryPath, "UserPreferences.json");
    }

    public string PreferenceDirectoryPath { get; }
    public string PreferenceFilePath { get; }
}
