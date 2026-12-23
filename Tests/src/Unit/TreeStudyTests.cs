namespace Markwardt.SteamCurator.Tests;

public sealed class TreeStudyTests
{
    private readonly TestDescribing test = new();
    private readonly TreeStudy study;
    private readonly List<ProposalProgress> progress = [];

    public TreeStudyTests()
        => study = new(test.Reader.Object, test.Ai.Object);

    [Fact]
    public async Task ReadsTheSampleInBatchesAndAddsWhatTheGamesContainAndHowTheyDiffer()
    {
        TreeEvidence evidence = new()
        {
            Games =
            [
                .. Enumerable.Range(1, 12).Select(x => Game((uint)x, true)),
                Game(20, false, "Horror", "Gore", "Ghosts"),
                Game(21, true, "Horror", "Gore", "Ghosts")
            ]
        };

        StudiedEvidence studied = await Study(new(), evidence, true);

        Assert.Equal(14, studied.Sample.Count);
        Assert.All(studied.Evidence.Games, x => Assert.Equal([$"Thing of {x.AppId}"], x.Contents));
        Assert.Equal([("Game 21", "Game 20")], studied.Evidence.Contrasts);
        test.Ai.Verify(x => x.Observe(PromptProvider.Claude, It.IsAny<IReadOnlyList<GameDossier>>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
        Assert.Equal(new() { Stage = ProposalStage.Reading, Done = 14, Total = 14 }, progress[^1]);
    }

    [Fact]
    public async Task WithoutReadingOnlyTheUseOfTheTreeIsAdded()
    {
        StudiedEvidence studied = await Study(test.Tree("Gore"), new() { Games = [Game(1, true)] }, false, Described(1, 1));

        Assert.Equal(1, studied.Evidence.Usage[1].Fits);
        Assert.Equal([1u], studied.Sample);
        Assert.Empty(studied.Evidence.Games[0].Contents);
        test.Ai.Verify(x => x.Observe(It.IsAny<PromptProvider>(), It.IsAny<IReadOnlyList<GameDossier>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ABatchTheAiWillNotReadIsPassedOver()
    {
        test.Ai.Setup(x => x.Observe(It.IsAny<PromptProvider>(), It.IsAny<IReadOnlyList<GameDossier>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AiRefusedException("No."));

        StudiedEvidence studied = await Study(new(), new() { Games = [Game(1, true)] }, true);

        Assert.Empty(studied.Evidence.Games[0].Contents);
    }

    [Fact]
    public async Task AFailureStopsTheRest()
    {
        test.Ai.Setup(x => x.Observe(It.IsAny<PromptProvider>(), It.IsAny<IReadOnlyList<GameDossier>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AiUnavailableException("Full."));
        TreeEvidence evidence = new() { Games = [.. Enumerable.Range(1, 50).Select(x => Game((uint)x, true))] };

        AiUnavailableException exception = await Assert.ThrowsAsync<AiUnavailableException>(() => Study(new(), evidence, true));

        Assert.Equal("Full.", exception.Message);
        test.Ai.Verify(x => x.Observe(It.IsAny<PromptProvider>(), It.IsAny<IReadOnlyList<GameDossier>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task WhatWouldBeAddedIsTriedOnTheSampleAndSomeDescribedGames()
    {
        // Every game is found to have the first of what is asked about, and the even ones the second.
        test.Ai.Setup(x => x.Describe(It.IsAny<PromptProvider>(), It.IsAny<IReadOnlyList<Descriptor>>(), It.IsAny<IReadOnlyList<GameDossier>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PromptProvider _, IReadOnlyList<Descriptor> asked, IReadOnlyList<GameDossier> games, CancellationToken _) =>
            {
                test.Asked.Add((games.Select(x => x.Game.AppId).ToArray(), asked.Select(x => x.Id).ToArray()));
                return games.Select(game => new GameReading
                {
                    AppId = game.Game.AppId,
                    Levels = new Dictionary<int, DescriptorLevel> { [2] = DescriptorLevel.Core, [3] = game.Game.AppId % 2 == 0 ? DescriptorLevel.Prominent : DescriptorLevel.Incidental }
                }).ToList();
            });
        DescriptorTree tree = test.Tree("Gore");
        IReadOnlyList<TreeChange> made = tree.Apply([test.Add("Blood"), test.Add("Even"), test.Add("Tedious") with { DescriptorKind = DescriptorKind.Judgment }]).Made;
        StudiedEvidence studied = new()
        {
            Evidence = new() { Games = [Game(1, true), Game(2, false)] },
            Sample = [1, 2]
        };

        // Gore was found on every one of these, as Blood now is.
        GameDescription[] described = Enumerable.Range(1, 200).Select(x => Described((uint)x, 1)).ToArray();

        IReadOnlyList<TreeChange> tried = await study.Try("user", "US", PromptProvider.Claude, tree, made, studied, described, progress.Add, TestContext.Current.CancellationToken);

        Assert.Equal(120, test.Asked.Sum(x => x.Games.Length));
        Assert.Equal(120, test.Asked.SelectMany(x => x.Games).Distinct().Count());
        Assert.All(test.Asked, x => Assert.Equal([2, 3], x.Descriptors));
        Assert.Equal(new() { Fits = 120, Checked = 120, Wanted = 1, Unwanted = 1, Alike = "Gore" }, tried[0].Trial);
        Assert.Equal((0, 1), (tried[1].Trial!.Wanted, tried[1].Trial!.Unwanted));
        Assert.InRange(tried[1].Trial!.Fits, 1, 119);
        Assert.Null(tried[2].Trial);
        Assert.Equal(new() { Stage = ProposalStage.Checking, Done = 120, Total = 120 }, progress[^1]);
    }

    [Fact]
    public async Task ChangesThatAskNothingNewOfAGameAreNotTried()
    {
        DescriptorTree tree = test.Tree("Gore", "Blood");
        IReadOnlyList<TreeChange> made = tree.Apply([new() { Kind = TreeChangeKind.Remove, Id = 1 }]).Made;

        IReadOnlyList<TreeChange> tried = await study.Try("user", "US", PromptProvider.Claude, tree, made, new() { Evidence = new(), Sample = [1] }, [], progress.Add, TestContext.Current.CancellationToken);

        Assert.Same(made, tried);
        Assert.Empty(test.Asked);
    }

    private Task<StudiedEvidence> Study(DescriptorTree tree, TreeEvidence evidence, bool isReading, params GameDescription[] described)
        => study.Study("user", "US", PromptProvider.Claude, tree, evidence, isReading, [], described, progress.Add, TestContext.Current.CancellationToken);

    private EvidenceGame Game(uint appId, bool isWanted, params string[] tags)
        => new() { AppId = appId, Name = $"Game {appId}", Verdict = "Like", IsWanted = isWanted, Tags = tags };

    private GameDescription Described(uint appId, int descriptorId)
        => new() { AppId = appId, Ratings = new Dictionary<int, DescriptorRating> { [descriptorId] = new(DescriptorLevel.Core, 1) } };
}
