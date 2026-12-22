namespace Markwardt.SteamCurator;

/// <summary>The descriptors a game has been checked for. One it has no rating of has not been checked.</summary>
internal sealed record GameDescription
{
    /// <summary>Gets the game.</summary>
    public required uint AppId { get; init; }

    /// <summary>Gets what was found, by the number of the descriptor.</summary>
    public IReadOnlyDictionary<int, DescriptorRating> Ratings { get; init; } = new Dictionary<int, DescriptorRating>();

    /// <summary>Gets the version of the tree the AI declined to describe the game against, or null if it has not declined.</summary>
    public int? RefusedAt { get; init; }

    /// <summary>Gets whether nothing is missing from it.</summary>
    [JsonIgnore]
    public bool IsWhole => Ratings is not null;

    /// <summary>Gets how strongly the game has a descriptor, from none at all to built around it.</summary>
    /// <param name="descriptorId">The descriptor.</param>
    /// <returns>A number from 0 to 1.</returns>
    public double Strength(int descriptorId)
        => Ratings.GetValueOrDefault(descriptorId).Level switch
        {
            DescriptorLevel.Core => 1,
            DescriptorLevel.Prominent => 0.7,
            DescriptorLevel.Incidental => 0.2,
            _ => 0
        };

    /// <summary>Gets the descriptors the game has, however slightly.</summary>
    /// <returns>Their numbers.</returns>
    public IReadOnlyList<int> Present()
        => Ratings.Where(x => x.Value.Level >= DescriptorLevel.Incidental).Select(x => x.Key).ToList();

    /// <summary>Gets whether the game has been checked for a descriptor as it now means.</summary>
    /// <param name="descriptor">The descriptor.</param>
    /// <returns>Whether it has.</returns>
    public bool IsChecked(Descriptor descriptor)
        => Ratings.TryGetValue(descriptor.Id, out DescriptorRating rating) && rating.Revision == descriptor.Revision;
}
