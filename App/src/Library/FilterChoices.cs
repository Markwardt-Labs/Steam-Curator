namespace Markwardt.SteamCurator;

/// <summary>Something whose tag and trait filters the user can choose.</summary>
internal interface IFilterChoices
{
    /// <summary>Gets the tag filter.</summary>
    ITagFilter Tags { get; }

    /// <summary>Gets the trait filter.</summary>
    ITraitFilter Traits { get; }
}
