namespace Markwardt.SteamCurator.Tests;

public sealed class ChoiceFilterTests
{
    private int changes;

    [Fact]
    public void OneOrderAtATimeIsChosenAndPressingItAgainUnchoosesIt()
    {
        SortChoice sort = new();
        sort.Changed += () => changes++;
        Assert.Equal(["Appraisal", "Tracking", "Rating", "Price", "Discount", "Last Played", "Playtime", "Size On Disk", "Release Date", "Alphabetical", "Random"], sort.Choices.Select(x => x.Label));

        sort.Choices[2].ToggleCommand.Execute(null);
        sort.Choices[5].ToggleCommand.Execute(null);

        Assert.Equal(GameSort.LastPlayed, sort.Value);
        Assert.Equal("Last Played", sort.Summary);
        Assert.Equal(["Last Played"], sort.Choices.Where(x => x.IsChosen).Select(x => x.Label));

        sort.Choices[5].ToggleCommand.Execute(null);
        Assert.Equal(GameSort.Default, sort.Value);
        Assert.Empty(sort.Summary);
        Assert.DoesNotContain(sort.Choices, x => x.IsChosen);
        Assert.Equal(3, changes);

        sort.Choose(GameSort.Rating);
        Assert.Equal(3, changes);
    }

    [Fact]
    public void ChoosingTheRandomOrderMakesANewSeedEachTime()
    {
        Mock<Random> chance = new();
        chance.SetupSequence(x => x.Next()).Returns(11).Returns(22).Returns(33);
        SortChoice sort = new(chance.Object);
        sort.Changed += () => changes++;
        IFilterShortcut random = sort.Choices.Single(x => x.Label == "Random");

        Assert.Equal(0, sort.Seed);

        random.ToggleCommand.Execute(null);
        Assert.Equal(GameSort.Random, sort.Value);
        Assert.Equal("Random", sort.Summary);
        Assert.Equal(11, sort.Seed);

        sort.Choices.Single(x => x.Label == "Rating").ToggleCommand.Execute(null);
        Assert.Equal(11, sort.Seed);

        random.ToggleCommand.Execute(null);
        Assert.Equal(22, sort.Seed);

        random.ToggleCommand.Execute(null);
        Assert.Equal(GameSort.Default, sort.Value);
        Assert.Equal(22, sort.Seed);

        sort.Choose(GameSort.Random);
        Assert.Equal(33, sort.Seed);
        Assert.Equal(4, changes);
    }

    [Fact]
    public void RatingShortcutsSetTheLowestPercentageAndUnsetItWhenPressedAgain()
    {
        RatingFilter rating = Watched(new RatingFilter());
        Assert.Equal(["60%+", "70%+", "80%+", "90%+"], rating.Shortcuts.Select(x => x.Label));

        Press(rating, "80%+");

        Assert.Equal(new NumberRange { Minimum = 80 }, rating.Value);
        Assert.Equal("80", rating.MinimumText);
        Assert.Equal("80% And Up", rating.Summary);
        Assert.Equal(["80%+"], Chosen(rating));

        Press(rating, "60%+");
        Assert.Equal(["60%+"], Chosen(rating));
        Press(rating, "60%+");

        Assert.False(rating.IsActive);
        Assert.Empty(rating.MinimumText);
        Assert.Empty(rating.Summary);
        Assert.Equal(3, changes);
    }

    [Fact]
    public void PriceShortcutsCombineIntoARangeUnlessItWouldBeEmpty()
    {
        PriceFilter price = Watched(new PriceFilter());
        Assert.Equal(
            ["Under $10", "Under $20", "Under $40", "Under $60", "Over $10", "Over $20", "Over $40", "Over $60"],
            price.Shortcuts.Select(x => x.Label));

        Press(price, "Over $10");
        Press(price, "Under $40");

        Assert.Equal(new NumberRange { Minimum = 10, Maximum = 40 }, price.Value);
        Assert.Equal("$10 To $40", price.Summary);
        Assert.Equal(["Under $40", "Over $10"], Chosen(price));

        Press(price, "Over $60");
        Assert.Equal(new NumberRange { Minimum = 60 }, price.Value);

        Press(price, "Under $20");
        Assert.Equal(new NumberRange { Maximum = 20 }, price.Value);
        Assert.Equal("Up To $20", price.Summary);
    }

    [Fact]
    public void TypedNumbersAreFilteredByAsSoonAsTheyAreUsable()
    {
        PriceFilter price = Watched(new PriceFilter());
        string point = CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator;

        price.MinimumText = "$5";
        price.MaximumText = $"9{point}99";

        Assert.Equal(new NumberRange { Minimum = 5, Maximum = 9.99m }, price.Value);
        Assert.Equal("$5", price.MinimumText);
        Assert.Equal($"$5 To $9{point}99", price.Summary);
        Assert.Equal(2, changes);

        price.MaximumText = "cheap";

        Assert.True(price.IsMaximumInvalid);
        Assert.False(price.IsMinimumInvalid);
        Assert.Equal("cheap", price.MaximumText);
        Assert.Equal(new NumberRange { Minimum = 5 }, price.Value);

        price.Reset();

        Assert.Empty(price.MaximumText);
        Assert.False(price.IsMaximumInvalid);
        Assert.Equal(3, changes);
    }

    [Theory]
    [InlineData("101")]
    [InlineData("-1")]
    [InlineData("1,000")]
    public void ARatingIsAWholePercentage(string text)
    {
        RatingFilter rating = new();

        rating.MinimumText = text;

        Assert.True(rating.IsMinimumInvalid);
        Assert.False(rating.IsActive);
    }

    [Fact]
    public void AnAppraisalCanBeChosenAloneOrBetweenLimits()
    {
        AppraisalFilter appraisals = Watched(new AppraisalFilter());
        Assert.Equal(["Any", "Hate", "Dislike", "Like", "Love", "Favorite"], appraisals.Options);
        Assert.Equal(["Favorite", "Love", "Like", "Dislike", "Hate"], appraisals.Shortcuts.Select(x => x.Label));

        Press(appraisals, "Love");

        Assert.Equal(new AppraisalRange { Minimum = Appraisal.Love, Maximum = Appraisal.Love }, appraisals.Value);
        Assert.Equal("Love", appraisals.Summary);
        Assert.Equal(4, appraisals.MinimumIndex);
        Assert.Equal(4, appraisals.MaximumIndex);

        appraisals.MinimumIndex = 2;
        Assert.Equal("Dislike To Love", appraisals.Summary);
        Assert.Empty(Chosen(appraisals));

        appraisals.MaximumIndex = 0;
        Assert.Equal("Dislike Or Higher", appraisals.Summary);

        // What a control picks while being taken down.
        appraisals.MinimumIndex = -1;
        Assert.Equal(Appraisal.Dislike, appraisals.Value.Minimum);
        Assert.Equal(3, changes);
    }

    [Fact]
    public void ChoosingAPeriodAndPickingDatesReplaceEachOther()
    {
        ReleaseFilter release = Watched(new ReleaseFilter());
        Assert.Equal(["This Year", "This Month", "This Week", "Upcoming"], release.Shortcuts.Select(x => x.Label));

        Press(release, "This Month");
        Assert.Equal("This Month", release.Summary);

        // An empty date picker writes nothing back, which must not unchoose the period.
        release.From = null;
        release.To = null;
        Assert.Equal(ReleasePeriod.ThisMonth, release.Value.Period);

        release.From = new DateTime(2025, 3, 4, 15, 0, 0);

        Assert.Equal(new ReleaseWindow { From = new(2025, 3, 4) }, release.Value);
        Assert.Empty(Chosen(release));
        Assert.StartsWith("Since ", release.Summary);

        release.To = new DateTime(2025, 4, 5);
        Assert.Contains(" To ", release.Summary);

        Press(release, "Upcoming");
        Assert.Null(release.From);
        Assert.Null(release.To);
        Assert.Equal(4, changes);
    }

    [Fact]
    public void ChoosingFromOutsideRaisesNothing()
    {
        RatingFilter rating = Watched(new RatingFilter());

        rating.Choose(new() { Maximum = 50 });

        Assert.Equal("50", rating.MaximumText);
        Assert.Equal("Up To 50%", rating.Summary);
        Assert.Equal(0, changes);
    }

    private T Watched<T>(T filter)
        where T : class
    {
        switch (filter)
        {
            case IRangeFilter range:
                range.Changed += () => changes++;
                break;
            case IAppraisalFilter appraisals:
                appraisals.Changed += () => changes++;
                break;
            case IReleaseFilter release:
                release.Changed += () => changes++;
                break;
        }

        return filter;
    }

    private void Press<TValue>(IChoiceFilter<TValue> filter, string label)
        => filter.Shortcuts.Single(x => x.Label == label).ToggleCommand.Execute(null);

    private IEnumerable<string> Chosen<TValue>(IChoiceFilter<TValue> filter)
        => filter.Shortcuts.Where(x => x.IsChosen).Select(x => x.Label);
}
