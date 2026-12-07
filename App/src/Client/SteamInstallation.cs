namespace Markwardt.SteamCurator;

/// <summary>What Steam's files on this computer say.</summary>
internal sealed record SteamInstallation
{
    /// <summary>Gets whether a Steam installation was found.</summary>
    public bool IsFound { get; init; }

    /// <summary>Gets the installed games.</summary>
    public IReadOnlyDictionary<uint, InstalledGame> Games { get; init; } = new Dictionary<uint, InstalledGame>();

    /// <summary>Gets what the user has set for games, for those they have set anything for.</summary>
    public IReadOnlyDictionary<uint, SteamAppSettings> Settings { get; init; } = new Dictionary<uint, SteamAppSettings>();

    /// <summary>Tells whether another reading says the same.</summary>
    /// <param name="other">The other reading.</param>
    /// <returns>Whether nothing differs.</returns>
    public bool IsSameAs(SteamInstallation other)
        => IsFound == other.IsFound && Same(Games, other.Games) && Same(Settings, other.Settings);

    private bool Same<TValue>(IReadOnlyDictionary<uint, TValue> mine, IReadOnlyDictionary<uint, TValue> theirs)
        => mine.Count == theirs.Count && mine.All(x => theirs.TryGetValue(x.Key, out TValue? value) && EqualityComparer<TValue>.Default.Equals(x.Value, value));
}
