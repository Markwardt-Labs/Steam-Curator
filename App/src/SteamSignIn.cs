namespace Markwardt.SteamCurator;

/// <summary>The outcome of signing in with a password.</summary>
internal sealed record SteamSignIn
{
    /// <summary>Gets the session that can sign in again.</summary>
    public required SteamSession Session { get; init; }

    /// <summary>Gets the owned games, sorted by name.</summary>
    public required IReadOnlyList<OwnedGame> Games { get; init; }
}
