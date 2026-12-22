namespace Markwardt.SteamCurator;

/// <summary>What a listed game asks of whatever lists it.</summary>
internal interface IGameActions
{
    /// <summary>Gets the name of a tag.</summary>
    /// <param name="tagId">The tag.</param>
    /// <returns>The name, or null if it is not known.</returns>
    string? TagName(int tagId);

    /// <summary>
    /// Tracks the game at a level, or stops tracking it. A game that is not owned is also added to the wishlist when it
    /// starts being tracked, and taken off it when it stops. Tracking a dismissed game also brings it back.
    /// </summary>
    /// <param name="entry">The game.</param>
    /// <param name="tracking">The level, or null to stop tracking it.</param>
    /// <returns>A task that completes when the change has been made or has failed.</returns>
    Task Track(IGameEntry entry, Tracking? tracking);

    /// <summary>
    /// Records or removes the user's appraisal of the game. Appraising it Dislike or Hate also ignores it, and appraising it
    /// anything else, or removing a Dislike or Hate, stops ignoring it, unless the game is dismissed, which an appraisal
    /// leaves as it is. Appraising a tracked game also stops tracking it.
    /// </summary>
    /// <param name="entry">The game.</param>
    /// <param name="appraisal">The appraisal, or null to remove it.</param>
    /// <returns>A task that completes when the change has been saved and passed on to Steam, or has failed.</returns>
    Task Appraise(IGameEntry entry, Appraisal? appraisal);

    /// <summary>
    /// Dismisses a game, appraised or not, by saving it as dismissed and ignoring it on Steam, which also stops tracking it, or
    /// brings it back if it is dismissed. An expelled game becomes only dismissed. A Dislike or Hate stays ignored when brought back, as the appraisal ignores it.
    /// </summary>
    /// <param name="entry">The game.</param>
    /// <returns>A task that completes when the change has been made or has failed.</returns>
    Task ToggleDismissed(IGameEntry entry);

    /// <summary>
    /// Expels a game, which is dismissing it for good, saying more of the user's taste, or, if it is expelled, brings it back. A game that is
    /// only dismissed is expelled, and an expelled one is made only dismissed by dismissing it.
    /// </summary>
    /// <param name="entry">The game.</param>
    /// <returns>A task that completes when the change has been made or has failed.</returns>
    Task ToggleExpelled(IGameEntry entry);

    /// <summary>Opens the box where the user appraises the game and writes what they liked and disliked about it.</summary>
    /// <param name="entry">The game.</param>
    void OpenAppraisal(IGameEntry entry);

    /// <summary>Gets what the game's menu of custom tags offers: each tag, to give or take away, and making a new one.</summary>
    /// <param name="entry">The game.</param>
    /// <returns>The items.</returns>
    IReadOnlyList<ICustomTagToggle> CustomTagToggles(IGameEntry entry);

    /// <summary>
    /// Asks the Steam client on this computer to do something with the game, or opens one of its folders. Steam asks the user
    /// before it changes anything, and a failure is shown to the user.
    /// </summary>
    /// <param name="entry">The game.</param>
    /// <param name="action">What to do.</param>
    /// <returns>A task that completes when the request has been handed over or has failed.</returns>
    Task Steam(IGameEntry entry, SteamAction action);

    /// <summary>Shows the game's information screen.</summary>
    /// <param name="entry">The game.</param>
    void Open(IGameEntry entry);
}
