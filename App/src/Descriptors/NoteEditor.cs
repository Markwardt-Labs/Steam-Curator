namespace Markwardt.SteamCurator;

/// <summary>Lets the user write what they liked and disliked about a game.</summary>
internal interface INoteEditor : INotifyPropertyChanged
{
    /// <summary>Gets or sets what the user liked.</summary>
    string Liked { get; set; }

    /// <summary>Gets or sets what the user disliked.</summary>
    string Disliked { get; set; }

    /// <summary>Gets what the saved note was understood to say, each with whether it is liked.</summary>
    IReadOnlyList<NoteChip> Understood { get; }

    /// <summary>Gets what there is to say about the note, or null when there is nothing.</summary>
    string? Status { get; }

    /// <summary>Gets whether what is written differs from what is saved.</summary>
    bool IsChanged { get; }

    /// <summary>Gets the command that keeps what is written.</summary>
    IAsyncRelayCommand SaveCommand { get; }

    /// <summary>Stops following the game, keeping what was written and not yet saved.</summary>
    void Close();
}

/// <inheritdoc cref="INoteEditor" />
internal sealed partial class NoteEditor : ObservableObject, INoteEditor
{
    private readonly IDescriptorService descriptors;
    private readonly uint appId;

    /// <summary>Initializes a new instance of the <see cref="NoteEditor"/> class.</summary>
    /// <param name="descriptors">Keeps the notes and reads them.</param>
    /// <param name="appId">The game.</param>
    public NoteEditor(IDescriptorService descriptors, uint appId)
    {
        this.descriptors = descriptors;
        this.appId = appId;
        GameNote? note = descriptors.Note(appId);
        Liked = note?.Liked ?? string.Empty;
        Disliked = note?.Disliked ?? string.Empty;
        SaveCommand = new AsyncRelayCommand(Save, () => IsChanged);
        descriptors.Changed += Follow;
        descriptors.Described += OnDescribed;
        Follow();
    }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Liked { get; set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Disliked { get; set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<NoteChip> Understood { get; private set; } = [];

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? Status { get; private set; }

    /// <inheritdoc />
    public bool IsChanged => Liked.Trim() != (descriptors.Note(appId)?.Liked ?? string.Empty) || Disliked.Trim() != (descriptors.Note(appId)?.Disliked ?? string.Empty);

    /// <inheritdoc />
    public IAsyncRelayCommand SaveCommand { get; }

    /// <inheritdoc />
    public void Close()
    {
        descriptors.Changed -= Follow;
        descriptors.Described -= OnDescribed;

        // Leaving the page does not throw away what was typed there. Nothing waits for this.
        if (IsChanged)
        {
            _ = Save();
        }
    }

    partial void OnLikedChanged(string value)
        => Offer();

    partial void OnDislikedChanged(string value)
        => Offer();

    private async Task Save(CancellationToken cancellation = default)
    {
        try
        {
            await descriptors.Write(appId, Liked, Disliked, cancellation);
            Follow();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Status = $"Your note could not be saved. {exception.Message}";
        }
    }

    private void Offer()
    {
        OnPropertyChanged(nameof(IsChanged));
        SaveCommand?.NotifyCanExecuteChanged();
    }

    private void OnDescribed(IReadOnlyList<uint> appIds)
        => Follow();

    private void Follow()
    {
        GameNote? note = descriptors.Note(appId);
        Understood = (note?.Marks ?? [])
            .Select(x => (Descriptor: descriptors.Tree.Find(x.DescriptorId), x.IsLiked))
            .Where(x => x.Descriptor is not null)
            .Select(x => new NoteChip(x.Descriptor!.Name, x.IsLiked))
            .ToList();
        Status = note is null || note.IsRead ? null
            : descriptors.Tree.Descriptors.Count == 0 ? "Saved. It is read once there is a descriptor tree."
            : descriptors.Settings.IsAllowed ? "Saved. Reading it..."
            : "Saved. It is read once describing is allowed under Taste.";
        Offer();
    }
}
