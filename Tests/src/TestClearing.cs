namespace Markwardt.SteamCurator.Tests;

/// <summary>Unchooses filters, as a test's way back to the start.</summary>
internal static class TestClearing
{
    extension(LibraryViewModel library)
    {
        /// <summary>Stops filtering by anything, the name included, leaving the sort.</summary>
        public void ClearFilters()
        {
            library.NameFilter = string.Empty;
            ((IViewHost)library).FilterBy(new FilterSet { Sort = library.Sort.Value, IsDetailed = library.IsDetailed });
        }
    }
}
