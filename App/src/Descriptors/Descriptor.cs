namespace Markwardt.SteamCurator;

/// <summary>One fine-grained thing games are described by.</summary>
internal sealed record Descriptor
{
    /// <summary>Gets the number that stands for it, which is never given to another.</summary>
    public required int Id { get; init; }

    /// <summary>Gets its short name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets what a game must have for it to apply.</summary>
    public required string Definition { get; init; }

    /// <summary>Gets what sort of thing it says.</summary>
    public DescriptorKind Kind { get; init; }

    /// <summary>Gets whether it is about sexual content.</summary>
    public bool IsSexual { get; init; }

    /// <summary>Gets how often its meaning has changed. Games checked against an earlier meaning are outdated.</summary>
    public int Revision { get; init; } = 1;

    /// <summary>
    /// Gets the number of the broader descriptor this is a finer kind of, or zero for none. A game with this one has that one
    /// too, so that two games with different kinds of one thing still have it in common.
    /// </summary>
    public int Broader { get; init; }
}

/// <summary>What follows from how descriptors are linked.</summary>
internal static class DescriptorExtensions
{
    extension(IReadOnlyDictionary<int, Descriptor> known)
    {
        /// <summary>Lists what a descriptor is a finer kind of, the closest first.</summary>
        /// <param name="id">The descriptor.</param>
        /// <returns>The numbers of the broader ones, each once.</returns>
        public IEnumerable<int> Ancestors(int id)
            // Most are under none, and this is asked of every rating of every game, so nothing is built for those.
            => known.TryGetValue(id, out Descriptor? descriptor) && descriptor.Broader != 0 ? known.Climb(id) : [];

        private IEnumerable<int> Climb(int id)
        {
            HashSet<int> passed = [id];
            while (known.TryGetValue(id, out Descriptor? descriptor) && known.ContainsKey(descriptor.Broader) && passed.Add(descriptor.Broader))
            {
                id = descriptor.Broader;
                yield return id;
            }
        }
    }
}
