namespace Markwardt.SteamCurator;

/// <summary>Which reviews are read by their verdict, numbered as the store numbers them.</summary>
internal enum ReviewKind
{
    /// <summary>Only those that recommend the game.</summary>
    Positive = 1,

    /// <summary>Only those that do not recommend the game.</summary>
    Negative = 2
}
