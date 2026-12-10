using System.Threading;
using System.Threading.Tasks;

namespace MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;

/// <summary>
/// Loads and saves the culture preference of the current Windows user profile.
/// </summary>
public interface IUserLocalizationPreferenceStore
{
    Task<string?> LoadCultureNameAsync(CancellationToken cancellationToken);
    Task SaveCultureNameAsync(string cultureName, CancellationToken cancellationToken);
}
