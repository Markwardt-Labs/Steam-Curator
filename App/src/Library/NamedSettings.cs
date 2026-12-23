namespace Markwardt.SteamCurator;

/// <summary>Named sets of settings of an account, such as its views or its seeds, and which of them is selected.</summary>
internal interface INamedSettings : INotifyPropertyChanged
{
    /// <summary>Gets what one set is called, such as view.</summary>
    string Noun { get; }

    /// <summary>Gets the sets offered, Default first and then the others by name.</summary>
    IReadOnlyList<IViewChoice> Choices { get; }

    /// <summary>Gets the name of the selected set.</summary>
    string Name { get; }

    /// <summary>Gets the name of the default set, which is selected when the app starts and after signing in.</summary>
    string StartName { get; }

    /// <summary>Gets whether what is filtered by is no longer what the selected set holds.</summary>
    bool IsChanged { get; }

    /// <summary>Gets whether the sets have been read, without which none can be selected or changed.</summary>
    bool IsLoaded { get; }

    /// <summary>Gets the question being asked, or null.</summary>
    IViewPrompt? Prompt { get; }

    /// <summary>Gets the command that asks for a name and keeps what is chosen as a new set.</summary>
    IRelayCommand SaveAsCommand { get; }

    /// <summary>Gets the command that asks to confirm replacing what the selected set holds.</summary>
    IRelayCommand SaveCommand { get; }

    /// <summary>Gets the command that chooses what the selected set holds again, discarding unsaved changes.</summary>
    IRelayCommand RevertCommand { get; }

    /// <summary>Gets the command that makes the selected set the default one, which is not asked about and does nothing when it already is.</summary>
    IRelayCommand MakeDefaultCommand { get; }

    /// <summary>Gets the command that asks for a new name of the selected set, which Default cannot be given.</summary>
    IRelayCommand RenameCommand { get; }

    /// <summary>Gets the command that asks to confirm removing the selected set, which Default cannot be.</summary>
    IRelayCommand DeleteCommand { get; }

    /// <summary>Reads an account's sets and chooses the default one. Does nothing once they have been read.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>A task that completes when they are read.</returns>
    /// <exception cref="IOException">A file could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Reading a file is not permitted.</exception>
    /// <exception cref="InvalidDataException">A file is damaged.</exception>
    Task Load(string account, CancellationToken cancellation = default);

    /// <summary>Notes that what is chosen may have changed.</summary>
    void Reconsider();

    /// <summary>Withdraws any question being asked.</summary>
    void Dismiss();

    /// <summary>Forgets the account's sets.</summary>
    void Reset();
}

/// <inheritdoc cref="INamedSettings" />
/// <typeparam name="TSettings">What a set holds.</typeparam>
internal sealed partial class NamedSettings<TSettings> : ObservableObject, INamedSettings
{
    private readonly ISettingsKeeper<TSettings> keeper;
    private readonly string defaultName = "Default";
    private string account = string.Empty;
    private SettingsCollection<TSettings> saved;
    private bool isSaving;

    // Tells work begun for one account that another has taken its place.
    private int generation;

    /// <summary>Initializes a new instance of the <see cref="NamedSettings{TSettings}"/> class.</summary>
    /// <param name="keeper">Knows the kind of settings.</param>
    public NamedSettings(ISettingsKeeper<TSettings> keeper)
    {
        this.keeper = keeper;
        saved = None();
        SaveAsCommand = new RelayCommand(AskSaveAs, () => IsFree);
        SaveCommand = new RelayCommand(AskSave, () => IsFree && IsChanged && !(IsDefault && keeper.IsDefaultFixed));
        RevertCommand = new RelayCommand(Revert, () => IsFree && IsChanged);
        MakeDefaultCommand = new RelayCommand(MakeDefault, () => IsFree && Name != StartName);
        RenameCommand = new RelayCommand(AskRename, () => IsFree && !IsDefault);
        DeleteCommand = new RelayCommand(AskDelete, () => IsFree && !IsDefault);
        Name = defaultName;
        Offer();
    }

    /// <inheritdoc />
    public string Noun => keeper.Noun;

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

    private TSettings Current => saved.Named.Any(x => x.Name == Name) ? saved.Named.First(x => x.Name == Name).Settings : saved.Default;

    /// <inheritdoc />
    public async Task Load(string account, CancellationToken cancellation = default)
    {
        if (IsLoaded)
        {
            return;
        }

        SettingsCollection<TSettings> read = await keeper.Load(account, cancellation);
        cancellation.ThrowIfCancellationRequested();
        this.account = account;
        saved = read;
        IsLoaded = true;

        // What was chosen while the views could not be read is the user's, and stays.
        if (keeper.HasChoices)
        {
            Offer();
            Reconsider();
        }
        else
        {
            Name = StartName;
            Offer();
            keeper.Apply(Current);
            Reconsider();
        }
    }

    /// <inheritdoc />
    public void Reconsider()
    {
        IsChanged = IsLoaded && !keeper.IsKept(Current);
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
        saved = None();
        isSaving = false;
        IsLoaded = false;
        Name = defaultName;
        Dismiss();
        Offer();
        Reconsider();
    }

    // What there is before anything is read.
    private SettingsCollection<TSettings> None()
        => new() { Default = keeper.Initial };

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
        keeper.Apply(Current);
        Reconsider();
    }

    private void MakeDefault()
    {
        string target = Name;
        _ = Keep(saved with { Start = target == defaultName ? null : target }, target);
    }

    private void AskSaveAs()
        => Ask(
            $"Save as new {keeper.Noun}",
            string.Empty,
            "Save",
            string.Empty,
            name => Refuse(name, null) is string refusal
                ? Task.FromResult<string?>(refusal)
                : Keep(saved with { Named = [.. saved.Named, (name, keeper.Capture())] }, name));

    private void AskSave()
    {
        string target = Name;
        Ask(
            $"Save {keeper.Noun}",
            $"Save the current {keeper.Contents} to “{target}”?",
            "Save",
            null,
            _ => Keep(Replaced(target, keeper.Capture()), target));
    }

    private void AskRename()
    {
        string target = Name;
        Ask(
            $"Rename {keeper.Noun}",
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
            $"Delete {keeper.Noun}",
            $"Delete “{target}”?",
            "Delete",
            null,
            // Default is then chosen, so that what is shown is what the selected set says.
            _ => Keep(saved with { Named = saved.Named.Where(x => x.Name != target).ToList(), Start = saved.Start == target ? null : saved.Start }, defaultName, true));
    }

    private void Ask(string title, string message, string confirmText, string? name, Func<string, Task<string?>> confirm)
        => Prompt = new ViewPrompt(title, message, confirmText, name, confirm, Dismiss);

    // Why a set cannot be called this, or null if it can.
    private string? Refuse(string name, string? renamed)
    {
        if (name.Length == 0)
        {
            return "Type a name.";
        }

        bool isTaken = name.Equals(defaultName, StringComparison.CurrentCultureIgnoreCase)
            || saved.Named.Any(x => x.Name != renamed && x.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase));
        return isTaken ? $"There is already a {keeper.Noun} with that name." : null;
    }

    private SettingsCollection<TSettings> Renamed(string target, string name)
        => saved with
        {
            Named = saved.Named.Select(x => x.Name == target ? (name, x.Settings) : x).ToList(),
            Start = saved.Start == target ? name : saved.Start
        };

    private SettingsCollection<TSettings> Replaced(string target, TSettings settings)
        => target == defaultName
            ? saved with { Default = settings }
            : saved with { Named = saved.Named.Select(x => x.Name == target ? (target, settings) : x).ToList() };

    // Saves, and only then shows the change. Answers why saving failed, or null.
    private async Task<string?> Keep(SettingsCollection<TSettings> settings, string selected, bool isApplied = false)
    {
        IViewPrompt? asked = Prompt;
        int begun = generation;
        isSaving = true;
        Reconsider();
        try
        {
            // Not canceled by signing out: what the user has chosen should be kept.
            await keeper.Save(account, settings);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            if (begun == generation)
            {
                isSaving = false;
                Reconsider();
            }

            return $"The {keeper.Noun} could not be saved. {exception.Message}";
        }

        if (begun != generation)
        {
            return null;
        }

        isSaving = false;
        saved = settings;
        Name = selected;
        Offer();
        if (Prompt == asked)
        {
            Dismiss();
        }

        if (isApplied)
        {
            keeper.Apply(Current);
        }

        Reconsider();
        return null;
    }
}
