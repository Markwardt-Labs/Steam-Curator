namespace Markwardt.SteamCurator;

/// <summary>The lowest and highest appraisal a game may have, either of which can be left open.</summary>
internal sealed record AppraisalRange
{
    /// <summary>Gets the lowest appraisal allowed, or null for no limit.</summary>
    public Appraisal? Minimum { get; init; }

    /// <summary>Gets the highest appraisal allowed, or null for no limit.</summary>
    public Appraisal? Maximum { get; init; }

    /// <summary>Gets whether every game passes.</summary>
    public bool IsEmpty => Minimum is null && Maximum is null;

    /// <summary>Tells whether a game with the given appraisal passes.</summary>
    /// <param name="appraisal">The game's appraisal, or null if it has none.</param>
    /// <returns>Whether it is within both limits. An unappraised game only passes an empty range.</returns>
    public bool Contains(Appraisal? appraisal)
        => IsEmpty || (appraisal is Appraisal known && (Minimum is not Appraisal low || known >= low) && (Maximum is not Appraisal high || known <= high));
}
