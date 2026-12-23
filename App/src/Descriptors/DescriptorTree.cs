namespace Markwardt.SteamCurator;

/// <summary>The descriptors games are described by.</summary>
internal sealed record DescriptorTree
{
    /// <summary>Gets the descriptors.</summary>
    public IReadOnlyList<Descriptor> Descriptors { get; init; } = [];

    /// <summary>Gets the number the next descriptor added is given.</summary>
    public int NextId { get; init; } = 1;

    /// <summary>Gets how often the tree has been changed.</summary>
    public int Version { get; init; }

    /// <summary>Gets whether nothing is missing from it, as JSON can put a null wherever the types say there is none.</summary>
    [JsonIgnore]
    public bool IsWhole => Descriptors is not null && Descriptors.All(x => x is { Name: not null, Definition: not null });

    /// <summary>Finds a descriptor.</summary>
    /// <param name="id">Its number.</param>
    /// <returns>The descriptor, or null if there is none of that number.</returns>
    public Descriptor? Find(int id)
        => Descriptors.FirstOrDefault(x => x.Id == id);

    /// <summary>Gets the descriptors a game has, however slightly, the broader ones of those it has among them.</summary>
    /// <param name="description">What the game was found to be like.</param>
    /// <returns>Their numbers.</returns>
    public IReadOnlyList<int> Present(GameDescription description)
    {
        IReadOnlyList<int> present = description.Present();
        Dictionary<int, Descriptor> linked = Descriptors.Where(x => x.Broader != 0).ToDictionary(x => x.Id);
        if (linked.Count == 0 || !present.Any(linked.ContainsKey))
        {
            return present;
        }

        Dictionary<int, Descriptor> known = Descriptors.ToDictionary(x => x.Id);
        return [.. present.Concat(present.SelectMany(x => known.Ancestors(x))).Distinct()];
    }

    /// <summary>
    /// Makes the tree the changes lead to. A change that names no descriptor there is, or adds one of a name already there, is
    /// left out. Links are made once everything else is, so that one can name a descriptor added after it. A link to no
    /// descriptor, to one of another kind or back to itself is not made.
    /// </summary>
    /// <param name="changes">The changes, in the order they are made.</param>
    /// <returns>The new tree, and the changes that were made.</returns>
    public (DescriptorTree Tree, IReadOnlyList<TreeChange> Made) Apply(IReadOnlyList<TreeChange> changes)
    {
        List<Descriptor> items = [.. Descriptors];
        List<TreeChange> made = [];
        int next = NextId;
        List<(TreeChange Change, int Id)> links = [];
        foreach (TreeChange change in changes)
        {
            int index = items.FindIndex(x => x.Id == change.Id);
            string name = change.Name.Trim();
            string definition = change.Definition.Trim();
            bool isTaken = items.Any(x => x.Id != change.Id && x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            switch (change.Kind)
            {
                case TreeChangeKind.Add when name.Length > 0 && definition.Length > 0 && !items.Any(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)):
                    items.Add(new()
                    {
                        Id = next,
                        Name = name,
                        Definition = definition,
                        Kind = change.DescriptorKind,
                        IsSexual = change.IsSexual
                    });
                    made.Add(change with { Id = next++, Name = name, Definition = definition });
                    if (change.Broader.Trim().Length > 0)
                    {
                        links.Add((made[^1], made[^1].Id));
                    }

                    continue;
                case TreeChangeKind.Link when index >= 0:
                    links.Add((change, change.Id));
                    continue;
                case TreeChangeKind.Redefine when index >= 0 && definition.Length > 0 && definition != items[index].Definition:
                    items[index] = items[index] with { Definition = definition, Revision = items[index].Revision + 1 };
                    break;
                case TreeChangeKind.Rename when index >= 0 && name.Length > 0 && !isTaken && name != items[index].Name:
                    items[index] = items[index] with { Name = name };
                    break;
                case TreeChangeKind.Remove when index >= 0:
                    Take(items, items[index], 0);
                    break;
                case TreeChangeKind.Merge when index >= 0 && change.IntoId != change.Id && items.Any(x => x.Id == change.IntoId):
                    Take(items, items[index], change.IntoId);
                    break;
                default:
                    continue;
            }

            made.Add(change);
        }

        foreach ((TreeChange change, int id) in links)
        {
            bool isMade = Link(items, id, change.Broader.Trim());
            if (change.Kind == TreeChangeKind.Link && isMade)
            {
                made.Add(change);
            }
        }

        return made.Count == 0 ? (this, made) : (new() { Descriptors = items, NextId = next, Version = Version + 1 }, made);
    }

    // What was a finer kind of one taken out becomes one of what it is folded into, or else of what that one was a kind of.
    private void Take(List<Descriptor> items, Descriptor taken, int into)
    {
        Dictionary<int, Descriptor> known = items.ToDictionary(x => x.Id);
        HashSet<int> above = [into, .. known.Ancestors(into)];
        items.RemoveAll(x => x.Id == taken.Id);
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].Broader == taken.Id)
            {
                items[i] = items[i] with { Broader = into != 0 && !above.Contains(items[i].Id) ? into : taken.Broader };
            }
        }
    }

    private bool Link(List<Descriptor> items, int id, string name)
    {
        int index = items.FindIndex(x => x.Id == id);
        if (index < 0)
        {
            return false;
        }

        int broader = 0;
        if (name.Length > 0)
        {
            Descriptor? named = items.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (named is null || named.Id == id || named.Kind != items[index].Kind || items.ToDictionary(x => x.Id).Ancestors(named.Id).Contains(id))
            {
                return false;
            }

            broader = named.Id;
        }

        if (items[index].Broader == broader)
        {
            return false;
        }

        items[index] = items[index] with { Broader = broader };
        return true;
    }
}
