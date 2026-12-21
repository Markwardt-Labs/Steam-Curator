namespace Markwardt.SteamCurator;

/// <summary>A tag found by searching for one to pin as liked or disliked.</summary>
internal interface ITasteMatch
{
    /// <summary>Gets the tag's id.</summary>
    int TagId { get; }

    /// <summary>Gets the tag's name.</summary>
    string Name { get; }

    /// <summary>Gets whether the tag is pinned as liked.</summary>
    bool IsLiked { get; }

    /// <summary>Gets whether the tag is pinned as disliked.</summary>
    bool IsDisliked { get; }

    /// <summary>Gets the command that pins the tag as liked.</summary>
    IRelayCommand LikeCommand { get; }

    /// <summary>Gets the command that pins the tag as disliked.</summary>
    IRelayCommand DislikeCommand { get; }
}

/// <inheritdoc cref="ITasteMatch" />
internal sealed class TasteMatch : ITasteMatch
{
    /// <summary>Initializes a new instance of the <see cref="TasteMatch"/> class.</summary>
    /// <param name="tagId">The tag's id.</param>
    /// <param name="name">The tag's name.</param>
    /// <param name="isLiked">Whether the tag is pinned as liked.</param>
    /// <param name="isDisliked">Whether the tag is pinned as disliked.</param>
    /// <param name="like">Pins the tag as liked.</param>
    /// <param name="dislike">Pins the tag as disliked.</param>
    public TasteMatch(int tagId, string name, bool isLiked, bool isDisliked, Action like, Action dislike)
    {
        TagId = tagId;
        Name = name;
        IsLiked = isLiked;
        IsDisliked = isDisliked;
        LikeCommand = new RelayCommand(like, () => !IsLiked);
        DislikeCommand = new RelayCommand(dislike, () => !IsDisliked);
    }

    /// <inheritdoc />
    public int TagId { get; }

    /// <inheritdoc />
    public string Name { get; }

    /// <inheritdoc />
    public bool IsLiked { get; }

    /// <inheritdoc />
    public bool IsDisliked { get; }

    /// <inheritdoc />
    public IRelayCommand LikeCommand { get; }

    /// <inheritdoc />
    public IRelayCommand DislikeCommand { get; }
}
