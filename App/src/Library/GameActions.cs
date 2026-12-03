namespace Markwardt.SteamCurator;

/// <summary>What a listed game asks of whatever lists it.</summary>
internal interface IGameActions
{
    /// <summary>Gets the name of a tag.</summary>
    /// <param name="tagId">The tag.</param>
    /// <returns>The name, or null if it is not known.</returns>
    string? TagName(int tagId);

    /// <summary>Adds the game to the wishlist, or removes it if it is there.</summary>
    /// <param name="entry">The game.</param>
    /// <returns>A task that completes when the change has been made or has failed.</returns>
    Task ToggleWishlist(IGameEntry entry);

    /// <summary>Ignores the game, or stops ignoring it. A game with no appraisal is appraised Dislike when ignored.</summary>
    /// <param name="entry">The game.</param>
    /// <returns>A task that completes when the change has been made or has failed.</returns>
    Task ToggleIgnore(IGameEntry entry);

    /// <summary>Records or removes the user's appraisal of the game. Appraising it Dislike or Hate also ignores it.</summary>
    /// <param name="entry">The game.</param>
    /// <param name="appraisal">The appraisal, or null to remove it.</param>
    /// <returns>A task that completes when the change has been saved or has failed.</returns>
    Task Appraise(IGameEntry entry, Appraisal? appraisal);

    /// <summary>Shows the game's information screen.</summary>
    /// <param name="entry">The game.</param>
    void Open(IGameEntry entry);
}
