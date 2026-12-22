namespace Markwardt.SteamCurator.Tests;

public sealed class DescriptorStoreTests : IDisposable
{
    private readonly TestStorage storage = new();
    private readonly DescriptorStore store;

    public DescriptorStoreTests()
        => store = new(storage.Databases());

    [Fact]
    public async Task AnAccountStartsWithNothing()
    {
        DescriptorState state = await Load();

        Assert.Empty(state.Tree.Descriptors);
        Assert.Empty(state.Locked);
        Assert.Empty(state.SetScores);
        Assert.Empty(state.History);
        Assert.False(state.Settings.IsAllowed);
        Assert.Equal(PromptProvider.Claude, state.Settings.Provider);
        Assert.Empty(state.Descriptions);
        Assert.Empty(state.Notes);
        Assert.Empty(state.Queue);
        Assert.Empty(state.ExpandedSeeds);
    }

    [Fact]
    public async Task KeepsEverythingBetweenRuns()
    {
        DescriptorTree tree = new() { Descriptors = [new() { Id = 1, Name = "Gore", Definition = "Has gore.", Kind = DescriptorKind.Judgment }], NextId = 2, Version = 3 };
        await store.SaveTree("user", tree, [new(), tree with { Version = 2 }], Cancellation);
        await store.SaveSettings("user", new() { Provider = PromptProvider.Codex, IsAllowed = true }, Cancellation);
        await store.SaveLocked("user", [1, 4], Cancellation);
        await store.SaveSetScores("user", new Dictionary<int, int> { [1] = -33, [4] = 0 }, Cancellation);
        await store.SaveDescriptions("user", [new() { AppId = 5, Ratings = new Dictionary<int, DescriptorRating> { [1] = new(DescriptorLevel.Prominent, 1) } }, new() { AppId = 6, RefusedAt = 3 }], Cancellation);
        await store.SaveNote("user", new() { AppId = 5, Liked = "Blood", IsRead = true, Marks = [new() { DescriptorId = 1, IsLiked = true }] }, Cancellation);
        await store.Enqueue("user", [new() { AppId = 7, Priority = QueuePriority.Seen, Order = 1 }, new() { AppId = 8, Priority = QueuePriority.Results, Order = 2 }], Cancellation);
        await store.Enqueue("user", [new() { AppId = 7, Priority = QueuePriority.Opened, Order = 3 }], Cancellation);
        await store.Dequeue("user", [8], Cancellation);
        await store.SaveExpandedSeeds("user", ["1,2"], Cancellation);
        await store.SaveDossiers("user", [new() { Game = new() { AppId = 5, Name = "Five" }, Summary = "About it", Tags = ["Action"] }], Cancellation);

        DescriptorState state = await Load();

        Assert.Equal([1, 4], state.Locked);
        Assert.Equal([(1, -33), (4, 0)], state.SetScores.OrderBy(x => x.Key).Select(x => (x.Key, x.Value)));

        Assert.Equal("Gore", Assert.Single(state.Tree.Descriptors).Name);
        Assert.Equal(DescriptorKind.Judgment, state.Tree.Descriptors[0].Kind);
        Assert.Equal((2, 3), (state.Tree.NextId, state.Tree.Version));
        Assert.Equal([0, 2], state.History.Select(x => x.Version));
        Assert.Equal((PromptProvider.Codex, true), (state.Settings.Provider, state.Settings.IsAllowed));
        Assert.Equal(0.7, state.Descriptions.Single(x => x.AppId == 5).Strength(1));
        Assert.Equal(3, state.Descriptions.Single(x => x.AppId == 6).RefusedAt);
        Assert.Equal(1, Assert.Single(Assert.Single(state.Notes).Marks).DescriptorId);
        QueuedGame queued = Assert.Single(state.Queue);
        Assert.Equal((7u, QueuePriority.Opened, 3L), (queued.AppId, queued.Priority, queued.Order));
        Assert.Equal(["1,2"], state.ExpandedSeeds);
        GameDossier dossier = (await store.LoadDossiers("user", [5, 9], Cancellation))[5];
        Assert.Equal(("Five", "About it"), (dossier.Game.Name, dossier.Summary));
    }

    [Fact]
    public async Task AnEmptyNoteAndAnUndoneTreeAreForgotten()
    {
        await store.SaveNote("user", new() { AppId = 5, Liked = "Blood" }, Cancellation);
        await store.SaveTree("user", new(), [new()], Cancellation);

        await store.SaveNote("user", new() { AppId = 5 }, Cancellation);
        await store.SaveTree("user", new(), [], Cancellation);

        DescriptorState state = await Load();
        Assert.Empty(state.Notes);
        Assert.Empty(state.History);
    }

    [Fact]
    public async Task TheOneTreeKeptToReturnToBeforeThereWasAHistoryIsStillOne()
    {
        await Load();
        await storage.Databases().Run(
            "user",
            connection => connection.SetDocument("previous descriptor tree", new DescriptorTree { Version = 4 }, new JsonSerializerOptions { IgnoreReadOnlyProperties = true }),
            Cancellation);

        Assert.Equal(4, Assert.Single((await Load()).History).Version);
    }

    public void Dispose()
        => storage.Dispose();

    private CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private Task<DescriptorState> Load()
        => new DescriptorStore(storage.Databases()).Load("user", Cancellation);
}
