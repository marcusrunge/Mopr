namespace MarcusRunge.Mopr.Workbench.Services.Application.Models.SystemCheck;

/// <summary>Describes a display message without materializing a language-specific string.</summary>
public sealed record SystemCheckDisplayMessage(string? ResourceKey, IReadOnlyList<object> Arguments, string? LiteralText = null, bool IsMirasResource = false);
