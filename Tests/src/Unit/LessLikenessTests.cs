namespace Markwardt.SteamCurator.Tests;

public sealed class LessLikenessTests
{
    private readonly LessLikeness likeness = new();
    private readonly Dictionary<int, double> rarity = new() { [1] = 1, [2] = 1, [3] = 1 };

    [Fact]
    public void OnlyWhatSetsARejectedGameApartFromTheWantedOnesCounts()
    {
        Func<IReadOnlyDictionary<int, double>, double> kept = likeness.Against([Has(1, 2)], [Has(1)], rarity);

        Assert.Equal(1, kept(Has(1)));
        Assert.Equal(1, kept(Has(1, 3)));
        Assert.InRange(kept(Has(2)), 0.2, 0.4);
        Assert.Equal(kept(Has(2)), kept(Has(1, 2)));
    }

    [Fact]
    public void ARejectedGameNotSetApartTakesNothing()
        => Assert.Equal(1, likeness.Against([Has(1)], [Has(1)], rarity)(Has(1)));

    [Fact]
    public void NothingRejectedTakesNothing()
        => Assert.Equal(1, likeness.Against([], [Has(1)], rarity)(Has(2)));

    [Fact]
    public void SeveralCompoundDownToAFloor()
    {
        IReadOnlyDictionary<int, double>[] rejected = [Has(2), Has(2), Has(2), Has(2)];

        double one = likeness.Against(rejected[..1], [Has(1)], rarity)(Has(2));
        double two = likeness.Against(rejected[..2], [Has(1)], rarity)(Has(2));

        Assert.True(two < one);
        Assert.Equal(0.1, likeness.Against(rejected, [Has(1)], rarity)(Has(2)), 6);
    }

    private IReadOnlyDictionary<int, double> Has(params int[] ids)
        => ids.ToDictionary(x => x, _ => 1.0);
}
