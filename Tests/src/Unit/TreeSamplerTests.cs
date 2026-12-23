namespace Markwardt.SteamCurator.Tests;

public sealed class TreeSamplerTests
{
    private readonly TreeSampler sampler = new();

    [Fact]
    public void UnwantedGamesArePairedWithTheWantedOnesTheirTagsMakeThemMostLike()
    {
        IReadOnlyList<EvidenceGame> games =
        [
            Game(1, true, "Horror", "Gore", "Ghosts"),
            Game(2, true, "Racing", "Cars", "Arcade"),
            Game(3, false, "Horror", "Gore", "Ghosts"),
            Game(4, false, "Horror", "Gore", "Ghosts"),
            Game(5, false, "Puzzle", "Farming", "Cozy"),
            Game(6, null, "Racing", "Cars", "Arcade")
        ];

        IReadOnlyList<(EvidenceGame Wanted, EvidenceGame Unwanted)> pairs = sampler.Contrast(games);

        // No game is in two pairs, and one like nothing wanted is in none.
        Assert.Equal((1u, 3u), Assert.Single(pairs.Select(x => (x.Wanted.AppId, x.Unwanted.AppId))));
    }

    [Fact]
    public void TheSampleHoldsWhatWasWrittenOfAndTheFirmestVerdictsUpToItsLimits()
    {
        List<EvidenceGame> games =
        [
            .. Enumerable.Range(1, 100).Select(x => Game((uint)x, true) with { Strength = x == 100 ? 3 : 1 }),
            .. Enumerable.Range(101, 100).Select(x => Game((uint)x, false)),
            Game(201, null)
        ];

        IReadOnlyList<uint> chosen = sampler.Choose(games, [99, 201, 999]);

        Assert.Equal(50, chosen.Count(x => x <= 100));
        Assert.Equal(30, chosen.Count(x => x is > 100 and <= 200));
        Assert.Contains(99u, chosen);
        Assert.Contains(100u, chosen);
        Assert.Contains(201u, chosen);
        Assert.DoesNotContain(999u, chosen);
    }

    [Fact]
    public void GamesNoVerdictTellsAboutStandInWhenThereIsNothingElse()
        => Assert.Equal([1u, 2u], sampler.Choose([Game(1, null), Game(2, null)], []).Order());

    private EvidenceGame Game(uint appId, bool? isWanted, params string[] tags)
        => new() { AppId = appId, Name = $"Game {appId}", Verdict = "Like", IsWanted = isWanted, Tags = tags };
}
