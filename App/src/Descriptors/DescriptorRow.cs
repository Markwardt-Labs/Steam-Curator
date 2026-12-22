namespace Markwardt.SteamCurator;

/// <summary>
/// A row of the two columns the taste screen lists descriptors in. The screen is listed row by row, so that only the rows
/// in sight are built however many descriptors there are.
/// </summary>
internal sealed record DescriptorRow
{
    /// <summary>Gets the heading over the left column, or null where none starts here.</summary>
    public string? LeftHeading { get; init; }

    /// <summary>Gets the heading over the right column, or null where none starts here.</summary>
    public string? RightHeading { get; init; }

    /// <summary>Gets the descriptor on the left, if there is one.</summary>
    public IDescriptorLine? Left { get; init; }

    /// <summary>Gets the descriptor on the right, if there is one.</summary>
    public IDescriptorLine? Right { get; init; }
}
