namespace Markwardt.SteamCurator;

/// <summary>What is needed to sign in again without a password.</summary>
internal sealed record SteamSession
{
    /// <summary>Gets the account name.</summary>
    public required string AccountName { get; init; }

    /// <summary>Gets the token Steam issued for signing in again. It is as sensitive as a password.</summary>
    public required string RefreshToken { get; init; }

    /// <summary>Describes the session without revealing the token.</summary>
    /// <returns>The description.</returns>
    public override string ToString()
        => $"{nameof(SteamSession)} {{ {nameof(AccountName)} = {AccountName} }}";
}
