namespace Markwardt.SteamCurator;

/// <summary>
/// Lets the user appraise a game and list what they liked and disliked about it, in a box over whatever is shown. Both are saved
/// as they are done, and what is written is read by the AI once the box is closed.
/// </summary>
internal interface IAppraisalEditor : INotifyPropertyChanged
{
    /// <summary>Gets the game.</summary>
    IGameEntry Entry { get; }

    /// <summary>Gets the game's banner, or null while it is loading or where there is none.</summary>
    Bitmap? Banner { get; }

    /// <summary>Gets whether the user's notes were read in time for one to be written here.</summary>
    bool CanWrite { get; }

    /// <summary>Gets what the user liked.</summary>
    INoteSection Liked { get; }

    /// <summary>Gets what the user disliked.</summary>
    INoteSection Disliked { get; }

    /// <summary>Gets what the saved note was understood to say, each with whether it is liked.</summary>
    IReadOnlyList<NoteChip> Understood { get; }

    /// <summary>Gets what there is to say about the note, or null when there is nothing.</summary>
    string? Status { get; }

    /// <summary>Gets the latest save of the note, completed when none is under way.</summary>
    Task Saving { get; }

    /// <summary>Gets the loading of the banner.</summary>
    Task Loading { get; }

    /// <summary>Gets the command that gives the game an appraisal, or takes it away if the game has it.</summary>
    IAsyncRelayCommand<Appraisal> ChooseCommand { get; }

    /// <summary>Gets the command that closes the box.</summary>
    IRelayCommand CloseCommand { get; }

    /// <summary>Stops following the game, letting what was written be read, and frees the banner.</summary>
    void Close();
}

/// <inheritdoc cref="IAppraisalEditor" />
internal sealed partial class AppraisalEditor : ObservableObject, IAppraisalEditor
{
    private readonly IDescriptorService descriptors;
    private readonly CancellationTokenSource lifetime = new();
    private bool isHeld;

    /// <summary>Initializes a new instance of the <see cref="AppraisalEditor"/> class.</summary>
    /// <param name="descriptors">Keeps the notes and reads them.</param>
    /// <param name="entry">The game.</param>
    /// <param name="banner">Loads the game's banner.</param>
    /// <param name="close">Closes the box of the editor it is given.</param>
    public AppraisalEditor(IDescriptorService descriptors, IGameEntry entry, Func<CancellationToken, Task<Bitmap?>> banner, Action<IAppraisalEditor> close)
    {
        this.descriptors = descriptors;
        Entry = entry;
        CanWrite = descriptors.IsOpen;
        GameNote? note = descriptors.Note(entry.AppId);
        Liked = new NoteSection("WHAT YOU LIKED", note?.Liked ?? string.Empty);
        Disliked = new NoteSection("WHAT YOU DISLIKED", note?.Disliked ?? string.Empty);
        Liked.Changed += OnWritten;
        Disliked.Changed += OnWritten;
        ChooseCommand = new AsyncRelayCommand<Appraisal>(Choose);
        CloseCommand = new RelayCommand(() => close(this));
        descriptors.Changed += Follow;
        descriptors.Described += OnDescribed;
        Follow();
        Loading = ShowBanner(banner, lifetime.Token);
    }

    /// <inheritdoc />
    public IGameEntry Entry { get; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial Bitmap? Banner { get; private set; }

    /// <inheritdoc />
    public bool CanWrite { get; }

    /// <inheritdoc />
    public INoteSection Liked { get; }

    /// <inheritdoc />
    public INoteSection Disliked { get; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<NoteChip> Understood { get; private set; } = [];

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? Status { get; private set; }

    /// <inheritdoc />
    public Task Saving { get; private set; } = Task.CompletedTask;

    /// <inheritdoc />
    public Task Loading { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand<Appraisal> ChooseCommand { get; }

    /// <inheritdoc />
    public IRelayCommand CloseCommand { get; }

    /// <inheritdoc />
    public void Close()
    {
        lifetime.Cancel();
        Liked.Changed -= OnWritten;
        Disliked.Changed -= OnWritten;
        descriptors.Changed -= Follow;
        descriptors.Described -= OnDescribed;
        if (isHeld)
        {
            isHeld = false;
            descriptors.Release(Entry.AppId);
        }

        // Taken off the screen before it is freed.
        Bitmap? shown = Banner;
        Banner = null;
        shown?.Dispose();
    }

    private Task Choose(Appraisal appraisal)
        => Entry.AppraiseCommand.ExecuteAsync(Entry.Appraisal == appraisal ? null : appraisal);

    private async Task ShowBanner(Func<CancellationToken, Task<Bitmap?>> load, CancellationToken cancellation = default)
    {
        try
        {
            Bitmap? loaded = await load(cancellation);
            if (cancellation.IsCancellationRequested)
            {
                loaded?.Dispose();
                return;
            }

            Banner = loaded;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
    }

    // Held from the first change, so that the AI is not asked about half of what is being written.
    private void OnWritten()
    {
        if (!isHeld)
        {
            isHeld = true;
            descriptors.Hold(Entry.AppId);
        }

        Saving = Save();
    }

    private async Task Save(CancellationToken cancellation = default)
    {
        try
        {
            await descriptors.Write(Entry.AppId, Liked.Text, Disliked.Text, cancellation);
            Follow();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Status = $"Your note could not be saved. {exception.Message}";
        }
    }

    private void OnDescribed(IReadOnlyList<uint> appIds)
        => Follow();

    private void Follow()
    {
        GameNote? note = descriptors.Note(Entry.AppId);
        Understood = (note?.Marks ?? [])
            .Select(x => (Descriptor: descriptors.Tree.Find(x.DescriptorId), x.IsLiked))
            .Where(x => x.Descriptor is not null)
            .Select(x => new NoteChip(x.Descriptor!.Name, x.IsLiked))
            .ToList();
        Status = note is null || note.IsRead ? null
            : descriptors.Tree.Descriptors.Count == 0 ? "Saved. It is read once there is a descriptor tree."
            : !descriptors.Settings.IsAllowed ? "Saved. It is read once describing is allowed under Taste."
            : isHeld ? "Saved. It is read once this box is closed."
            : "Saved. Reading it...";
    }
}
