namespace Markwardt.SteamCurator;

/// <summary>One screenshot or video of a game, as the strip of thumbnails shows it.</summary>
internal interface IMediaItem : INotifyPropertyChanged
{
    /// <summary>Gets what the store says about it.</summary>
    StoreMedia Media { get; }

    /// <summary>Gets whether it is a video.</summary>
    bool IsVideo { get; }

    /// <summary>Gets what it is called.</summary>
    string Name { get; }

    /// <summary>Gets or sets the small picture, once downloaded.</summary>
    Bitmap? Thumbnail { get; set; }
}

/// <inheritdoc cref="IMediaItem" />
/// <param name="media">What the store says about it.</param>
/// <param name="name">What it is called.</param>
internal sealed partial class MediaItem(StoreMedia media, string name) : ObservableObject, IMediaItem
{
    /// <inheritdoc />
    public StoreMedia Media => media;

    /// <inheritdoc />
    public bool IsVideo => media.VideoUrl is not null;

    /// <inheritdoc />
    public string Name => name;

    /// <inheritdoc />
    [ObservableProperty]
    public partial Bitmap? Thumbnail { get; set; }
}
