namespace Markwardt.SteamCurator;

/// <summary>A picture, or a silent clip that plays over and over.</summary>
internal sealed record DescriptionMedia : DescriptionBlock
{
    /// <summary>Gets the address of the picture, which for a clip is what is shown while it is not playing.</summary>
    public required string? ImageUrl { get; init; }

    /// <summary>Gets the address of the clip, or null for a picture.</summary>
    public string? VideoUrl { get; init; }

    /// <summary>Gets the width it is meant to have, if the store says.</summary>
    public int? Width { get; init; }

    /// <summary>Gets the height it is meant to have, if the store says.</summary>
    public int? Height { get; init; }

    /// <summary>Gets whether it starts a line, rather than following the picture before it on the same one.</summary>
    public bool StartsLine { get; init; } = true;
}
