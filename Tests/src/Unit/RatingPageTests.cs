namespace Markwardt.SteamCurator.Tests;

public sealed class RatingPageTests
{
    [Fact]
    public void ShowsEachGameWithWhatTheStoreSaysEscaped()
    {
        RatingGroup group = new()
        {
            Name = "Games",
            Added = ["First"],
            Games = [new() { Game = new() { AppId = 7, Name = "<script>", TagIds = [1, 2] }, ShortDescription = "A \"game\"", HeaderUrl = "header" }]
        };

        string page = new RatingPage().Write([group], new Dictionary<int, string> { [1] = "Action" });

        Assert.Contains("data-key=\"Games|7\"", page, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;", page, StringComparison.Ordinal);
        Assert.Contains("A &quot;game&quot;", page, StringComparison.Ordinal);
        Assert.Contains(">Action</p>", page, StringComparison.Ordinal);
    }
}
