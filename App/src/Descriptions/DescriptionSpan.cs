namespace Markwardt.SteamCurator;

/// <summary>A piece of text in one style.</summary>
internal sealed record DescriptionSpan
{
    /// <summary>Gets the text.</summary>
    public required string Text { get; init; }

    /// <summary>Gets how the text is styled.</summary>
    public DescriptionStyles Styles { get; init; }

    /// <summary>Gets where the text leads when clicked, or null if it is not a link.</summary>
    public Uri? Link { get; init; }
}
