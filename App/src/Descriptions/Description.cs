namespace Markwardt.SteamCurator;

/// <summary>A game's formatted description and the pictures in it.</summary>
internal interface IDescription : IDisposable
{
    /// <summary>Gets the parts of the description, from first to last.</summary>
    IReadOnlyList<DescriptionBlock> Blocks { get; }

    /// <summary>Gets the pictures and clips, in the order they appear.</summary>
    IReadOnlyList<IDescriptionPicture> Pictures { get; }

    /// <summary>Gets the picture that shows a part of the description.</summary>
    /// <param name="media">The part, which has to be one of this description's.</param>
    /// <returns>The picture.</returns>
    IDescriptionPicture Picture(DescriptionMedia media);

    /// <summary>Downloads the pictures, the first ones first.</summary>
    /// <param name="cancellation">Abandons the downloads.</param>
    /// <returns>A task that completes when every picture that can be had is shown.</returns>
    Task Load(CancellationToken cancellation = default);

    /// <summary>Shows what the playing clips have come to since the last call.</summary>
    void Update();
}

/// <inheritdoc />
internal sealed class Description : IDescription
{
    // Fewer at once than the loader allows, so that the other pictures of the screen do not wait behind them all.
    private readonly int batch = 3;
    private readonly CancellationTokenSource lifetime = new();
    private readonly Dictionary<DescriptionMedia, DescriptionPicture> pictures = new(ReferenceEqualityComparer.Instance);

    /// <summary>Initializes a new instance of the <see cref="Description"/> class.</summary>
    /// <param name="blocks">The parts of the description.</param>
    /// <param name="images">Downloads the pictures.</param>
    /// <param name="videos">Plays the clips.</param>
    public Description(IReadOnlyList<DescriptionBlock> blocks, IImageLoader images, IVideoPlayer videos)
    {
        Blocks = blocks;
        List<IDescriptionPicture> shown = [];
        foreach (DescriptionMedia media in Media(blocks))
        {
            DescriptionPicture picture = new(media, images, videos);
            pictures[media] = picture;
            shown.Add(picture);
        }

        Pictures = shown;
    }

    /// <inheritdoc />
    public IReadOnlyList<DescriptionBlock> Blocks { get; }

    /// <inheritdoc />
    public IReadOnlyList<IDescriptionPicture> Pictures { get; }

    /// <inheritdoc />
    public IDescriptionPicture Picture(DescriptionMedia media)
        => pictures[media];

    /// <inheritdoc />
    public async Task Load(CancellationToken cancellation = default)
    {
        using CancellationTokenSource either = CancellationTokenSource.CreateLinkedTokenSource(cancellation, lifetime.Token);
        try
        {
            foreach (IDescriptionPicture[] next in Pictures.Chunk(batch))
            {
                await Task.WhenAll(next.Select(x => x.Load(either.Token)));
            }
        }
        catch (OperationCanceledException) when (either.IsCancellationRequested)
        {
        }
    }

    /// <inheritdoc />
    public void Update()
    {
        foreach (IDescriptionPicture picture in Pictures)
        {
            picture.Update();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lifetime.Cancel();
        foreach (IDescriptionPicture picture in Pictures)
        {
            picture.Dispose();
        }
    }

    private IEnumerable<DescriptionMedia> Media(IEnumerable<DescriptionBlock> blocks)
        => blocks.SelectMany(block => block switch
        {
            DescriptionMedia media => [media],
            DescriptionGroup group => Media(group.Blocks),
            DescriptionList list => list.Items.SelectMany(Media),
            DescriptionTable table => table.Rows.SelectMany(row => row).SelectMany(cell => Media(cell.Blocks)),
            _ => []
        });
}
