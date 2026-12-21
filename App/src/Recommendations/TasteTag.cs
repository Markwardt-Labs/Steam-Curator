namespace Markwardt.SteamCurator;

/// <summary>A tag shown in the taste lists, with how the user's games lean toward it or that the user pinned it.</summary>
internal interface ITasteTag
{
    /// <summary>Gets the tag's id.</summary>
    int TagId { get; }

    /// <summary>Gets the tag's name.</summary>
    string Name { get; }

    /// <summary>Gets a few words for how it leans.</summary>
    string Description { get; }

    /// <summary>Gets whether the user chose the lean.</summary>
    bool IsPinned { get; }

    /// <summary>Gets the command that unpins the tag, which does nothing for a tag that is not pinned.</summary>
    IRelayCommand ForgetCommand { get; }
}

/// <inheritdoc cref="ITasteTag" />
internal sealed class TasteTag : ITasteTag
{
    /// <summary>Initializes a new instance of the <see cref="TasteTag"/> class.</summary>
    /// <param name="tagId">The tag's id.</param>
    /// <param name="name">The tag's name.</param>
    /// <param name="description">A few words for how it leans.</param>
    /// <param name="isPinned">Whether the user chose the lean.</param>
    /// <param name="forget">Unpins the tag.</param>
    public TasteTag(int tagId, string name, string description, bool isPinned, Action forget)
    {
        TagId = tagId;
        Name = name;
        Description = description;
        IsPinned = isPinned;
        ForgetCommand = new RelayCommand(forget);
    }

    /// <inheritdoc />
    public int TagId { get; }

    /// <inheritdoc />
    public string Name { get; }

    /// <inheritdoc />
    public string Description { get; }

    /// <inheritdoc />
    public bool IsPinned { get; }

    /// <inheritdoc />
    public IRelayCommand ForgetCommand { get; }
}
