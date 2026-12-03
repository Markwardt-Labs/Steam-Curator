namespace Markwardt.SteamCurator.Tests;

/// <summary>Chooses ownership filters the way the user does.</summary>
internal static class TestOwnership
{
    /// <summary>Everything in the library, owned or shared.</summary>
    public static readonly GameOwnership InLibrary = GameOwnership.Owned | GameOwnership.Shared;

    extension(IFilterChoices filters)
    {
        /// <summary>Presses buttons until exactly these are included. Those wanted are pressed first.</summary>
        /// <param name="included">What games must have at least one of.</param>
        public void Show(GameOwnership included)
        {
            foreach (ITagChoice choice in filters.Ownership.Choices.OrderByDescending(x => included.HasFlag((GameOwnership)x.Id)))
            {
                if (choice.IsIncluded != included.HasFlag((GameOwnership)choice.Id))
                {
                    choice.IncludeCommand.Execute(null);
                }
            }
        }

        /// <summary>Presses the button that hides games of a kind.</summary>
        /// <param name="ownership">The kind.</param>
        public void Hide(GameOwnership ownership)
            => filters.Ownership.Choices.Single(x => x.Id == (int)ownership).ExcludeCommand.Execute(null);
    }
}
