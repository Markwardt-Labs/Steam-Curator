namespace Markwardt.SteamCurator.Tests;

public sealed class InstallSizeRulesTests
{
    private readonly InstallSizeRules rules = new();

    [Theory]
    [InlineData("windows", 111)]
    [InlineData("linux", 1001)]
    [InlineData("macos", 111)]
    public void AddsUpTheFilesOfTheSystemOrElseThoseOfWindows(string system, long expected)
        => Assert.Equal(expected, rules.Size(App("windows,linux", Depot(1, 1), Depot(2, 110, "\"oslist\" \"windows\""), Depot(3, 1000, "\"oslist\" \"linux\"")), system));

    [Fact]
    public void LeavesOutOtherLanguagesOptionalContentAndWhatIsSharedOrForOtherMachines()
    {
        KeyValue app = App(
            "windows",
            Depot(1, 1),
            Depot(2, 2, "\"language\" \"english\""),
            Depot(3, 4000, "\"language\" \"french\""),
            Depot(4, 4000, "\"lowviolence\" \"1\""),
            Depot(5, 4000, "\"realm\" \"steamchina\""),
            Depot(6, 4000, "\"oscpu\" \"arm64\""),
            Depot(7, 4000, extra: "\"dlcappid\" \"70\""),
            Depot(8, 4000, extra: "\"depotfromapp\" \"228980\""),
            "\"branches\" { \"public\" { \"buildid\" \"1\" } }");

        Assert.Equal(3, rules.Size(app, "windows"));
    }

    [Fact]
    public void Takes32BitFilesOnlyWhereThereAreNo64BitOnes()
    {
        Assert.Equal(20, rules.Size(App("windows", Depot(1, 10, "\"osarch\" \"32\""), Depot(2, 20, "\"osarch\" \"64\"")), "windows"));
        Assert.Equal(10, rules.Size(App("windows", Depot(1, 10, "\"osarch\" \"32\"")), "windows"));
    }

    [Fact]
    public void AnApplicationThatListsNoFilesHasNoSize()
    {
        Assert.Equal(0, rules.Size(App("windows"), "windows"));
        Assert.Equal(0, rules.Size(new KeyValue("appinfo"), "linux"));
    }

    private string Depot(int id, long size, string config = "", string extra = "")
        => $"\"{id}\" {{ \"config\" {{ {config} }} {extra} \"manifests\" {{ \"public\" {{ \"size\" \"{size}\" }} }} }}";

    private KeyValue App(string systems, params string[] depots)
        => KeyValue.LoadFromString($"\"appinfo\" {{ \"common\" {{ \"oslist\" \"{systems}\" }} \"depots\" {{ {string.Join(' ', depots)} }} }}")!;
}
