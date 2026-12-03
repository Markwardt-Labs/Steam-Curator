namespace Markwardt.SteamCurator;

/// <summary>An account's license for a package of Steam applications.</summary>
internal sealed record PackageLicense
{
    /// <summary>Gets the package.</summary>
    public required uint PackageId { get; init; }

    /// <summary>Gets the account that bought the license, which differs from the holder when it is shared.</summary>
    public required uint OwnerAccountId { get; init; }

    /// <summary>Gets the state of the license.</summary>
    public ELicenseFlags Flags { get; init; }

    /// <summary>Gets the token needed to read about the package, or zero if none is.</summary>
    public ulong AccessToken { get; init; }
}
