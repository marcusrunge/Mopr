using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Test.Views;

/// <summary>
/// Protects the declarative localization migration against accidental static resource regressions.
/// </summary>
public sealed class DynamicResourceMigrationTests
{
    [Fact]
    public void ModuleViews_UseDynamicResourcesForDirectTextBindings()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !Directory.Exists(Path.Combine(root.FullName, "Modules", "Imaging", "Views"))) root = root.Parent;
        Assert.NotNull(root);
        var views = Directory.GetFiles(Path.Combine(root!.FullName, "Modules"), "*.xaml", SearchOption.AllDirectories);
        var staticResources = new Regex(@"\{x:Static\s+properties:Resources\.(\w+)\}", RegexOptions.CultureInvariant);
        var allowedFormatKeys = new[] { "SystemCheck_ScannedItemsFormat", "SystemCheck_DurationFormat" };
        var violations = views.SelectMany(path => staticResources.Matches(File.ReadAllText(path)).Cast<Match>()
            .Where(match => !allowedFormatKeys.Contains(match.Groups[1].Value, StringComparer.Ordinal))
            .Select(match => $"{path}: {match.Value}")).ToArray();
        Assert.Empty(violations);
    }
}
