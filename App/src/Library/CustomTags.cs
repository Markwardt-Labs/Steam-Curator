namespace Markwardt.SteamCurator;

/// <summary>The account's custom tags: making, renaming and deleting them, and giving them to games.</summary>
internal interface ICustomTags : INotifyPropertyChanged
{
    /// <summary>Raised when the tags, or which games have them, have been read or changed.</summary>
    event Action? Changed;

    /// <summary>Gets whether the tags have been read, without which none can be changed.</summary>
    bool IsLoaded { get; }

    /// <summary>Gets the tags by name.</summary>
    IReadOnlyList<CustomTag> All { get; }

    /// <summary>Gets the games that have any tag.</summary>
    IReadOnlyCollection<uint> Games { get; }

    /// <summary>Gets the question being asked, or null.</summary>
    IViewPrompt? Prompt { get; }

    /// <summary>Gets the command that asks for the name of a new tag.</summary>
    IRelayCommand CreateCommand { get; }

    /// <summary>Gets a game's tags.</summary>
    /// <param name="appId">The game.</param>
    /// <returns>The tags by name.</returns>
    IReadOnlyList<CustomTag> Of(uint appId);

    /// <summary>Asks for the name of a new tag.</summary>
    /// <param name="appId">A game to give it to, or null for none.</param>
    void AskCreate(uint? appId);

    /// <summary>Asks for a new name of a tag.</summary>
    /// <param name="tag">The tag.</param>
    void AskRename(CustomTag tag);

    /// <summary>Asks to confirm deleting a tag, which takes it from every game.</summary>
    /// <param name="tag">The tag.</param>
    void AskDelete(CustomTag tag);

    /// <summary>Gives a game a tag, or takes it away if the game has it.</summary>
    /// <param name="tagId">The tag.</param>
    /// <param name="appId">The game.</param>
    /// <returns>Why the change could not be saved, or null.</returns>
    Task<string?> Toggle(int tagId, uint appId);

    /// <summary>Reads an account's tags. Does nothing once they have been read.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>A task that completes when they are read.</returns>
    /// <exception cref="IOException">The file could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Reading the file is not permitted.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    Task Load(string account, CancellationToken cancellation = default);

    /// <summary>Withdraws any question being asked.</summary>
    void Dismiss();

    /// <summary>Forgets the account's tags, without raising <see cref="Changed"/>.</summary>
    void Reset();
}

/// <inheritdoc cref="ICustomTags" />
internal sealed partial class CustomTags : ObservableObject, ICustomTags
{
    private readonly ICustomTagStore store;

    // Changes are made one at a time, each to what the one before it left.
    private readonly SemaphoreSlim gate = new(1, 1);
    private string account = string.Empty;
    private CustomTagSet saved = new();

    // Tells work begun for one account that another has taken its place.
    private int generation;

    /// <summary>Initializes a new instance of the <see cref="CustomTags"/> class.</summary>
    /// <param name="store">Keeps the tags.</param>
    public CustomTags(ICustomTagStore store)
    {
        this.store = store;
        CreateCommand = new RelayCommand(() => AskCreate(null), () => IsLoaded);
    }

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsLoaded { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<CustomTag> All { get; private set; } = [];

    /// <inheritdoc />
    [ObservableProperty]
    public partial IViewPrompt? Prompt { get; private set; }

    /// <inheritdoc />
    public IReadOnlyCollection<uint> Games => saved.Games.Keys.ToList();

    /// <inheritdoc />
    public IRelayCommand CreateCommand { get; }

    /// <inheritdoc />
    public IReadOnlyList<CustomTag> Of(uint appId)
        => saved.Games.TryGetValue(appId, out IReadOnlyList<int>? ids) ? All.Where(x => ids.Contains(x.Id)).ToList() : [];

    /// <inheritdoc />
    public void AskCreate(uint? appId)
    {
        if (IsLoaded)
        {
            Ask(
                "New tag",
                string.Empty,
                "Create",
                string.Empty,
                name => Refuse(name, null) is string refusal ? Task.FromResult<string?>(refusal) : Keep(x => Create(x, name, appId)));
        }
    }

    /// <inheritdoc />
    public void AskRename(CustomTag tag)
        => Ask(
            "Rename tag",
            string.Empty,
            "Rename",
            tag.Name,
            name => Refuse(name, tag.Id) is string refusal
                ? Task.FromResult<string?>(refusal)
                : Keep(x => x with { Tags = x.Tags.Select(other => other.Id == tag.Id ? other with { Name = name } : other).ToList() }));

    /// <inheritdoc />
    public void AskDelete(CustomTag tag)
    {
        int games = saved.Games.Values.Count(x => x.Contains(tag.Id));
        string from = games switch
        {
            0 => string.Empty,
            1 => " It will be removed from 1 game.",
            _ => $" It will be removed from {games} games."
        };
        Ask("Delete tag", $"Delete “{tag.Name}”?{from}", "Delete", null, _ => Keep(x => Delete(x, tag.Id)));
    }

    /// <inheritdoc />
    public async Task<string?> Toggle(int tagId, uint appId)
        => IsLoaded ? await Edit(x => Flip(x, tagId, appId)) : null;

    /// <inheritdoc />
    public async Task Load(string account, CancellationToken cancellation = default)
    {
        if (IsLoaded)
        {
            return;
        }

        CustomTagSet read = await store.Load(account, cancellation);
        cancellation.ThrowIfCancellationRequested();
        this.account = account;
        IsLoaded = true;
        CreateCommand.NotifyCanExecuteChanged();
        Show(read);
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
        All = [];
        IsLoaded = false;
        CreateCommand.NotifyCanExecuteChanged();
        Dismiss();
    }

    private void Show(CustomTagSet set)
    {
        saved = set;
        All = set.Tags.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        Changed?.Invoke();
    }

    private void Ask(string title, string message, string confirmText, string? name, Func<string, Task<string?>> confirm)
        => Prompt = new ViewPrompt(title, message, confirmText, name, confirm, Dismiss);

    // Why a tag cannot be called this, or null if it can.
    private string? Refuse(string name, int? renamed)
    {
        if (name.Length == 0)
        {
            return "Type a name.";
        }

        return saved.Tags.Any(x => x.Id != renamed && x.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase))
            ? "There is already a tag with that name."
            : null;
    }

    private CustomTagSet Create(CustomTagSet set, string name, uint? appId)
    {
        // Checked against the tags as well, in case the file was edited by hand.
        int id = Math.Max(set.NextId, set.Tags.Select(x => x.Id + 1).DefaultIfEmpty(1).Max());
        CustomTagSet created = set with { Tags = [.. set.Tags, new() { Id = id, Name = name }], NextId = id + 1 };
        return appId is uint game ? Flip(created, id, game) : created;
    }

    private CustomTagSet Delete(CustomTagSet set, int tagId)
        => set with
        {
            Tags = set.Tags.Where(x => x.Id != tagId).ToList(),
            Games = set.Games
                .Select(x => (x.Key, Ids: (IReadOnlyList<int>)x.Value.Where(id => id != tagId).ToList()))
                .Where(x => x.Ids.Count > 0)
                .ToDictionary(x => x.Key, x => x.Ids)
        };

    private CustomTagSet Flip(CustomTagSet set, int tagId, uint appId)
    {
        // A tag deleted while this change waited its turn is not given to anything.
        if (!set.Tags.Any(x => x.Id == tagId))
        {
            return set;
        }

        Dictionary<uint, IReadOnlyList<int>> games = new(set.Games);
        IReadOnlyList<int> had = games.GetValueOrDefault(appId) ?? [];
        List<int> has = had.Contains(tagId) ? had.Where(x => x != tagId).ToList() : [.. had, tagId];
        if (has.Count > 0)
        {
            games[appId] = has;
        }
        else
        {
            games.Remove(appId);
        }

        return set with { Games = games };
    }

    private async Task<string?> Keep(Func<CustomTagSet, CustomTagSet> change)
    {
        IViewPrompt? asked = Prompt;
        if (await Edit(change) is string failure)
        {
            return $"The tag could not be saved. {failure}";
        }

        if (Prompt == asked)
        {
            Dismiss();
        }

        return null;
    }

    // Saves a change, and only then shows it. Answers why saving failed, or null.
    private async Task<string?> Edit(Func<CustomTagSet, CustomTagSet> change)
    {
        int begun = generation;
        string target = account;

        // Neither this nor the save is canceled by signing out: what the user has chosen should be kept.
        await gate.WaitAsync();
        try
        {
            // What there is to change belongs to another account by now.
            if (begun != generation)
            {
                return null;
            }

            CustomTagSet changed = change(saved);
            await store.Save(target, changed);
            if (begun == generation)
            {
                Show(changed);
            }

            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return begun == generation ? exception.Message : null;
        }
        finally
        {
            gate.Release();
        }
    }
}
