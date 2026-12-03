namespace Markwardt.SteamCurator;

/// <summary>A failed request to the Steam store, with a message that can be shown to the user.</summary>
/// <param name="message">The user facing message.</param>
/// <param name="inner">The underlying failure, if any.</param>
internal sealed class SteamStoreException(string message, Exception? inner = null) : Exception(message, inner);
