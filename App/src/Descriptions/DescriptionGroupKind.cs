namespace Markwardt.SteamCurator;

/// <summary>What sets a group of parts off from the rest.</summary>
internal enum DescriptionGroupKind
{
    /// <summary>A paragraph, with space around it.</summary>
    Paragraph,

    /// <summary>Words of someone else.</summary>
    Quote,

    /// <summary>Text shown as it was written, in letters of one width.</summary>
    Code
}
