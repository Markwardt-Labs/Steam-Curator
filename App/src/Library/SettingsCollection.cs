namespace Markwardt.SteamCurator;

/// <summary>Sets of settings the user can switch between: a Default one and those saved under names.</summary>
/// <typeparam name="TSettings">What a set holds.</typeparam>
internal sealed record SettingsCollection<TSettings>
{
    /// <summary>Gets the set named Default.</summary>
    public required TSettings Default { get; init; }

    /// <summary>Gets the name of the set selected when the app starts, or null for the Default one.</summary>
    public string? Start { get; init; }

    /// <summary>Gets the sets saved under names.</summary>
    public IReadOnlyList<(string Name, TSettings Settings)> Named { get; init; } = [];
}
