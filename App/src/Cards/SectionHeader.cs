namespace Markwardt.SteamCurator;

/// <summary>What heads a section of a grid: the level the games in it share, with its icon.</summary>
internal sealed record SectionHeader
{
    /// <summary>Gets the name of the level, such as Favorite or Backburner, or what lacks one, such as Unappraised.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the appraisal the games share, or null if the section is not of an appraisal.</summary>
    public Appraisal? Appraisal { get; init; }

    /// <summary>Gets the tracking the games share, or null if the section is not of a tracking level.</summary>
    public Tracking? Tracking { get; init; }

    /// <summary>Gets whether the level has an icon, which games without an appraisal or tracking level do not.</summary>
    public bool HasIcon => Appraisal is not null || Tracking is not null;
}
