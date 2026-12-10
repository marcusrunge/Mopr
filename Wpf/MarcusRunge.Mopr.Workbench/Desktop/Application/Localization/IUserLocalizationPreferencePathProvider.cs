namespace MarcusRunge.Mopr.Workbench.Application.Localization;

internal interface IUserLocalizationPreferencePathProvider
{
    string PreferenceDirectoryPath { get; }
    string PreferenceFilePath { get; }
}
