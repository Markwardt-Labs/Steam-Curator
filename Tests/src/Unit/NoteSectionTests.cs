namespace Markwardt.SteamCurator.Tests;

public sealed class NoteSectionTests
{
    [Fact]
    public void ThereIsAlwaysAnAspectToWriteIn()
    {
        NoteSection section = new("LIKED", string.Empty);

        INoteAspect left = section.Remove(Assert.Single(section.Aspects));

        Assert.Same(Assert.Single(section.Aspects), left);
        Assert.Empty(left.Text);
    }

    [Fact]
    public void AnAspectIsAddedAfterTheOneWrittenIn()
    {
        NoteSection section = new("LIKED", "One\nThree");

        section.Add(section.Aspects[0]).Text = "Two";

        Assert.Equal("One\nTwo\nThree", section.Text);
    }

    [Fact]
    public void AnEmptyAspectIsUsedRatherThanAnotherMade()
    {
        NoteSection section = new("LIKED", "One");
        INoteAspect empty = section.Add();

        Assert.Same(empty, section.Add());
        Assert.Same(empty, section.Add(empty));
        Assert.Same(empty, section.Add(section.Aspects[0]));
        Assert.Equal(2, section.Aspects.Count);
        Assert.Equal("One", section.Text);
    }

    [Fact]
    public void WritingAndDeletingAreToldOf()
    {
        NoteSection section = new("LIKED", "One\nTwo");
        int changes = 0;
        section.Changed += () => changes++;

        section.Aspects[1].Text = "  Second\nof them ";
        Assert.Equal("One\nSecond of them", section.Text);

        Assert.Same(section.Aspects[0], section.Remove(section.Aspects[1]));
        Assert.Equal("One", section.Text);
        Assert.Equal(2, changes);
    }
}
