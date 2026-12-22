namespace Markwardt.SteamCurator;

/// <summary>The AI would not give what was asked for.</summary>
/// <param name="message">A message fit to show the user.</param>
/// <param name="innerException">What it came of.</param>
internal sealed class AiRefusedException(string message, Exception? innerException = null) : Exception(message, innerException);
