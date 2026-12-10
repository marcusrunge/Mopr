namespace MarcusRunge.Mopr.Workbench.Application.Localization;

internal sealed class UserPreferences
{
    internal const int CurrentVersion = 1;
    public string? CultureName { get; set; }
    public int Version { get; set; } = CurrentVersion;
}
