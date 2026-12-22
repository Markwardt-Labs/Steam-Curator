namespace Markwardt.SteamCurator;

/// <summary>The descriptors games are described by, arranged in branches by their categories.</summary>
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
    public bool IsWhole => Descriptors is not null && Descriptors.All(x => x is { Name: not null, Definition: not null, Category: not null });

    /// <summary>Finds a descriptor.</summary>
    /// <param name="id">Its number.</param>
    /// <returns>The descriptor, or null if there is none of that number.</returns>
    public Descriptor? Find(int id)
        => Descriptors.FirstOrDefault(x => x.Id == id);

    /// <summary>
    /// Makes the tree the changes lead to. A change that names no descriptor there is, or adds one of a name already there, is
    /// left out.
    /// </summary>
    /// <param name="changes">The changes, in the order they are made.</param>
    /// <returns>The new tree, and the changes that were made.</returns>
    public (DescriptorTree Tree, IReadOnlyList<TreeChange> Made) Apply(IReadOnlyList<TreeChange> changes)
    {
        List<Descriptor> items = [.. Descriptors];
        List<TreeChange> made = [];
        int next = NextId;
        foreach (TreeChange change in changes)
        {
            int index = items.FindIndex(x => x.Id == change.Id);
            string name = change.Name.Trim();
            string definition = change.Definition.Trim();
            string category = Tidy(change.Category);
            bool isTaken = items.Any(x => x.Id != change.Id && x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            switch (change.Kind)
            {
                case TreeChangeKind.Add when name.Length > 0 && definition.Length > 0 && !items.Any(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)):
                    items.Add(new()
                    {
                        Id = next,
                        Name = name,
                        Definition = definition,
                        Category = category,
                        Kind = change.DescriptorKind,
                        IsSexual = change.IsSexual
                    });
                    made.Add(change with { Id = next++, Name = name, Definition = definition, Category = category });
                    continue;
                case TreeChangeKind.Redefine when index >= 0 && definition.Length > 0 && definition != items[index].Definition:
                    items[index] = items[index] with { Definition = definition, Revision = items[index].Revision + 1 };
                    break;
                case TreeChangeKind.Rename when index >= 0 && name.Length > 0 && !isTaken && name != items[index].Name:
                    items[index] = items[index] with { Name = name };
                    break;
                case TreeChangeKind.Move when index >= 0 && category != items[index].Category:
                    items[index] = items[index] with { Category = category };
                    break;
                case TreeChangeKind.Remove when index >= 0:
                    items.RemoveAt(index);
                    break;
                case TreeChangeKind.Merge when index >= 0 && change.IntoId != change.Id && items.Any(x => x.Id == change.IntoId):
                    items.RemoveAt(index);
                    break;
                default:
                    continue;
            }

            made.Add(change);
        }

        return made.Count == 0 ? (this, made) : (new() { Descriptors = items, NextId = next, Version = Version + 1 }, made);
    }

    private string Tidy(string category)
    {
        string tidy = string.Join('/', category.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return tidy.Length == 0 ? "Other" : tidy;
    }
}
