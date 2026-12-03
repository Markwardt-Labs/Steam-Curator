namespace Markwardt.SteamCurator;

/// <summary>A failure to load the library, with a message that can be shown to the user.</summary>
/// <param name="message">The user facing message.</param>
/// <param name="inner">The underlying failure, if any.</param>
/// <param name="isSessionRejected">Whether a saved session was refused and will not work again.</param>
internal sealed class SteamLibraryException(string message, Exception? inner = null, bool isSessionRejected = false) : Exception(message, inner)
{
    /// <summary>Gets whether a saved session was refused and will not work again.</summary>
    public bool IsSessionRejected => isSessionRejected;

    /// <summary>Creates an exception describing Steam's refusal to log on with a saved session.</summary>
    /// <param name="result">The result Steam returned.</param>
    /// <returns>The exception, marked as rejected only for results that retrying cannot change.</returns>
    public static SteamLibraryException FromSessionResult(EResult result)
        => result is EResult.InvalidPassword or EResult.Expired or EResult.AccessDenied or EResult.Revoked or EResult.InvalidSignature
            ? new("Your saved sign in is no longer valid. Sign in again.", isSessionRejected: true)
            : FromResult(result);

    /// <summary>Creates an exception describing a failed Steam result.</summary>
    /// <param name="result">The result Steam returned.</param>
    /// <param name="inner">The underlying failure, if any.</param>
    /// <returns>The exception.</returns>
    public static SteamLibraryException FromResult(EResult result, Exception? inner = null)
        => new(
            result switch
            {
                EResult.InvalidPassword => "Incorrect account name or password.",
                EResult.RateLimitExceeded or EResult.AccountLoginDeniedThrottle => "Too many sign in attempts. Wait a while before trying again.",
                EResult.TwoFactorCodeMismatch or EResult.InvalidLoginAuthCode => "The Steam Guard code was not accepted.",
                EResult.Expired or EResult.FileNotFound => "The sign in request expired or was denied. Try again.",
                EResult.AccessDenied => "Steam denied the sign in.",
                EResult.ServiceUnavailable or EResult.TryAnotherCM => "Steam is unavailable right now. Try again.",
                _ => $"Steam returned an error: {result}."
            },
            inner);
}
