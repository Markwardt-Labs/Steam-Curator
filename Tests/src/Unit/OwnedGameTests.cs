namespace Markwardt.SteamCurator.Tests;

public sealed class OwnedGameTests
{
    [Theory]
    [InlineData(0, "Not played")]
    [InlineData(35, "35 min")]
    [InlineData(60, "1.0 h")]
    [InlineData(750, "12.5 h")]
    public void PlaytimeTextDependsOnLength(int minutes, string expected)
    {
        OwnedGame game = new() { AppId = 1, Name = "A", Playtime = TimeSpan.FromMinutes(minutes) };

        Assert.Equal(expected, game.PlaytimeText);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(10, "1")]
    [InlineData(29, "1")]
    [InlineData(90, "2")]
    [InlineData(60 * 999, "999")]
    [InlineData(60 * 999 + 40, "1k")]
    [InlineData(60 * 1000, "1k")]
    [InlineData(60 * 1499, "1k")]
    [InlineData(60 * 1500, "2k")]
    [InlineData(60 * 2058, "2k")]
    [InlineData(60 * 12400, "12k")]
    public void HoursTextRoundsToTheHourAndThenToTheThousand(int minutes, string? expected)
    {
        OwnedGame game = new() { AppId = 1, Name = "A", Playtime = TimeSpan.FromMinutes(minutes) };

        Assert.Equal(expected, game.HoursText);
    }

    [Fact]
    public void LastPlayedTextIsDashWhenUnknown()
        => Assert.Equal("-", new OwnedGame { AppId = 1, Name = "A" }.LastPlayedText);
}
