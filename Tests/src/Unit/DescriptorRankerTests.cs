namespace Markwardt.SteamCurator.Tests;

public sealed class DescriptorRankerTests
{
    private readonly TestDescribing test = new();
    private readonly DescriptorRanker ranker = new();
    private readonly DescriptorTree tree;

    public DescriptorRankerTests()
        => tree = test.Tree("Gore", "Puzzles", "Horror", "Tedium").Apply(
            [new() { Kind = TreeChangeKind.Remove, Id = 4 }, test.Add("Tedious") with { DescriptorKind = DescriptorKind.Judgment }]).Tree;

    [Fact]
    public void GamesWithWhatTheSeedsShareComeFirst()
    {
        IReadOnlyDictionary<uint, double> scores = Score(
            [Game(1, (1, DescriptorLevel.Core), (3, DescriptorLevel.Core)), Game(2, (1, DescriptorLevel.Core))],
            [Game(10, (3, DescriptorLevel.Core)), Game(11, (1, DescriptorLevel.Core), (3, DescriptorLevel.Incidental)), Game(12, (2, DescriptorLevel.Core))],
            [1, 2]);

        Assert.True(scores[11] > scores[10]);
        Assert.True(scores[10] > scores[12]);
    }

    [Fact]
    public void GamesThatAreNotDescribedAreLeftUnscored()
    {
        IReadOnlyDictionary<uint, double> scores = ranker.Score(new()
        {
            Tree = tree,
            Descriptions = new[] { Game(1, (1, DescriptorLevel.Core)), Game(10, (1, DescriptorLevel.Core)) }.ToDictionary(x => x.AppId),
            Seeds = [1],
            Candidates = [new(10, 1, 1), new(11, 1, 1)]
        });

        Assert.Equal([10u], scores.Keys);
    }

    [Fact]
    public void NothingIsScoredWithoutADescribedSeedOrAnythingSaidInANote()
        => Assert.Empty(Score([], [Game(10, (1, DescriptorLevel.Core))], [1]));

    [Fact]
    public void WhatNotesSayRaisesAndLowersGames()
    {
        IReadOnlyDictionary<uint, double> scores = Score(
            [],
            [Game(10, (1, DescriptorLevel.Core)), Game(11, (2, DescriptorLevel.Core)), Game(12, (3, DescriptorLevel.Core))],
            [],
            new GameNote { AppId = 5, IsRead = true, Marks = [new() { DescriptorId = 1, IsLiked = true }, new() { DescriptorId = 2, IsLiked = false }] });

        Assert.True(scores[10] > scores[12]);
        Assert.True(scores[12] > scores[11]);
    }

    [Theory]
    [InlineData(true, "Favorite", "Love")]
    [InlineData(true, "Love", "Like")]
    [InlineData(true, "Like", "Dislike")]
    [InlineData(false, "Hate", "Dislike")]
    [InlineData(false, "Dislike", "Like")]
    [InlineData(false, "Like", "Favorite")]
    public void LikesCountForMoreOnHigherAppraisedGamesAndDislikesOnLower(bool isLiked, string weightier, string lighter)
    {
        IReadOnlyDictionary<uint, double> scores = Noted(
            new() { [5] = Enum.Parse<Appraisal>(weightier), [6] = Enum.Parse<Appraisal>(lighter) },
            Note(5, 1, isLiked),
            Note(6, 2, isLiked));

        Assert.True(isLiked ? scores[10] > scores[11] : scores[10] < scores[11]);
    }

    [Fact]
    public void WhatMoreGamesSayCountsForMoreThoughSaidTwiceOfOneGameCountsOnce()
    {
        IReadOnlyDictionary<uint, double> more = Noted([], Note(5, 1, true), Note(6, 1, true), Note(7, 1, true), Note(8, 2, true), Note(9, 2, true));
        IReadOnlyDictionary<uint, double> twice = Noted(
            [],
            new GameNote { AppId = 5, IsRead = true, Marks = [new() { DescriptorId = 1, IsLiked = true }, new() { DescriptorId = 1, IsLiked = true }] },
            Note(6, 2, true));

        Assert.True(more[10] > more[11]);
        Assert.Equal(twice[10], twice[11], 6);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AmongGamesThatMatchAlikeWhatNotesSayOfTheRestOnlyNudges(bool isLiked)
    {
        IReadOnlyDictionary<uint, double> scores = Score(
            [Game(1, (1, DescriptorLevel.Core), (2, DescriptorLevel.Core))],
            [Game(10, (1, DescriptorLevel.Core)), Game(11, (2, DescriptorLevel.Core))],
            [1],
            new GameNote { AppId = 5, IsRead = true, Marks = [new() { DescriptorId = 2, IsLiked = isLiked }] });

        double ratio = scores[11] / scores[10];
        Assert.InRange(isLiked ? ratio : 1 / ratio, 1.01, 4);
    }

    [Fact]
    public void WhatEverySeedHasStronglyIsCloseToRequired()
    {
        GameDescription[] seeds = [Game(1, (1, DescriptorLevel.Core), (2, DescriptorLevel.Core)), Game(2, (1, DescriptorLevel.Core), (3, DescriptorLevel.Core)), Game(3, (1, DescriptorLevel.Core))];

        IReadOnlyDictionary<uint, double> scores = Score(
            seeds,
            [Game(10, (1, DescriptorLevel.Core)), Game(11, (2, DescriptorLevel.Core), (3, DescriptorLevel.Core)), Game(12, (1, DescriptorLevel.Incidental), (2, DescriptorLevel.Core), (3, DescriptorLevel.Core))],
            [1, 2, 3]);

        Assert.True(scores[10] > 10 * scores[11]);
        Assert.True(scores[10] > scores[12]);
        Assert.True(scores[12] > scores[11]);
    }

    [Fact]
    public void WhatTwoSeedsShareIsRequiredLessThanWhatThreeDo()
    {
        GameDescription[] seeds = [Game(1, (1, DescriptorLevel.Core), (2, DescriptorLevel.Core)), Game(2, (1, DescriptorLevel.Core), (2, DescriptorLevel.Core)), Game(3, (1, DescriptorLevel.Core), (2, DescriptorLevel.Core))];
        GameDescription[] candidates = [Game(10, (1, DescriptorLevel.Core), (2, DescriptorLevel.Core)), Game(11, (3, DescriptorLevel.Core))];

        IReadOnlyDictionary<uint, double> pair = Score([.. seeds.Take(2)], candidates, [1, 2]);
        IReadOnlyDictionary<uint, double> three = Score(seeds, candidates, [1, 2, 3]);

        Assert.True(pair[11] / pair[10] > three[11] / three[10]);
    }

    [Fact]
    public void WhatWasSetByHandCountsHoweverWellGamesMatch()
    {
        IReadOnlyDictionary<uint, double> scores = ranker.Score(new()
        {
            Tree = tree,
            Descriptions = new[]
            {
                Game(1, (1, DescriptorLevel.Core), (2, DescriptorLevel.Core)),
                Game(10, (1, DescriptorLevel.Core), (2, DescriptorLevel.Core)),
                Game(11, (1, DescriptorLevel.Core))
            }.ToDictionary(x => x.AppId),
            Seeds = [1],
            SetScores = new Dictionary<int, int> { [2] = -100 },
            Candidates = [new(10, 1, 1), new(11, 1, 1)]
        });

        Assert.InRange(scores[11] / scores[10], 3, 6);
    }

    [Fact]
    public void GamesWithWhatTheGroupWantsMoreOfAreRaisedAndOthersAreNotLowered()
    {
        GameDescription[] games = [Game(1, (1, DescriptorLevel.Core)), Game(10, (1, DescriptorLevel.Core), (3, DescriptorLevel.Prominent)), Game(11, (1, DescriptorLevel.Core))];
        RankingInput input = Input(games, [1], new(10, 1, 1), new(11, 1, 1));

        IReadOnlyDictionary<uint, double> without = ranker.Score(input);
        IReadOnlyDictionary<uint, double> with = ranker.Score(input with { Favored = [3] });

        Assert.InRange(with[10] / without[10], 1.8, 2.2);
        Assert.Equal(without[11], with[11], 6);
    }

    [Fact]
    public void AGameForAdultsOnlyIsPlacedFarDownUnlessSuchGamesAreWelcome()
    {
        RankingInput input = Input(
            [Game(1, (1, DescriptorLevel.Core)), Game(10, (1, DescriptorLevel.Core)), Game(11, (1, DescriptorLevel.Core))],
            [1],
            new(10, 1, 1) { IsAdult = true },
            new(11, 1, 1));

        IReadOnlyDictionary<uint, double> unwelcome = ranker.Score(input);
        IReadOnlyDictionary<uint, double> welcome = ranker.Score(input with { IsAdultWelcome = true });

        Assert.InRange(unwelcome[10] / unwelcome[11], 0.1, 0.2);
        Assert.Equal(welcome[11], welcome[10], 6);
    }

    [Fact]
    public void AGameBuiltOnWhatNoSeedHasIsLowered()
    {
        IReadOnlyDictionary<uint, double> scores = ranker.Score(Input(
            [Game(1, (1, DescriptorLevel.Core)), Game(10, (1, DescriptorLevel.Core), (2, DescriptorLevel.Core)), Game(11, (1, DescriptorLevel.Core))],
            [1],
            new(10, 1, 1),
            new(11, 1, 1)));

        Assert.InRange(scores[10] / scores[11], 0.5, 0.95);
    }

    [Fact]
    public void GamesWithWhatSetsARejectedGameApartAreLowered()
    {
        GameDescription[] games =
        [
            Game(1, (1, DescriptorLevel.Core)), Game(2, (1, DescriptorLevel.Core), (2, DescriptorLevel.Core)),
            Game(10, (1, DescriptorLevel.Core), (3, DescriptorLevel.Core)), Game(11, (1, DescriptorLevel.Core), (2, DescriptorLevel.Core))
        ];
        RankingInput input = Input(games, [1], new(10, 1, 1), new(11, 1, 1));

        IReadOnlyDictionary<uint, double> without = ranker.Score(input);
        IReadOnlyDictionary<uint, double> with = ranker.Score(input with { Rejected = [2] });

        Assert.Equal(without[10], with[10], 6);
        Assert.True(with[11] < without[11] / 2);
    }

    [Fact]
    public void WhatTheUserDislikedOfASeedIsNotLookedFor()
    {
        IReadOnlyDictionary<uint, double> scores = Score(
            [Game(1, (1, DescriptorLevel.Core), (2, DescriptorLevel.Core))],
            [Game(10, (1, DescriptorLevel.Core)), Game(11, (2, DescriptorLevel.Core))],
            [1],
            new GameNote { AppId = 1, IsRead = true, Marks = [new() { DescriptorId = 2, IsLiked = false }] });

        Assert.True(scores[10] > scores[11]);
    }

    [Fact]
    public void AmongGamesThatMatchAlikeThoseLikeWhatTheUserEnjoyedComeFirst()
    {
        // Ten games of ghosts loved, and ten of puzzles disliked.
        GameDescription[] appraised = Enumerable.Range(0, 20).Select(x => Game((uint)(100 + x), (x < 10 ? 3 : 2, DescriptorLevel.Core))).ToArray();
        Dictionary<uint, Appraisal> verdicts = appraised.ToDictionary(x => x.AppId, x => x.AppId < 110 ? Appraisal.Love : Appraisal.Dislike);
        GameDescription[] candidates = [Game(10, (1, DescriptorLevel.Core), (2, DescriptorLevel.Core)), Game(11, (1, DescriptorLevel.Core), (3, DescriptorLevel.Core))];
        GameDescription seed = Game(1, (1, DescriptorLevel.Core));

        IReadOnlyDictionary<uint, double> scores = ranker.Score(new()
        {
            Tree = tree,
            Descriptions = appraised.Concat(candidates).Append(seed).ToDictionary(x => x.AppId),
            Seeds = [1],
            Appraisals = verdicts,
            Candidates = candidates.Select(x => new RankingCandidate(x.AppId, 1, 1)).ToList()
        });

        Assert.True(scores[11] > scores[10]);
    }

    [Fact]
    public void AmongGamesAlikeInDescriptorsThoseThatStoodHigherBeforeStayHigher()
    {
        GameDescription[] games = [Game(1, (1, DescriptorLevel.Core)), Game(10, (1, DescriptorLevel.Core)), Game(11, (1, DescriptorLevel.Core)), Game(12, (2, DescriptorLevel.Core))];

        IReadOnlyDictionary<uint, double> scores = ranker.Score(Input(games, [1], new(10, 1, 1) { Prior = 1 }, new(11, 1, 1) { Prior = 8 }, new(12, 1, 1) { Prior = 8 }));

        Assert.True(scores[11] > scores[10]);
        // What it is like still counts for far more than where it stood.
        Assert.True(scores[10] > scores[12]);
    }

    [Fact]
    public void AScoreSetByHandCountsInPlaceOfWhatNotesSay()
    {
        IReadOnlyDictionary<uint, double> scores = ranker.Score(new()
        {
            Tree = tree,
            Descriptions = new[] { Game(10, (1, DescriptorLevel.Core)), Game(11, (2, DescriptorLevel.Core)) }.ToDictionary(x => x.AppId),
            Notes = [Note(5, 1, true)],
            SetScores = new Dictionary<int, int> { [1] = -100, [2] = 33 },
            Candidates = [new(10, 1, 1), new(11, 1, 1)]
        });

        Assert.True(scores[11] > 1);
        Assert.True(scores[10] < 1);
    }

    [Fact]
    public void ASeedIsNotFollowedForWhatWasScoredAgainstByHand()
    {
        GameDescription[] games = [Game(1, (1, DescriptorLevel.Core), (2, DescriptorLevel.Core)), Game(10, (1, DescriptorLevel.Core)), Game(11, (2, DescriptorLevel.Core))];

        IReadOnlyDictionary<uint, double> scores = ranker.Score(new()
        {
            Tree = tree,
            Descriptions = games.ToDictionary(x => x.AppId),
            Seeds = [1],
            Notes = [Note(1, 1, true)],
            SetScores = new Dictionary<int, int> { [1] = -100 },
            Candidates = [new(10, 1, 1), new(11, 1, 1)]
        });

        Assert.True(scores[11] > scores[10]);
    }

    private IReadOnlyDictionary<uint, double> Score(GameDescription[] seeds, GameDescription[] candidates, uint[] picked, params GameNote[] notes)
        => ranker.Score(new()
        {
            Tree = tree,
            Descriptions = seeds.Concat(candidates).ToDictionary(x => x.AppId),
            Seeds = picked,
            Notes = notes,
            Candidates = candidates.Select(x => new RankingCandidate(x.AppId, 1, 1)).ToList()
        });

    private RankingInput Input(GameDescription[] described, uint[] seeds, params RankingCandidate[] candidates)
        => new() { Tree = tree, Descriptions = described.ToDictionary(x => x.AppId), Seeds = seeds, Candidates = candidates };

    // Two games alike but for which of the first two descriptors they have.
    private IReadOnlyDictionary<uint, double> Noted(Dictionary<uint, Appraisal> appraisals, params GameNote[] notes)
        => ranker.Score(new()
        {
            Tree = tree,
            Descriptions = new[] { Game(10, (1, DescriptorLevel.Core)), Game(11, (2, DescriptorLevel.Core)) }.ToDictionary(x => x.AppId),
            Appraisals = appraisals,
            Notes = notes,
            Candidates = [new(10, 1, 1), new(11, 1, 1)]
        });

    private GameNote Note(uint appId, int descriptorId, bool isLiked)
        => new() { AppId = appId, IsRead = true, Marks = [new() { DescriptorId = descriptorId, IsLiked = isLiked }] };

    private GameDescription Game(uint appId, params (int Id, DescriptorLevel Level)[] has)
        => new() { AppId = appId, Ratings = has.ToDictionary(x => x.Id, x => new DescriptorRating(x.Level, 1)) };
}
