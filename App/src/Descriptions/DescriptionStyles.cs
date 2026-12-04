namespace Markwardt.SteamCurator;

/// <summary>The ways a piece of text can be styled.</summary>
[Flags]
internal enum DescriptionStyles
{
    /// <summary>Plain text.</summary>
    None = 0,

    /// <summary>Heavier letters.</summary>
    Bold = 1,

    /// <summary>Slanted letters.</summary>
    Italic = 2,

    /// <summary>A line below.</summary>
    Underline = 4,

    /// <summary>A line through.</summary>
    Strikethrough = 8,

    /// <summary>Blacked out until pointed at.</summary>
    Spoiler = 16
}
