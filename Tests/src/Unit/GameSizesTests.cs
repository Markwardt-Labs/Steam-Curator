namespace Markwardt.SteamCurator.Tests;

public sealed class GameSizesTests
{
    private readonly Mock<ISteamLibrary> library = new();
    private readonly Mock<ISizeCache> cache = new();
    private readonly List<uint[]> asked = [];
    private readonly GameSizes sizes;

    public GameSizesTests()
    {
        Keeps([]);
        library.Setup(x => x.ReadSizes(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<CancellationToken>()))
            .Callback((IReadOnlyCollection<uint> ids, CancellationToken _) => asked.Add([.. ids]))
            .ReturnsAsync((IReadOnlyCollection<uint> ids, CancellationToken _) => ids.ToDictionary(x => x, x => x * 100L));
        sizes = new(library.Object, cache.Object);
    }

    [Fact]
    public async Task GivesGamesTheSizesSteamSaysAndKeepsThem()
    {
        IGameEntry one = Game(1);
        IGameEntry two = Game(2);

        sizes.Show([one]);
        sizes.Show([two]);
        await sizes.Reading;

        Assert.Equal(100, one.StoreSize);
        Assert.Equal(200, two.StoreSize);
        Assert.Equal([1u, 2u], Assert.Single(asked));
        cache.Verify(x => x.Save(It.Is<IReadOnlyDictionary<uint, long>>(y => y.Count == 2 && y[2] == 200), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task AGameShownAgainIsGivenItsSizeWithoutAsking()
    {
        sizes.Show([Game(1)]);
        await sizes.Reading;
        IGameEntry again = Game(1);

        sizes.Show([again]);

        Assert.Equal(100, again.StoreSize);
        Assert.Single(asked);
    }

    [Fact]
    public async Task ARecentlyKeptSizeIsNotAskedForAndAnOldOneIsShownUntilSteamAnswers()
    {
        Keeps(new() { [1] = (5, true), [2] = (6, false) });
        TaskCompletionSource<IReadOnlyDictionary<uint, long>> answer = new();
        library.Setup(x => x.ReadSizes(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<CancellationToken>()))
            .Returns(answer.Task);
        IGameEntry recent = Game(1);
        IGameEntry old = Game(2);

        sizes.Show([recent, old]);
        await Task.Delay(50, TestContext.Current.CancellationToken);

        Assert.Equal(5, recent.StoreSize);
        Assert.Equal(6, old.StoreSize);
        answer.SetResult(new Dictionary<uint, long> { [2] = 7 });
        await sizes.Reading;
        Assert.Equal(7, old.StoreSize);
        library.Verify(x => x.ReadSizes(It.Is<IReadOnlyCollection<uint>>(y => y.Single() == 2), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task ASizeThatCannotBeReadIsLeftOutAndAskedForWhenTheGameIsNextShown()
    {
        library.SetupSequence(x => x.ReadSizes(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamLibraryException("Offline."))
            .ReturnsAsync(new Dictionary<uint, long> { [1] = 9 });
        IGameEntry game = Game(1);

        sizes.Show([game]);
        await sizes.Reading;
        Assert.Equal(0, game.StoreSize);

        sizes.Show([game]);
        await sizes.Reading;
        Assert.Equal(9, game.StoreSize);
    }

    [Fact]
    public async Task ResettingAbandonsTheReadingAndForgetsWhatWasRead()
    {
        sizes.Show([Game(1)]);
        await sizes.Reading;
        TaskCompletionSource<IReadOnlyDictionary<uint, long>> answer = new();
        library.Setup(x => x.ReadSizes(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<CancellationToken>()))
            .Returns((IReadOnlyCollection<uint> _, CancellationToken cancellation) => answer.Task.WaitAsync(cancellation));
        IGameEntry late = Game(2);
        sizes.Show([late]);
        Task abandoned = sizes.Reading;

        sizes.Reset();
        await abandoned;

        Assert.Equal(0, late.StoreSize);
        IGameEntry first = Game(1);
        sizes.Show([first]);
        Assert.Equal(0, first.StoreSize);
        sizes.Reset();
    }

    private void Keeps(Dictionary<uint, (long Bytes, bool IsRecent)> kept)
        => cache.Setup(x => x.Load(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(kept);

    private IGameEntry Game(uint appId)
    {
        Mock<IGameEntry> entry = new();
        entry.SetupGet(x => x.AppId).Returns(appId);
        entry.SetupProperty(x => x.StoreSize);
        return entry.Object;
    }
}
