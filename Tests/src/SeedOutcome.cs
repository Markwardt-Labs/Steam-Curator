namespace Markwardt.SteamCurator.Tests;

/// <summary>What became of the hidden games of a trial. A position is from 1, and 0 where the game was not listed.</summary>
internal sealed record SeedOutcome
{
    /// <summary>Gets the trial.</summary>
    public required SeedTrial Trial { get; init; }

    /// <summary>Gets where the target was before anything was described, by store tags and what goes with them.</summary>
    public required int TagPosition { get; init; }

    /// <summary>Gets whether the target was among the games that get described.</summary>
    public required bool IsDescribed { get; init; }

    /// <summary>Gets where the target was once the games were described.</summary>
    public required int Position { get; init; }

    /// <summary>Gets where the target would have been had the description cut been that of one of three groups sharing it.</summary>
    public required int SharedPosition { get; init; }

    /// <summary>Gets the gain the hidden liked games would then have had.</summary>
    public required double SharedGain { get; init; }

    /// <summary>Gets where the target was once more had been looked for from the best matches, or 0 where that was not done.</summary>
    public int WidenedPosition { get; init; }

    /// <summary>Gets how near the top the hidden games the user likes were before description, from 0 to 1.</summary>
    public required double TagGain { get; init; }

    /// <summary>Gets the same once described.</summary>
    public required double Gain { get; init; }

    /// <summary>Gets the same once looked further.</summary>
    public double WidenedGain { get; init; }

    /// <summary>Gets how often a hidden liked game listed is above a hidden unwanted one, or NaN without both.</summary>
    public required double Accuracy { get; init; }

    /// <summary>Gets how many games were listed before looking further.</summary>
    public required int Listed { get; init; }

    /// <summary>Gets how many more looking further listed.</summary>
    public int Added { get; init; }
}
