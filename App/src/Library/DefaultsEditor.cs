namespace Markwardt.SteamCurator;

/// <summary>The state of the screen where the default filters are chosen. Nothing changes until it is saved.</summary>
internal interface IDefaultsEditor : INotifyPropertyChanged, IFilterChoices
{
    /// <summary>Gets why saving failed, or null.</summary>
    string? ErrorMessage { get; }

    /// <summary>Gets the command that saves the choices as the defaults and filters the games by them.</summary>
    IAsyncRelayCommand SaveCommand { get; }

    /// <summary>Gets the command that leaves the defaults as they were.</summary>
    IRelayCommand CancelCommand { get; }

    /// <summary>Gets the command that unchooses everything.</summary>
    IRelayCommand ClearCommand { get; }
}

/// <inheritdoc cref="IDefaultsEditor" />
internal sealed partial class DefaultsEditor : ObservableObject, IDefaultsEditor
{
    private readonly Func<FilterDefaults, Task> save;

    /// <summary>Initializes a new instance of the <see cref="DefaultsEditor"/> class.</summary>
    /// <param name="defaults">The present defaults, chosen to begin with.</param>
    /// <param name="tags">The tags to offer.</param>
    /// <param name="save">Saves new defaults and closes the screen.</param>
    /// <param name="cancel">Closes the screen.</param>
    public DefaultsEditor(FilterDefaults defaults, IReadOnlyList<StoreTag> tags, Func<FilterDefaults, Task> save, Action cancel)
    {
        this.save = save;
        Tags.SetTags(tags);
        defaults.ApplyTo(this);
        SaveCommand = new AsyncRelayCommand(Save);
        CancelCommand = new RelayCommand(cancel);
        ClearCommand = new RelayCommand(() => new FilterDefaults().ApplyTo(this));
    }

    /// <inheritdoc />
    public IOwnershipFilter Ownership { get; } = new OwnershipFilter();

    /// <inheritdoc />
    public ITagFilter Tags { get; } = new TagFilter();

    /// <inheritdoc />
    public ITraitFilter Traits { get; } = new TraitFilter();

    /// <inheritdoc />
    public IAppraisalFilter Appraisals { get; } = new AppraisalFilter();

    /// <inheritdoc />
    public IRangeFilter Rating { get; } = new RatingFilter();

    /// <inheritdoc />
    public IReleaseFilter Release { get; } = new ReleaseFilter();

    /// <inheritdoc />
    public IRangeFilter Price { get; } = new PriceFilter();

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? ErrorMessage { get; private set; }

    /// <inheritdoc />
    public IAsyncRelayCommand SaveCommand { get; }

    /// <inheritdoc />
    public IRelayCommand CancelCommand { get; }

    /// <inheritdoc />
    public IRelayCommand ClearCommand { get; }

    private async Task Save()
    {
        ErrorMessage = null;
        try
        {
            await save(FilterDefaults.From(this));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ErrorMessage = $"The default filters could not be saved. {exception.Message}";
        }
    }
}
