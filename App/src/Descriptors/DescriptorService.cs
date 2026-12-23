namespace Markwardt.SteamCurator;

/// <summary>
/// Looks after the account's tree of descriptors and what games are found to be like: which games wait to be described, and
/// describing them while that is allowed. Used from one thread, the one its events are raised on.
/// </summary>
internal interface IDescriptorService
{
    /// <summary>Raised when the tree, the settings or how far describing has got change.</summary>
    event Action? Changed;

    /// <summary>Raised with the games whose descriptions or notes have changed.</summary>
    event Action<IReadOnlyList<uint>>? Described;

    /// <summary>Gets or sets what tells of the user's games when changes to the tree are asked for.</summary>
    Func<CancellationToken, Task<TreeEvidence>>? Evidence { get; set; }

    /// <summary>Gets or sets what tells the user's appraisal of a game, or null if there is none.</summary>
    Func<uint, Appraisal?>? Appraised { get; set; }

    /// <summary>Gets whether an account's descriptors have been read.</summary>
    bool IsOpen { get; }

    /// <summary>Gets the tree of descriptors.</summary>
    DescriptorTree Tree { get; }

    /// <summary>Gets the descriptors the AI may not change.</summary>
    IReadOnlySet<int> Locked { get; }

    /// <summary>Gets whether there is a change to the tree to undo.</summary>
    bool CanUndo { get; }

    /// <summary>Gets how the user has set describing.</summary>
    DescribingSettings Settings { get; }

    /// <summary>Gets what games have been found to be like.</summary>
    IReadOnlyDictionary<uint, GameDescription> Descriptions { get; }

    /// <summary>Gets what the user wrote of games.</summary>
    IReadOnlyCollection<GameNote> Notes { get; }

    /// <summary>
    /// Gets how much the user likes or dislikes each descriptor, from -100 to 100, as set by hand or else as their notes say,
    /// leaving out those that are neutral.
    /// </summary>
    IReadOnlyDictionary<int, int> Scores { get; }

    /// <summary>Gets what <see cref="Scores"/> would be with nothing set by hand.</summary>
    IReadOnlyDictionary<int, int> NoteScores { get; }

    /// <summary>Gets the scores set by hand, by descriptor.</summary>
    IReadOnlyDictionary<int, int> SetScores { get; }

    /// <summary>Gets how many games and notes wait, not counting those being worked on.</summary>
    int WaitingCount { get; }

    /// <summary>Gets how many games are being described now.</summary>
    int RunningCount { get; }

    /// <summary>Gets whether the AI is at work.</summary>
    bool IsRunning { get; }

    /// <summary>Gets how many described games have not been checked for every descriptor as it now means.</summary>
    int OutdatedCount { get; }

    /// <summary>Gets why nothing is being described although something waits and it is allowed, or null.</summary>
    string? Problem { get; }

    /// <summary>Gets how far suggesting changes to the tree has got, or null while none are being asked for.</summary>
    ProposalProgress? Proposing { get; }

    /// <summary>Reads an account's descriptors and carries on with what waits.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="country">The two letter country code the store is viewed from.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>A task that completes when they are read.</returns>
    /// <exception cref="IOException">The database could not be used.</exception>
    /// <exception cref="UnauthorizedAccessException">Using the database is not permitted.</exception>
    /// <exception cref="InvalidDataException">What the user made is damaged.</exception>
    Task Open(string account, string country, CancellationToken cancellation = default);

    /// <summary>Stops what is running and forgets the account.</summary>
    void Close();

    /// <summary>Changes how describing is set. Turning it off lets what runs finish and leaves the rest waiting.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when they are kept.</returns>
    Task Configure(DescribingSettings settings, CancellationToken cancellation = default);

    /// <summary>
    /// Has games described that have not been, sooner the more they are wanted. Those wanted for the results shown are also
    /// checked for any descriptor they have not been.
    /// </summary>
    /// <param name="appIds">The games.</param>
    /// <param name="priority">How soon they are wanted.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when they are waiting.</returns>
    Task Want(IReadOnlyList<uint> appIds, QueuePriority priority, CancellationToken cancellation = default);

    /// <summary>Tells how many of the games are waiting or being described.</summary>
    /// <param name="appIds">The games.</param>
    /// <returns>How many.</returns>
    int Pending(IReadOnlyCollection<uint> appIds);

    /// <summary>Has descriptors added to the tree for what picked seeds share that it lacks, once for each set of seeds.</summary>
    /// <param name="seeds">The seeds.</param>
    void Expand(IReadOnlyList<uint> seeds);

    /// <summary>Tells whether the tree is still to be added to for a set of seeds.</summary>
    /// <param name="seeds">The seeds.</param>
    /// <returns>Whether it is being or waiting to be.</returns>
    bool IsExpanding(IReadOnlyList<uint> seeds);

    /// <summary>Gets what the user wrote of a game.</summary>
    /// <param name="appId">The game.</param>
    /// <returns>The note, or null if there is none.</returns>
    GameNote? Note(uint appId);

    /// <summary>Keeps what the user wrote of a game, for the AI to read.</summary>
    /// <param name="appId">The game.</param>
    /// <param name="liked">What they liked.</param>
    /// <param name="disliked">What they disliked.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when it is kept.</returns>
    Task Write(uint appId, string liked, string disliked, CancellationToken cancellation = default);

    /// <summary>
    /// Keeps the note of a game from the AI while it is being written. Writes are still saved, and are told of once it is released.
    /// </summary>
    /// <param name="appId">The game.</param>
    void Hold(uint appId);

    /// <summary>Lets the note of a held game be read, and tells of what was written of it.</summary>
    /// <param name="appId">The game.</param>
    void Release(uint appId);

    /// <summary>Reads how the store listed described games when they were read to be described.</summary>
    /// <param name="appIds">The games.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>Those of the games there is something of.</returns>
    Task<IReadOnlyList<StoreGame>> Listings(IReadOnlyList<uint> appIds, CancellationToken cancellation = default);

    /// <summary>
    /// Asks the AI for changes to the tree without making them: where there is none, for a tree made from the trends in the
    /// user's games, and where there is one, for what those trends call for, or for what the user asked and nothing else.
    /// For a tree and for trends a sample of the games is read first, and whatever is added or redefined is tried on games
    /// before it is returned.
    /// </summary>
    /// <param name="request">What the user asked for, which may be empty.</param>
    /// <param name="cancellation">Abandons the request.</param>
    /// <returns>The changes that could be made.</returns>
    /// <exception cref="SteamStoreException">The store could not be read.</exception>
    /// <exception cref="AiRefusedException">The AI would not answer.</exception>
    /// <exception cref="AiUnavailableException">The AI cannot be used for now.</exception>
    Task<TreeProposal> Propose(string request, CancellationToken cancellation = default);

    /// <summary>
    /// Locks a descriptor, so that the AI suggests no change to it, or unlocks it. It can still be changed by hand, and a
    /// lock is no change to the tree to be undone.
    /// </summary>
    /// <param name="descriptorId">The descriptor.</param>
    /// <param name="isLocked">Whether it is to be locked.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when it is kept.</returns>
    Task Lock(int descriptorId, bool isLocked, CancellationToken cancellation = default);

    /// <summary>
    /// Sets by hand how much a descriptor is liked, which replaces what the notes say of it, or goes back to the notes. Like a
    /// lock, it is no change to the tree to be undone.
    /// </summary>
    /// <param name="descriptorId">The descriptor.</param>
    /// <param name="score">From -100 to 100, or null to go by the notes.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when it is kept.</returns>
    Task SetScore(int descriptorId, int? score, CancellationToken cancellation = default);

    /// <summary>Makes proposed changes to the tree, which can be undone.</summary>
    /// <param name="changes">The changes.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when the tree is kept.</returns>
    Task Accept(IReadOnlyList<TreeChange> changes, CancellationToken cancellation = default);

    /// <summary>Puts the tree back to what it was before the last change not yet undone.</summary>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when the tree is kept.</returns>
    Task Undo(CancellationToken cancellation = default);

    /// <summary>
    /// Empties the tree, which can be undone, and abandons what is being asked of the AI. Games are described again once
    /// there is a tree.
    /// </summary>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when the tree is kept.</returns>
    Task Reset(CancellationToken cancellation = default);

    /// <summary>Counts the games that would have to be checked again after changes.</summary>
    /// <param name="changes">The changes.</param>
    /// <returns>How many.</returns>
    int Affected(IReadOnlyList<TreeChange> changes);

    /// <summary>Has every outdated game checked again, and those the AI declined tried once more.</summary>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when they are waiting.</returns>
    Task Redescribe(CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="store">Keeps what is found.</param>
/// <param name="reader">Reads what games are described from.</param>
/// <param name="ai">Describes games.</param>
/// <param name="clock">Tells when a limit is over.</param>
internal sealed class DescriptorService(IDescriptorStore store, IDossierReader reader, IDescriberAi ai, TimeProvider clock) : IDescriptorService
{
    private readonly int batchSize = 10;
    private readonly int batchesAtOnce = 4;
    private readonly TimeSpan unavailableWait = TimeSpan.FromMinutes(15);
    private readonly TimeSpan storeWait = TimeSpan.FromMinutes(2);
    private readonly int historyLimit = 20;
    private readonly NotePreference preference = new();
    private readonly TreeStudy study = new(reader, ai);
    private readonly List<DescriptorTree> history = [];
    private readonly Dictionary<uint, GameDescription> descriptions = [];
    private readonly Dictionary<uint, GameNote> notes = [];
    private readonly Dictionary<uint, QueuedGame> queue = [];
    private readonly HashSet<uint> running = [];
    private readonly HashSet<int> locked = [];
    private readonly Dictionary<int, int> setScores = [];

    // Games of a batch the AI would not answer, which are asked about one at a time to find the one it was about.
    private readonly HashSet<uint> alone = [];
    private readonly HashSet<string> expanded = [];
    private readonly Dictionary<string, IReadOnlyList<uint>> expansions = [];
    private readonly HashSet<string> expanding = [];
    private readonly HashSet<uint> reading = [];

    // Games whose notes are being written, each with the note as it was before.
    private readonly Dictionary<uint, GameNote?> held = [];
    private int jobs;
    private long order;
    private string? account;
    private string country = "US";
    private DateTimeOffset? pausedUntil;
    private CancellationTokenSource lifetime = new();

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public event Action<IReadOnlyList<uint>>? Described;

    /// <inheritdoc />
    public Func<CancellationToken, Task<TreeEvidence>>? Evidence { get; set; }

    /// <inheritdoc />
    public Func<uint, Appraisal?>? Appraised { get; set; }

    /// <inheritdoc />
    public bool IsOpen => account is not null;

    /// <inheritdoc />
    public DescriptorTree Tree { get; private set; } = new();

    /// <inheritdoc />
    public bool CanUndo => history.Count > 0;

    /// <inheritdoc />
    public DescribingSettings Settings { get; private set; } = new();

    /// <inheritdoc />
    public IReadOnlyDictionary<uint, GameDescription> Descriptions => descriptions;

    /// <inheritdoc />
    public IReadOnlyCollection<GameNote> Notes => notes.Values;

    /// <inheritdoc />
    public IReadOnlySet<int> Locked => locked;

    /// <inheritdoc />
    public IReadOnlyDictionary<int, int> Scores => preference.Score(Tree, notes.Values, x => Appraised?.Invoke(x), setScores);

    /// <inheritdoc />
    public IReadOnlyDictionary<int, int> NoteScores => preference.Score(Tree, notes.Values, x => Appraised?.Invoke(x));

    /// <inheritdoc />
    public IReadOnlyDictionary<int, int> SetScores => setScores;

    /// <inheritdoc />
    public int WaitingCount => queue.Keys.Count(x => !running.Contains(x)) + notes.Values.Count(x => !x.IsRead && !reading.Contains(x.AppId));

    /// <inheritdoc />
    public int RunningCount => running.Count;

    /// <inheritdoc />
    public bool IsRunning => jobs > 0;

    /// <inheritdoc />
    public int OutdatedCount => descriptions.Values.Count(x => IsOutdated(x));

    /// <inheritdoc />
    public string? Problem { get; private set; }

    /// <inheritdoc />
    public ProposalProgress? Proposing { get; private set; }

    /// <inheritdoc />
    public async Task Open(string account, string country, CancellationToken cancellation = default)
    {
        Close();
        CancellationToken closed = lifetime.Token;
        DescriptorState state = await store.Load(account, cancellation);
        closed.ThrowIfCancellationRequested();
        this.account = account;
        this.country = country;
        Tree = state.Tree;
        history.AddRange(state.History);
        locked.UnionWith(state.Locked);
        foreach ((int id, int score) in state.SetScores)
        {
            setScores[id] = score;
        }

        Settings = state.Settings;
        foreach (GameDescription description in state.Descriptions)
        {
            descriptions[description.AppId] = description;
        }

        foreach (GameNote note in state.Notes)
        {
            notes[note.AppId] = note;
        }

        foreach (QueuedGame game in state.Queue)
        {
            queue[game.AppId] = game;
        }

        order = state.Queue.Count == 0 ? 0 : state.Queue.Max(x => x.Order) + 1;
        expanded.UnionWith(state.ExpandedSeeds);
        Changed?.Invoke();
        Described?.Invoke(descriptions.Keys.ToList());
        Pump();
    }

    /// <inheritdoc />
    public void Close()
    {
        lifetime.Cancel();
        lifetime = new();
        account = null;
        Tree = new();
        history.Clear();
        locked.Clear();
        setScores.Clear();
        Settings = new();
        order = 0;
        descriptions.Clear();
        notes.Clear();
        held.Clear();
        queue.Clear();
        Abandon();
        Changed?.Invoke();
    }

    /// <inheritdoc />
    public async Task Configure(DescribingSettings settings, CancellationToken cancellation = default)
    {
        if (account is not string current || settings == Settings)
        {
            return;
        }

        Settings = settings;

        // What stopped describing may not stop it now that the user has had a say.
        pausedUntil = null;
        Problem = null;
        Changed?.Invoke();
        await store.SaveSettings(current, settings, cancellation);
        Pump();
    }

    /// <inheritdoc />
    public async Task Want(IReadOnlyList<uint> appIds, QueuePriority priority, CancellationToken cancellation = default)
    {
        if (account is not string current)
        {
            return;
        }

        List<QueuedGame> added = [];
        foreach (uint appId in appIds.Distinct())
        {
            if (queue.TryGetValue(appId, out QueuedGame? waiting))
            {
                // Wanting a game more moves it up.
                if (priority < waiting.Priority)
                {
                    added.Add(waiting with { Priority = priority, Order = order++ });
                }
            }
            else if (IsWanting(appId, priority))
            {
                added.Add(new() { AppId = appId, Priority = priority, Order = order++ });
            }
        }

        if (added.Count == 0)
        {
            Pump();
            return;
        }

        foreach (QueuedGame game in added)
        {
            queue[game.AppId] = game;
        }

        Changed?.Invoke();
        await store.Enqueue(current, added, cancellation);
        Pump();
    }

    /// <inheritdoc />
    public int Pending(IReadOnlyCollection<uint> appIds)
        => appIds.Count(queue.ContainsKey);

    /// <inheritdoc />
    public void Expand(IReadOnlyList<uint> seeds)
    {
        string key = Key(seeds);
        if (account is null || seeds.Count == 0 || expanded.Contains(key) || !expansions.TryAdd(key, seeds.ToList()))
        {
            return;
        }

        Changed?.Invoke();
        Pump();
    }

    /// <inheritdoc />
    public bool IsExpanding(IReadOnlyList<uint> seeds)
        => expansions.ContainsKey(Key(seeds));

    /// <inheritdoc />
    public GameNote? Note(uint appId)
        => notes.GetValueOrDefault(appId);

    /// <inheritdoc />
    public async Task<IReadOnlyList<StoreGame>> Listings(IReadOnlyList<uint> appIds, CancellationToken cancellation = default)
        => account is string current ? (await store.LoadDossiers(current, appIds, cancellation)).Values.Select(x => x.Game).ToList() : [];

    /// <inheritdoc />
    public async Task Lock(int descriptorId, bool isLocked, CancellationToken cancellation = default)
    {
        if (account is not string current || !(isLocked ? locked.Add(descriptorId) : locked.Remove(descriptorId)))
        {
            return;
        }

        Changed?.Invoke();
        await store.SaveLocked(current, locked.Order().ToList(), cancellation);
    }

    /// <inheritdoc />
    public async Task SetScore(int descriptorId, int? score, CancellationToken cancellation = default)
    {
        int? wanted = score is int value ? Math.Clamp(value, -100, 100) : null;
        int? had = setScores.TryGetValue(descriptorId, out int old) ? old : null;
        if (account is not string current || wanted == had)
        {
            return;
        }

        if (wanted is int kept)
        {
            setScores[descriptorId] = kept;
        }
        else
        {
            setScores.Remove(descriptorId);
        }

        Changed?.Invoke();

        // The order of what was suggested goes by the scores.
        Described?.Invoke([]);
        await store.SaveSetScores(current, new Dictionary<int, int>(setScores), cancellation);
    }

    /// <inheritdoc />
    public async Task Write(uint appId, string liked, string disliked, CancellationToken cancellation = default)
    {
        if (account is not string current)
        {
            return;
        }

        liked = liked.Trim();
        disliked = disliked.Trim();
        GameNote? old = notes.GetValueOrDefault(appId);
        if (liked == (old?.Liked ?? string.Empty) && disliked == (old?.Disliked ?? string.Empty))
        {
            return;
        }

        // Written back to what it was before it was held, it keeps what was made of it and need not be read again.
        GameNote note = held.GetValueOrDefault(appId) is GameNote before && before.Liked == liked && before.Disliked == disliked
            ? before
            : new() { AppId = appId, Liked = liked, Disliked = disliked };
        if (note.IsEmpty)
        {
            notes.Remove(appId);
        }
        else
        {
            notes[appId] = note;
        }

        if (!held.ContainsKey(appId))
        {
            Changed?.Invoke();
            Described?.Invoke([appId]);
        }

        await store.SaveNote(current, note, cancellation);
        Pump();
    }

    /// <inheritdoc />
    public void Hold(uint appId)
        => held.TryAdd(appId, notes.GetValueOrDefault(appId));

    /// <inheritdoc />
    public void Release(uint appId)
    {
        if (held.Remove(appId))
        {
            Changed?.Invoke();
            Described?.Invoke([appId]);
            Pump();
        }
    }

    /// <inheritdoc />
    public async Task<TreeProposal> Propose(string request, CancellationToken cancellation = default)
    {
        if (account is not string current)
        {
            return new();
        }

        request = request.Trim();
        try
        {
            Report(new() { Stage = ProposalStage.Reading });
            TreeEvidence evidence = await Gather(cancellation) with { Marks = notes.Values.SelectMany(x => x.Marks.Distinct()).ToList(), Locked = locked.Order().ToList(), SetScores = setScores.Where(x => Tree.Find(x.Key) is not null).ToDictionary() };

            // A request says what is wanted of a tree there is, so the games need not be read to work that out.
            StudiedEvidence studied = await study.Study(
                current, country, Settings.Provider, Tree, evidence, request.Length == 0 || Tree.Descriptors.Count == 0, notes.Keys.ToList(), descriptions.Values.ToList(), Report, cancellation);
            Report(new() { Stage = ProposalStage.Suggesting });
            IReadOnlyList<TreeChange> changes = await ai.Revise(Settings.Provider, Tree, studied.Evidence, request, cancellation);

            // Only the user takes out what their own notes speak of or what they gave a score: trends alone never suggest it.
            if (request.Length == 0)
            {
                HashSet<int> noted = [.. evidence.Marks.Select(x => x.DescriptorId), .. evidence.SetScores.Keys];
                changes = changes.Where(x => x.Kind != TreeChangeKind.Remove || !noted.Contains(x.Id)).ToList();
            }

            // Told not to is not enough, and a descriptor may have been locked while the AI was thinking. Merging into one would
            // change what it has as much as merging it away.
            changes = changes
                .Where(x => x.Kind == TreeChangeKind.Add || (!locked.Contains(x.Id) && !(x.Kind == TreeChangeKind.Merge && locked.Contains(x.IntoId))))
                .ToList();
            IReadOnlyList<TreeChange> made = Tree.Apply(changes).Made;
            string? problem = null;
            try
            {
                made = await study.Try(current, country, Settings.Provider, Tree, made, studied, descriptions.Values.ToList(), Report, cancellation);
            }
            catch (Exception exception) when (exception is AiUnavailableException or SteamStoreException)
            {
                // What was suggested took long to make, and is still worth seeing.
                problem = $"The suggestions could not be tried on games. {exception.Message}";
            }

            return new() { Changes = made.Select(x => x.Kind == TreeChangeKind.Add ? x with { Id = 0 } : x).ToList(), Problem = problem };
        }
        finally
        {
            Report(null);
        }
    }

    /// <inheritdoc />
    public async Task Accept(IReadOnlyList<TreeChange> changes, CancellationToken cancellation = default)
    {
        if (account is not string current)
        {
            return;
        }

        (DescriptorTree tree, IReadOnlyList<TreeChange> made) = Tree.Apply(changes);
        if (made.Count == 0)
        {
            return;
        }

        DescriptorTree before = Tree;
        Remember();
        Tree = tree;
        Changed?.Invoke();
        await store.SaveTree(current, Tree, history, cancellation);
        await Fold(current, made, cancellation);

        // A tree made where there was none shares no number with what notes were read by.
        if (before.Descriptors.Count == 0)
        {
            await Reread(current, before, cancellation);
        }

        Pump();
    }

    /// <inheritdoc />
    public async Task Undo(CancellationToken cancellation = default)
    {
        if (account is not string current || history.Count == 0)
        {
            return;
        }

        // Numbers given since are not given again, as games were rated under them.
        DescriptorTree before = Tree;
        Tree = history[^1] with { NextId = Tree.NextId, Version = Tree.Version + 1 };
        history.RemoveAt(history.Count - 1);
        Changed?.Invoke();
        Described?.Invoke([]);
        await store.SaveTree(current, Tree, history, cancellation);
        await Reread(current, before, cancellation);
        Pump();
    }

    /// <inheritdoc />
    public async Task Reset(CancellationToken cancellation = default)
    {
        if (account is not string current || Tree.Descriptors.Count == 0)
        {
            return;
        }

        // What is under way was asked of the tree being given up.
        lifetime.Cancel();
        lifetime = new();
        Abandon();
        Remember();
        Tree = new() { NextId = Tree.NextId, Version = Tree.Version + 1 };
        Changed?.Invoke();
        Described?.Invoke([]);
        await store.SaveTree(current, Tree, history, cancellation);
        await store.SaveExpandedSeeds(current, [], cancellation);
    }

    /// <inheritdoc />
    public int Affected(IReadOnlyList<TreeChange> changes)
    {
        // Renaming, moving and taking out ask nothing new of a game.
        bool asksAnew = changes.Any(x => x.Kind is TreeChangeKind.Add or TreeChangeKind.Redefine);
        return asksAnew ? descriptions.Values.Count(x => x.RefusedAt is null) : 0;
    }

    /// <inheritdoc />
    public async Task Redescribe(CancellationToken cancellation = default)
    {
        if (account is not string current)
        {
            return;
        }

        List<uint> outdated = descriptions.Values.Where(x => x.RefusedAt is not null || IsOutdated(x)).Select(x => x.AppId).ToList();
        List<GameDescription> retried = [];
        foreach (uint appId in outdated.Where(x => descriptions[x].RefusedAt is not null))
        {
            descriptions[appId] = descriptions[appId] with { RefusedAt = null };
            retried.Add(descriptions[appId]);
        }

        await store.SaveDescriptions(current, retried, cancellation);
        List<QueuedGame> added = outdated.Where(x => !queue.ContainsKey(x))
            .Select(x => new QueuedGame { AppId = x, Priority = QueuePriority.Library, Order = order++ })
            .ToList();
        foreach (QueuedGame game in added)
        {
            queue[game.AppId] = game;
        }

        Changed?.Invoke();
        await store.Enqueue(current, added, cancellation);
        Pump();
    }

    private string Key(IReadOnlyList<uint> seeds)
        => string.Join(',', seeds.Order());

    // Forgets everything about what was running or about to.
    private void Abandon()
    {
        Problem = null;
        pausedUntil = null;
        jobs = 0;
        running.Clear();
        alone.Clear();
        expanded.Clear();
        expansions.Clear();
        expanding.Clear();
        reading.Clear();
    }

    private void Remember()
    {
        history.Add(Tree);
        if (history.Count > historyLimit)
        {
            history.RemoveAt(0);
        }
    }

    // A note none of whose marks are in the tree any more, because the tree was swapped for another, is read again.
    private async Task Reread(string current, DescriptorTree before, CancellationToken cancellation = default)
    {
        List<GameNote> lost = notes.Values
            .Where(x => x.IsRead && x.Marks.Count > 0 && Tree.Descriptors.Count > 0 && x.Marks.All(mark => Tree.Find(mark.DescriptorId) is null))
            .Where(x => before.Descriptors.Count == 0 || x.Marks.Any(mark => before.Find(mark.DescriptorId) is not null))
            .ToList();
        foreach (GameNote note in lost)
        {
            notes[note.AppId] = note with { Marks = [], IsRead = false };
            await store.SaveNote(current, notes[note.AppId], cancellation);
        }
    }

    private IEnumerable<Descriptor> Contents => Tree.Descriptors.Where(x => x.Kind == DescriptorKind.Content);

    private bool IsOutdated(GameDescription description)
        => description.RefusedAt is null && Contents.Any(x => !description.IsChecked(x));

    // What is wanted now must be checked for everything, judgments too. Otherwise a game is only described once, and
    // checking it again waits for the user to ask.
    private bool IsWanting(uint appId, QueuePriority priority)
    {
        if (!descriptions.TryGetValue(appId, out GameDescription? description))
        {
            return true;
        }

        return description.RefusedAt is null && priority == QueuePriority.Results && Tree.Descriptors.Any(x => !description.IsChecked(x));
    }

    private async Task<TreeEvidence> Gather(CancellationToken cancellation = default)
        => Evidence is null ? new() : await Evidence(cancellation);

    // Starts as many jobs as there is room for: what the user wrote first, then what picked seeds add to the tree, and then
    // the games.
    private void Pump()
    {
        while (account is not null && Settings.IsAllowed && jobs < batchesAtOnce && (pausedUntil is null || clock.GetUtcNow() >= pausedUntil))
        {
            if (Next() is not Func<string, CancellationToken, Task> job)
            {
                return;
            }

            jobs++;
            _ = Run(job, account, lifetime.Token);
        }
    }

    private Func<string, CancellationToken, Task>? Next()
    {
        // Nothing is described before the user has made a tree to describe it by.
        if (Tree.Descriptors.Count == 0)
        {
            return null;
        }

        // Notes are read one at a time and before anything else, so that what is said of one game can be given the same
        // descriptor when it is said of the next, and games are asked about what the notes add.
        if (reading.Count > 0)
        {
            return null;
        }

        if (notes.Values.FirstOrDefault(x => !x.IsRead && !held.ContainsKey(x.AppId)) is GameNote note)
        {
            reading.Add(note.AppId);
            return (current, cancellation) => ReadNote(current, note, cancellation);
        }

        if (expansions.FirstOrDefault(x => !expanding.Contains(x.Key)) is { Key: string key, Value: IReadOnlyList<uint> seeds })
        {
            expanding.Add(key);
            return (current, cancellation) => Expand(current, key, seeds, cancellation);
        }

        // Games wait for the descriptors their seeds add, so that they are not asked about twice.
        if (expansions.Count > 0)
        {
            return null;
        }

        List<QueuedGame> waiting = queue.Values.Where(x => !running.Contains(x.AppId)).OrderBy(x => x.Priority).ThenBy(x => x.Order).ToList();
        if (waiting.Count == 0)
        {
            return null;
        }

        QueuePriority priority = waiting[0].Priority;
        List<uint> batch = alone.Contains(waiting[0].AppId)
            ? [waiting[0].AppId]
            : waiting.Where(x => x.Priority == priority && !alone.Contains(x.AppId)).Take(batchSize).Select(x => x.AppId).ToList();
        running.UnionWith(batch);
        return (current, cancellation) => Describe(current, batch, priority, cancellation);
    }

    private async Task Run(Func<string, CancellationToken, Task> job, string current, CancellationToken cancellation = default)
    {
        Changed?.Invoke();
        try
        {
            await job(current, cancellation);
            if (!cancellation.IsCancellationRequested)
            {
                Problem = null;
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (AiUnavailableException exception) when (!cancellation.IsCancellationRequested)
        {
            Pause(exception.Message, exception.Until ?? clock.GetUtcNow() + unavailableWait);
        }
        catch (SteamStoreException exception) when (!cancellation.IsCancellationRequested)
        {
            Pause(exception.Message, clock.GetUtcNow() + storeWait);
        }
        catch (Exception exception) when (!cancellation.IsCancellationRequested)
        {
            // The last line of defense: nothing waits on a job, so a failure would otherwise go unseen and be repeated at once.
            Pause($"Describing failed. {exception.Message}", clock.GetUtcNow() + unavailableWait);
        }

        if (cancellation.IsCancellationRequested)
        {
            return;
        }

        jobs--;
        Changed?.Invoke();
        Pump();
    }

    private void Report(ProposalProgress? progress)
    {
        Proposing = progress;
        Changed?.Invoke();
    }

    private void Pause(string problem, DateTimeOffset until)
    {
        Problem = problem;
        pausedUntil = until;
        _ = Resume(until, lifetime.Token);
    }

    private async Task Resume(DateTimeOffset at, CancellationToken cancellation = default)
    {
        try
        {
            TimeSpan wait = at - clock.GetUtcNow();
            await Task.Delay(wait > TimeSpan.Zero ? wait : TimeSpan.Zero, clock, cancellation);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        // A later pause has its own wait.
        if (pausedUntil == at)
        {
            pausedUntil = null;
            Pump();
        }
    }

    private async Task Describe(string current, List<uint> batch, QueuePriority priority, CancellationToken cancellation = default)
    {
        try
        {
            IReadOnlyDictionary<uint, GameDossier> dossiers = await reader.Read(current, batch, country, cancellation);
            cancellation.ThrowIfCancellationRequested();

            // How well a game does something is only judged of the games the user is looking at, as it costs more.
            bool isJudging = priority <= QueuePriority.Opened;
            DescriptorTree tree = Tree;
            List<GameDossier> games = batch.Where(dossiers.ContainsKey).Select(x => dossiers[x]).ToList();
            List<Descriptor> asked = tree.Descriptors
                .Where(x => (isJudging || x.Kind == DescriptorKind.Content) && games.Any(game => !(descriptions.GetValueOrDefault(game.Game.AppId)?.IsChecked(x) ?? false)))
                .ToList();
            IReadOnlyList<GameReading> readings = [];
            if (games.Count > 0 && asked.Count > 0)
            {
                try
                {
                    readings = await ai.Describe(Settings.Provider, asked, games, cancellation);
                }
                catch (AiRefusedException) when (batch.Count > 1)
                {
                    alone.UnionWith(batch);
                    return;
                }
                catch (AiRefusedException)
                {
                    readings = [new() { AppId = batch[0], IsDeclined = true }];
                }
            }

            cancellation.ThrowIfCancellationRequested();
            List<GameDescription> found = [];
            foreach (GameReading reading in readings)
            {
                GameDescription old = descriptions.GetValueOrDefault(reading.AppId) ?? new() { AppId = reading.AppId };
                Dictionary<int, DescriptorRating> ratings = new(old.Ratings);
                if (!reading.IsDeclined)
                {
                    foreach (Descriptor descriptor in asked)
                    {
                        ratings[descriptor.Id] = new(reading.Levels.GetValueOrDefault(descriptor.Id, DescriptorLevel.Absent), descriptor.Revision);
                    }
                }

                GameDescription description = old with { Ratings = ratings, RefusedAt = reading.IsDeclined ? tree.Version : null };
                descriptions[reading.AppId] = description;
                found.Add(description);
            }

            // Games the store knows nothing of, and those with nothing left to ask, are done with. Ones left out of the answer wait.
            List<uint> done = batch.Where(x => !dossiers.ContainsKey(x) || asked.Count == 0 || found.Any(description => description.AppId == x)).ToList();
            foreach (uint appId in done)
            {
                queue.Remove(appId);
                alone.Remove(appId);
            }

            await store.SaveDescriptions(current, found, cancellation);
            await store.Dequeue(current, done, cancellation);
            Described?.Invoke(found.Select(x => x.AppId).ToList());

            // Left out of every answer, a game would be asked about for ever.
            if (done.Count == 0)
            {
                throw new AiUnavailableException("The AI left out the games it was asked about.");
            }
        }
        finally
        {
            if (!cancellation.IsCancellationRequested)
            {
                running.ExceptWith(batch);
            }
        }
    }

    private async Task Expand(string current, string key, IReadOnlyList<uint> seeds, CancellationToken cancellation = default)
    {
        try
        {
            IReadOnlyDictionary<uint, GameDossier> dossiers = await reader.Read(current, seeds, country, cancellation);
            IReadOnlyList<TreeChange> added = [];
            try
            {
                added = await ai.Expand(Settings.Provider, Tree, seeds.Where(dossiers.ContainsKey).Select(x => dossiers[x]).ToList(), seeds.Select(Note).OfType<GameNote>().Select(x => (x, Appraised?.Invoke(x.AppId))).ToList(), cancellation);
            }
            catch (AiRefusedException)
            {
                // The seeds are then matched by what the tree already has.
            }

            cancellation.ThrowIfCancellationRequested();
            await Grow(current, added, cancellation);
            expanded.Add(key);
            expansions.Remove(key);
            await store.SaveExpandedSeeds(current, expanded.ToList(), cancellation);
        }
        finally
        {
            if (!cancellation.IsCancellationRequested)
            {
                expanding.Remove(key);
            }
        }
    }

    // Additions made along the way are also in the tree that can be returned to, so that undoing keeps them.
    private async Task<IReadOnlyList<TreeChange>> Grow(string current, IReadOnlyList<TreeChange> added, CancellationToken cancellation = default)
    {
        (DescriptorTree tree, IReadOnlyList<TreeChange> made) = Tree.Apply(added);
        if (made.Count == 0)
        {
            return made;
        }

        // Back to where the tree was last empty, as what came before that is another tree.
        List<Descriptor> grown = tree.Descriptors.Where(x => made.Any(change => change.Id == x.Id)).ToList();
        for (int i = history.Count - 1; i >= 0 && history[i].Descriptors.Count > 0; i--)
        {
            history[i] = history[i] with
            {
                Descriptors = [.. history[i].Descriptors, .. grown.Where(x => !history[i].Descriptors.Any(had => had.Name.Equals(x.Name, StringComparison.OrdinalIgnoreCase)))],
                NextId = tree.NextId
            };
        }

        Tree = tree;
        await store.SaveTree(current, Tree, history, cancellation);
        return made;
    }

    private async Task ReadNote(string current, GameNote note, CancellationToken cancellation = default)
    {
        try
        {
            IReadOnlyDictionary<uint, GameDossier> dossiers = await reader.Read(current, [note.AppId], country, cancellation);
            IReadOnlyList<NoteFinding> findings = [];
            if (dossiers.TryGetValue(note.AppId, out GameDossier? dossier))
            {
                try
                {
                    findings = await ai.ReadNote(Settings.Provider, Tree, dossier, note, cancellation);
                }
                catch (AiRefusedException)
                {
                    // The note is kept and counts for nothing.
                }
            }

            cancellation.ThrowIfCancellationRequested();
            await Grow(current, findings.Select(x => x.Added).OfType<TreeChange>().ToList(), cancellation);

            // Changed meanwhile, it is read again.
            if (notes.GetValueOrDefault(note.AppId) != note)
            {
                return;
            }

            List<NoteMark> marks = findings
                .Select(x => (x.IsLiked, Id: x.Added is null ? x.DescriptorId : Tree.Descriptors.FirstOrDefault(d => d.Name.Equals(x.Added.Name.Trim(), StringComparison.OrdinalIgnoreCase))?.Id ?? 0))
                .Where(x => Tree.Find(x.Id) is not null)
                .Select(x => new NoteMark { DescriptorId = x.Id, IsLiked = x.IsLiked })
                .Distinct()
                .ToList();
            GameNote read = note with { Marks = marks, IsRead = true };
            notes[note.AppId] = read;
            await store.SaveNote(current, read, cancellation);
            Described?.Invoke([note.AppId]);
        }
        finally
        {
            if (!cancellation.IsCancellationRequested)
            {
                reading.Remove(note.AppId);
            }
        }
    }

    // A descriptor folded into another takes along what games were found to have and what notes said of it.
    private async Task Fold(string current, IReadOnlyList<TreeChange> made, CancellationToken cancellation = default)
    {
        List<TreeChange> merges = made.Where(x => x.Kind == TreeChangeKind.Merge).ToList();
        bool isScoreMoved = false;
        foreach (TreeChange merge in merges)
        {
            // A score set on the descriptor that stays is the newer word on it.
            if (setScores.TryGetValue(merge.Id, out int score))
            {
                isScoreMoved |= setScores.TryAdd(merge.IntoId, score);
            }
        }

        if (isScoreMoved)
        {
            await store.SaveSetScores(current, new Dictionary<int, int>(setScores), cancellation);
        }

        List<GameDescription> changed = [];
        foreach (GameDescription description in descriptions.Values.ToList())
        {
            Dictionary<int, DescriptorRating> ratings = new(description.Ratings);
            bool isChanged = false;
            foreach (TreeChange merge in merges)
            {
                if (ratings.TryGetValue(merge.Id, out DescriptorRating moved) && Tree.Find(merge.IntoId) is Descriptor into
                    && ratings.TryGetValue(into.Id, out DescriptorRating kept) && moved.Level > kept.Level)
                {
                    ratings[into.Id] = kept with { Level = moved.Level };
                    isChanged = true;
                }
            }

            if (isChanged)
            {
                descriptions[description.AppId] = description with { Ratings = ratings };
                changed.Add(descriptions[description.AppId]);
            }
        }

        await store.SaveDescriptions(current, changed, cancellation);
        foreach (GameNote note in notes.Values.ToList())
        {
            if (note.Marks.Any(x => merges.Any(merge => merge.Id == x.DescriptorId)))
            {
                notes[note.AppId] = note with
                {
                    Marks = note.Marks.Select(x => merges.FirstOrDefault(merge => merge.Id == x.DescriptorId) is TreeChange merge ? x with { DescriptorId = merge.IntoId } : x).ToList()
                };
                await store.SaveNote(current, notes[note.AppId], cancellation);
            }
        }

        Described?.Invoke([]);
    }
}
