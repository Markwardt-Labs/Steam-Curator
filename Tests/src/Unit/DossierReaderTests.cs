namespace Markwardt.SteamCurator.Tests;

public sealed class DossierReaderTests
{
    private readonly Mock<ISteamStore> store = new();
    private readonly Mock<IDescriptorStore> kept = new();
    private readonly TestClock clock = new();
    private readonly DossierReader reader;
    private Dictionary<uint, GameDossier> saved = [];
    private IReadOnlyList<StoreReview> reviews = [];

    public DossierReaderTests()
    {
        kept.Setup(x => x.LoadDossiers("user", It.IsAny<IReadOnlyList<uint>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => saved);
        store.Setup(x => x.GetTags(It.IsAny<CancellationToken>())).ReturnsAsync([new StoreTag { Id = 1, Name = "Action" }]);
        store.Setup(x => x.GetCards(It.IsAny<IReadOnlyCollection<uint>>(), "US", It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<uint> ids, string _, CancellationToken _) => ids.Select(id => new StoreGameDetails
            {
                Game = new() { AppId = id, Name = "Game", TagIds = [1, 2] },
                ShortDescription = "Short",
                Description = "Long",
                ContentNote = "Mature"
            }).ToList());
        store.Setup(x => x.GetReviews(It.IsAny<StoreReviewQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new StoreReviewPage { Reviews = reviews });
        reader = new(store.Object, kept.Object, clock);
    }

    [Fact]
    public async Task ReadsWhatAGameIsDescribedFromPassingOverShortAndJokeReviews()
    {
        string long1 = new('a', 500);
        string long2 = new('b', 600);
        reviews = [Review("[b]fun[/b]"), Review(long1), Review(new string('j', 900), funny: 50, helpful: 2), Review(long2), Review(new string('e', 800), isEarly: true)];

        GameDossier dossier = (await Read(5))[5];

        Assert.Equal(("Short", "Long", "Mature"), (dossier.Summary, dossier.About, dossier.ContentNote));
        Assert.Equal(["Action"], dossier.Tags);
        Assert.Equal([long1, long2, new string('j', 900), "fun"], dossier.PositiveReviews);
        kept.Verify(x => x.SaveDossiers("user", It.Is<IReadOnlyList<GameDossier>>(read => read.Count == 1), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task WhatWasReadIsKeptForNinetyDays()
    {
        saved = new() { [5] = new() { Game = new() { AppId = 5, Name = "Kept" }, Read = clock.Now.AddDays(-89) } };

        Assert.Equal("Kept", (await Read(5))[5].Game.Name);

        clock.Now = clock.Now.AddDays(2);

        Assert.Equal("Game", (await Read(5))[5].Game.Name);
        store.Verify(x => x.GetCards(It.IsAny<IReadOnlyCollection<uint>>(), "US", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ReadsOfSeveralRequestsShareHowManyGamesSteamIsAskedAboutAtOnce()
    {
        TaskCompletionSource<StoreReviewPage> answer = new();
        store.Setup(x => x.GetReviews(It.IsAny<StoreReviewQuery>(), It.IsAny<CancellationToken>())).Returns(answer.Task);

        Task first = Read([.. Enumerable.Range(1, 10).Select(x => (uint)x)]);
        Task second = Read([.. Enumerable.Range(11, 10).Select(x => (uint)x)]);

        store.Verify(x => x.GetReviews(It.IsAny<StoreReviewQuery>(), It.IsAny<CancellationToken>()), Times.Exactly(8));
        answer.SetResult(new() { Reviews = [] });
        await Task.WhenAll(first, second);
        store.Verify(x => x.GetReviews(It.IsAny<StoreReviewQuery>(), It.IsAny<CancellationToken>()), Times.Exactly(40));
    }

    private Task<IReadOnlyDictionary<uint, GameDossier>> Read(params uint[] appIds)
        => reader.Read("user", appIds, "US", TestContext.Current.CancellationToken);

    private StoreReview Review(string text, int funny = 0, int helpful = 1, bool isEarly = false)
        => new() { SteamId = "1", Language = "english", IsPositive = true, Text = text, Created = DateTimeOffset.UnixEpoch, Updated = DateTimeOffset.UnixEpoch, FunnyVotes = funny, HelpfulVotes = helpful, IsEarlyAccess = isEarly };
}
