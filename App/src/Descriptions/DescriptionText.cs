namespace Markwardt.SteamCurator;

/// <summary>A run of text, which may be a heading.</summary>
internal sealed record DescriptionText : DescriptionBlock
{
    /// <summary>Gets the text in pieces of one style each. Line breaks are part of the pieces.</summary>
    public required IReadOnlyList<DescriptionSpan> Spans { get; init; }

    /// <summary>Gets the level of the heading, from 1 for the largest to 3, or 0 for ordinary text.</summary>
    public int Heading { get; init; }
}
