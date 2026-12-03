namespace Markwardt.SteamCurator;

/// <summary>The lowest and highest number a game may have, either of which can be left open.</summary>
internal sealed record NumberRange
{
    /// <summary>Gets the lowest number allowed, or null for no limit.</summary>
    public decimal? Minimum { get; init; }

    /// <summary>Gets the highest number allowed, or null for no limit.</summary>
    public decimal? Maximum { get; init; }

    /// <summary>Gets whether every game passes.</summary>
    public bool IsEmpty => Minimum is null && Maximum is null;

    /// <summary>Tells whether a game with the given number passes.</summary>
    /// <param name="value">The game's number, or null if it is not known.</param>
    /// <returns>Whether it is within both limits. An unknown number only passes an empty range.</returns>
    public bool Contains(decimal? value)
        => IsEmpty || (value is decimal known && (Minimum is not decimal low || known >= low) && (Maximum is not decimal high || known <= high));
}
