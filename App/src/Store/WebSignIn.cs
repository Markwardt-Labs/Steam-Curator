namespace Markwardt.SteamCurator;

/// <summary>A short lived sign in to Steam's websites. It is only ever held in memory.</summary>
internal sealed record WebSignIn
{
    /// <summary>Gets the account's 64 bit Steam id.</summary>
    public required ulong SteamId { get; init; }

    /// <summary>Gets the access token. It is as sensitive as a password.</summary>
    public required string AccessToken { get; init; }

    /// <summary>Describes the sign in without revealing the token.</summary>
    /// <returns>The description.</returns>
    public override string ToString()
        => $"{nameof(WebSignIn)} {{ {nameof(SteamId)} = {SteamId} }}";
}
