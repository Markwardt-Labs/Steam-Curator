namespace Markwardt.SteamCurator;

/// <summary>The account's views, named sets of filters, and which of them is selected.</summary>
internal interface IFilterViews : INotifyPropertyChanged
{
    /// <summary>Gets the views offered, Default first and then the others by name.</summary>
    IReadOnlyList<IViewChoice> Choices { get; }

    /// <summary>Gets the name of the selected view.</summary>
    string Name { get; }

    /// <summary>Gets the name of the default view, which is selected when the app starts and after signing in.</summary>
    string StartName { get; }

    /// <summary>Gets whether what is filtered by is no longer what the selected view has.</summary>
    bool IsChanged { get; }

    /// <summary>Gets whether the views have been read, without which none can be selected or changed.</summary>
    bool IsLoaded { get; }

    /// <summary>Gets the question being asked, or null.</summary>
    IViewPrompt? Prompt { get; }

    /// <summary>Gets the command that asks for a name and keeps the filters as a new view.</summary>
    IRelayCommand SaveAsCommand { get; }

    /// <summary>Gets the command that asks to confirm replacing the selected view's filters.</summary>
    IRelayCommand SaveCommand { get; }

    /// <summary>Gets the command that filters by what the selected view has again, discarding unsaved changes.</summary>
    IRelayCommand RevertCommand { get; }

    /// <summary>Gets the command that makes the selected view the default view, which is not asked about and does nothing when it already is.</summary>
    IRelayCommand MakeDefaultCommand { get; }

    /// <summary>Gets the command that asks for a new name of the selected view, which Default cannot be given.</summary>
    IRelayCommand RenameCommand { get; }

    /// <summary>Gets the command that asks to confirm removing the selected view, which Default cannot be.</summary>
    IRelayCommand DeleteCommand { get; }

    /// <summary>Reads an account's views and filters by the Default one. Does nothing once they have been read.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>A task that completes when they are read.</returns>
    /// <exception cref="IOException">A file could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Reading a file is not permitted.</exception>
    /// <exception cref="InvalidDataException">A file is damaged.</exception>
    Task Load(string account, CancellationToken cancellation = default);

    /// <summary>Notes that the filters may have changed.</summary>
    void Reconsider();

    /// <summary>Withdraws any question being asked.</summary>
    void Dismiss();

    /// <summary>Forgets the account's views.</summary>
    void Reset();
}

/// <inheritdoc cref="IFilterViews" />
internal sealed partial class FilterViews : ObservableObject, IFilterViews
{
    private readonly IViewHost host;
    private readonly IViewStore store;
    private readonly string defaultName = "Default";
    private string account = string.Empty;
    private SavedViews saved = new();
    private bool isSaving;

    // Tells work begun for one account that another has taken its place.
    private int generation;

    /// <summary>Initializes a new instance of the <see cref="FilterViews"/> class.</summary>
    /// <param name="host">The library whose filters the views keep.</param>
    /// <param name="store">Keeps the views.</param>
    public FilterViews(IViewHost host, IViewStore store)
    {
        this.host = host;
        this.store = store;
        SaveAsCommand = new RelayCommand(AskSaveAs, () => IsFree);
        SaveCommand = new RelayCommand(AskSave, () => IsFree && IsChanged);
        RevertCommand = new RelayCommand(Revert, () => IsFree && IsChanged);
        MakeDefaultCommand = new RelayCommand(MakeDefault, () => IsFree && Name != StartName);
        RenameCommand = new RelayCommand(AskRename, () => IsFree && !IsDefault);
        DeleteCommand = new RelayCommand(AskDelete, () => IsFree && !IsDefault);
        Name = defaultName;
        Offer();
    }

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<IViewChoice> Choices { get; private set; } = [];

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Name { get; private set; }

    /// <inheritdoc />
    public string StartName => saved.Start is string start && saved.Named.Any(x => x.Name == start) ? start : defaultName;

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsChanged { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsLoaded { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial IViewPrompt? Prompt { get; private set; }

    /// <inheritdoc />
    public IRelayCommand SaveAsCommand { get; }

    /// <inheritdoc />
    public IRelayCommand SaveCommand { get; }

    /// <inheritdoc />
    public IRelayCommand RevertCommand { get; }

    /// <inheritdoc />
    public IRelayCommand MakeDefaultCommand { get; }

    /// <inheritdoc />
    public IRelayCommand RenameCommand { get; }

    /// <inheritdoc />
    public IRelayCommand DeleteCommand { get; }

    private bool IsFree => IsLoaded && !isSaving;

    private bool IsDefault => Name == defaultName;

    private FilterSet Current => saved.Named.FirstOrDefault(x => x.Name == Name)?.Filters ?? saved.Default;

    /// <inheritdoc />
    public async Task Load(string account, CancellationToken cancellation = default)
    {
        if (IsLoaded)
        {
            return;
        }

        SavedViews read = await store.Load(account, cancellation);
        cancellation.ThrowIfCancellationRequested();
        this.account = account;
        saved = read;
        IsLoaded = true;

        // What was chosen while the views could not be read is the user's, and stays.
        if (host.HasViewChoices)
        {
            Offer();
            Reconsider();
        }
        else
        {
            Name = StartName;
            Offer();
            host.FilterBy(Current);
            Reconsider();
        }
    }

    /// <inheritdoc />
    public void Reconsider()
    {
        IsChanged = IsLoaded && !Current.IsKeptBy(host);
        SaveAsCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
        RevertCommand.NotifyCanExecuteChanged();
        MakeDefaultCommand.NotifyCanExecuteChanged();
        RenameCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
    }

    /// <inheritdoc />
    public void Dismiss()
        => Prompt = null;

    /// <inheritdoc />
    public void Reset()
    {
        generation++;
        account = string.Empty;
        saved = new();
        isSaving = false;
        IsLoaded = false;
        Name = defaultName;
        Dismiss();
        Offer();
        Reconsider();
    }

    private void Offer()
        => Choices = saved.Named.Select(x => x.Name)
            .Order(StringComparer.CurrentCultureIgnoreCase)
            .Prepend(defaultName)
            .Select(x => new ViewChoice(x, x == Name, x == StartName, () => Choose(x)))
            .ToList<IViewChoice>();

    private void Choose(string name)
    {
        if (!IsFree)
        {
            return;
        }

        Dismiss();
        Name = name;
        Offer();
        Revert();
    }

    private void Revert()
    {
        host.FilterBy(Current);
        Reconsider();
    }

    private void MakeDefault()
    {
        string target = Name;
        _ = Keep(saved with { Start = target == defaultName ? null : target }, target);
    }

    private void AskSaveAs()
        => Ask(
            "Save as new view",
            string.Empty,
            "Save",
            string.Empty,
            name => Refuse(name, null) is string refusal
                ? Task.FromResult<string?>(refusal)
                : Keep(saved with { Named = [.. saved.Named, new() { Name = name, Filters = FilterSet.From(host) }] }, name));

    private void AskSave()
    {
        string target = Name;
        Ask(
            "Save view",
            $"Save the current filters to “{target}”?",
            "Save",
            null,
            _ => Keep(Replace(target, x => x with { Filters = FilterSet.From(host) }), target));
    }

    private void AskRename()
    {
        string target = Name;
        Ask(
            "Rename view",
            string.Empty,
            "Rename",
            target,
            name => Refuse(name, target) is string refusal
                ? Task.FromResult<string?>(refusal)
                : Keep(Renamed(target, name), name));
    }

    private void AskDelete()
    {
        string target = Name;
        Ask(
            "Delete view",
            $"Delete “{target}”?",
            "Delete",
            null,
            // The games are then filtered by Default, so that what is shown is what the selected view says.
            _ => Keep(saved with { Named = saved.Named.Where(x => x.Name != target).ToList(), Start = saved.Start == target ? null : saved.Start }, defaultName, true));
    }

    private void Ask(string title, string message, string confirmText, string? name, Func<string, Task<string?>> confirm)
        => Prompt = new ViewPrompt(title, message, confirmText, name, confirm, Dismiss);

    // Why a view cannot be called this, or null if it can.
    private string? Refuse(string name, string? renamed)
    {
        if (name.Length == 0)
        {
            return "Type a name.";
        }

        bool isTaken = name.Equals(defaultName, StringComparison.CurrentCultureIgnoreCase)
            || saved.Named.Any(x => x.Name != renamed && x.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase));
        return isTaken ? "There is already a view with that name." : null;
    }

    private SavedViews Renamed(string target, string name)
    {
        SavedViews views = Replace(target, x => x with { Name = name });
        return views with { Start = views.Start == target ? name : views.Start };
    }

    private SavedViews Replace(string target, Func<SavedView, SavedView> change)
        => target == defaultName
            ? saved with { Default = change(new() { Name = target, Filters = saved.Default }).Filters }
            : saved with { Named = saved.Named.Select(x => x.Name == target ? change(x) : x).ToList() };

    // Saves, and only then shows the change. Answers why saving failed, or null.
    private async Task<string?> Keep(SavedViews views, string selected, bool isFiltered = false)
    {
        IViewPrompt? asked = Prompt;
        int begun = generation;
        isSaving = true;
        Reconsider();
        try
        {
            // Not canceled by signing out: what the user has chosen should be kept.
            await store.Save(account, views);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            if (begun == generation)
            {
                isSaving = false;
                Reconsider();
            }

            return $"The view could not be saved. {exception.Message}";
        }

        if (begun != generation)
        {
            return null;
        }

        isSaving = false;
        saved = views;
        Name = selected;
        Offer();
        if (Prompt == asked)
        {
            Dismiss();
        }

        if (isFiltered)
        {
            host.FilterBy(Current);
        }

        Reconsider();
        return null;
    }
}
