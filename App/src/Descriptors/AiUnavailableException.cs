namespace Markwardt.SteamCurator;

/// <summary>The AI cannot be used for now, such as when it is not installed, not signed in or at its subscription's limit.</summary>
/// <param name="message">A message fit to show the user.</param>
/// <param name="until">When the subscription's limit is over, or null if that is not what stops it or is not known.</param>
/// <param name="innerException">What it came of.</param>
internal sealed class AiUnavailableException(string message, DateTimeOffset? until = null, Exception? innerException = null) : Exception(message, innerException)
{
    /// <summary>Gets when the subscription's limit is over, or null.</summary>
    public DateTimeOffset? Until => until;
}
