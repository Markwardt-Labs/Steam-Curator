namespace Markwardt.SteamCurator;

/// <summary>What is read of a game for it to be described, which is kept so that it is not read again.</summary>
internal sealed record GameDossier
{
    /// <summary>Gets the game as the store lists it.</summary>
    public required StoreGame Game { get; init; }

    /// <summary>Gets the store's short description.</summary>
    public string Summary { get; init; } = string.Empty;

    /// <summary>Gets the start of the store's long description.</summary>
    public string About { get; init; } = string.Empty;

    /// <summary>Gets the developer's own note on the game's mature content.</summary>
    public string ContentNote { get; init; } = string.Empty;

    /// <summary>Gets the names of the game's tags, the foremost first.</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>Gets the most helpful positive reviews, the one that says the most first.</summary>
    public IReadOnlyList<string> PositiveReviews { get; init; } = [];

    /// <summary>Gets the most helpful negative reviews, the one that says the most first.</summary>
    public IReadOnlyList<string> NegativeReviews { get; init; } = [];

    /// <summary>Gets when this was read.</summary>
    public DateTimeOffset Read { get; init; }

    /// <summary>Gets whether nothing is missing from it.</summary>
    [JsonIgnore]
    public bool IsWhole => Game is { Name: not null } && Summary is not null && About is not null && ContentNote is not null && Tags is not null
        && PositiveReviews is not null && NegativeReviews is not null;
}
