namespace Markwardt.SteamCurator;

/// <summary>What a game was found to be like in one respect.</summary>
/// <param name="Level">How central the descriptor is to the game.</param>
/// <param name="Revision">The meaning of the descriptor the game was checked against.</param>
internal readonly record struct DescriptorRating(DescriptorLevel Level, int Revision);
