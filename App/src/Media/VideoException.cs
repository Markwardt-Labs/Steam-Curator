namespace Markwardt.SteamCurator;

/// <summary>Videos cannot be played. The message is fit to show the user.</summary>
/// <param name="message">What is wrong and what would help.</param>
/// <param name="inner">The cause, if there is one.</param>
internal sealed class VideoException(string message, Exception? inner = null) : Exception(message, inner);
