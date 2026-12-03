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

    [Fact]
    public void LastPlayedTextIsDashWhenUnknown()
        => Assert.Equal("-", new OwnedGame { AppId = 1, Name = "A" }.LastPlayedText);
}
