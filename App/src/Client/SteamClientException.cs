namespace Markwardt.SteamCurator;

/// <summary>Thrown when the Steam client on this computer cannot be asked for something, with a message fit to show the user.</summary>
internal sealed class SteamClientException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="SteamClientException"/> class.</summary>
    /// <param name="message">What went wrong, fit to show the user.</param>
    /// <param name="inner">The cause, if any.</param>
    public SteamClientException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}
