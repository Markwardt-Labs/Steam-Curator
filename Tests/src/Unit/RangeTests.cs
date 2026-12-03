namespace Markwardt.SteamCurator.Tests;

public sealed class RangeTests
{
    private readonly DateOnly today = new(2026, 12, 3);

    [Theory]
    [InlineData(null, null, null, true)]
    [InlineData(null, null, 5, true)]
    [InlineData(10, null, null, false)]
    [InlineData(10, null, 9, false)]
    [InlineData(10, null, 10, true)]
    [InlineData(null, 10, 10, true)]
    [InlineData(null, 10, 11, false)]
    [InlineData(5, 10, 7, true)]
    public void ANumberRangeIncludesItsLimitsAndLeavesOutTheUnknown(int? minimum, int? maximum, int? value, bool expected)
        => Assert.Equal(expected, new NumberRange { Minimum = minimum, Maximum = maximum }.Contains(value));

    [Theory]
    [InlineData(null, null, null, true)]
    [InlineData("Like", null, null, false)]
    [InlineData("Like", null, "Dislike", false)]
    [InlineData("Like", null, "Favorite", true)]
    [InlineData(null, "Dislike", "Hate", true)]
    [InlineData(null, "Dislike", "Like", false)]
    [InlineData("Love", "Love", "Love", true)]
    [InlineData("Love", "Love", "Favorite", false)]
    public void AnAppraisalRangeIncludesItsLimitsAndLeavesOutTheUnappraised(string? minimum, string? maximum, string? value, bool expected)
    {
        Appraisal? Read(string? name)
            => name is null ? null : Enum.Parse<Appraisal>(name);

        Assert.Equal(expected, new AppraisalRange { Minimum = Read(minimum), Maximum = Read(maximum) }.Contains(Read(value)));
    }

    [Fact]
    public void PeriodsStartWithTheCalendar()
    {
        ReleaseWindow week = new() { Period = ReleasePeriod.ThisWeek };

        Assert.Equal(new(2026, 1, 1), new ReleaseWindow { Period = ReleasePeriod.ThisYear }.Start(today));
        Assert.Equal(new(2026, 12, 1), new ReleaseWindow { Period = ReleasePeriod.ThisMonth }.Start(today));
        Assert.Equal(CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek, week.Start(today)!.Value.DayOfWeek);
        Assert.InRange(today.DayNumber - week.Start(today)!.Value.DayNumber, 0, 6);
        Assert.Null(new ReleaseWindow { Period = ReleasePeriod.Upcoming }.Start(today));
    }

    [Fact]
    public void APeriodOrDatesPassOnlyReleasedGamesAndUpcomingOnlyTheRest()
    {
        StoreGame released = Released(new(2026, 12, 2));
        StoreGame old = Released(new(2020, 5, 5));
        StoreGame coming = Released(new(2026, 12, 2)) with { IsComingSoon = true };
        StoreGame undated = new() { AppId = 1, Name = "Undated" };
        ReleaseWindow month = new() { Period = ReleasePeriod.ThisMonth };
        ReleaseWindow upcoming = new() { Period = ReleasePeriod.Upcoming };
        ReleaseWindow between = new() { From = new(2020, 5, 5), To = new(2020, 5, 5) };

        Assert.Equal([true, false, false, false], new[] { released, old, coming, undated }.Select(x => month.Contains(x, today)));
        Assert.Equal([false, false, true, false], new[] { released, old, coming, undated }.Select(x => upcoming.Contains(x, today)));
        Assert.Equal([false, true, false, false], new[] { released, old, coming, undated }.Select(x => between.Contains(x, today)));
        Assert.True(new ReleaseWindow().Contains(null, today));
        Assert.False(month.Contains(null, today));
    }

    [Theory]
    [InlineData("Upcoming", null, "Upcoming")]
    [InlineData("ThisMonth", null, "Newest")]
    [InlineData("ThisWeek", null, "Newest")]
    [InlineData("ThisYear", null, "Rating")]
    [InlineData(null, "2026-11-01", "Newest")]
    [InlineData(null, "2020-01-01", "Rating")]
    [InlineData(null, "2027-01-01", "Rating")]
    [InlineData(null, null, "Rating")]
    public void TheStoreIsSearchedNewestFirstOnlyForAWindowThatStartsRecently(string? period, string? from, string expected)
    {
        ReleaseWindow window = new()
        {
            Period = period is null ? null : Enum.Parse<ReleasePeriod>(period),
            From = from is null ? null : DateOnly.Parse(from, CultureInfo.InvariantCulture)
        };

        Assert.Equal(Enum.Parse<StoreSearchOrder>(expected), window.SearchOrder(today));
    }

    private StoreGame Released(DateOnly date)
        => new() { AppId = 1, Name = "Game", ReleaseDate = new DateTimeOffset(date.ToDateTime(new(12, 0))) };
}
