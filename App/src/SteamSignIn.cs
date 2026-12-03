namespace Markwardt.SteamCurator;

/// <summary>What signing in to Steam with a session read.</summary>
internal sealed record SteamSignIn
{
    /// <summary>Gets the owned and shared games.</summary>
    public required IReadOnlyList<OwnedGame> Games { get; init; }

    /// <summary>Gets why the games may be incomplete, or null if they are not.</summary>
    public string? Problem { get; init; }

    /// <summary>Gets the sign in to Steam's websites, or null if Steam did not issue one.</summary>
    public WebSignIn? Web { get; init; }

    /// <summary>Gets the two letter code of the country Steam sees the account in.</summary>
    public string Country { get; init; } = "US";
}
