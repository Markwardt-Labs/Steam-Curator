namespace Markwardt.SteamCurator;

/// <summary>A game a group's suggestions should be less like.</summary>
/// <param name="AppId">The game.</param>
/// <param name="Tags">Its store tags, or none where they are not known.</param>
internal sealed record RejectedGame(uint AppId, IReadOnlyList<int> Tags);
