namespace Markwardt.SteamCurator.Tests;

public sealed class AppraisalEditorTests
{
    private readonly Mock<IDescriptorService> descriptors = new();
    private readonly Mock<IGameActions> actions = new();
    private readonly List<IAppraisalEditor> closed = [];
    private readonly GameEntry entry;

    public AppraisalEditorTests()
        => entry = new(620, actions.Object) { CanAppraise = true };

    [Fact]
    public async Task ChoosingAnAppraisalGivesItAndChoosingItAgainTakesItAway()
    {
        AppraisalEditor editor = Editor();

        await editor.ChooseCommand.ExecuteAsync(Appraisal.Love);
        actions.Verify(x => x.Appraise(entry, Appraisal.Love));
        entry.Appraisal = Appraisal.Love;
        await editor.ChooseCommand.ExecuteAsync(Appraisal.Love);
        actions.Verify(x => x.Appraise(entry, null));
        await editor.ChooseCommand.ExecuteAsync(Appraisal.Hate);
        actions.Verify(x => x.Appraise(entry, Appraisal.Hate));
    }

    [Fact]
    public async Task EachAspectWrittenIsSavedAtOnceAsALineOfTheNote()
    {
        AppraisalEditor editor = Editor();

        editor.Liked.Aspects[0].Text = "Portals ";
        editor.Liked.Add(editor.Liked.Aspects[0]).Text = "Wit";
        editor.Disliked.Aspects[0].Text = "Turrets";
        await editor.Saving;

        descriptors.Verify(x => x.Write(620, "Portals", string.Empty, It.IsAny<CancellationToken>()));
        descriptors.Verify(x => x.Write(620, "Portals\nWit", string.Empty, It.IsAny<CancellationToken>()));
        descriptors.Verify(x => x.Write(620, "Portals\nWit", "Turrets", It.IsAny<CancellationToken>()));
    }

    [Fact]
    public void TheNoteIsKeptFromTheAiFromTheFirstChangeUntilTheBoxIsClosed()
    {
        AppraisalEditor editor = Editor();
        descriptors.Verify(x => x.Hold(It.IsAny<uint>()), Times.Never);

        editor.Liked.Aspects[0].Text = "P";
        editor.Liked.Aspects[0].Text = "Portals";

        descriptors.Verify(x => x.Hold(620), Times.Once);
        descriptors.Verify(x => x.Release(It.IsAny<uint>()), Times.Never);

        editor.Close();
        editor.Liked.Aspects[0].Text = "Late";

        descriptors.Verify(x => x.Release(620), Times.Once);
        descriptors.Verify(x => x.Write(620, "Late", It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void ClosingABoxNothingWasWrittenInWritesNothing()
    {
        AppraisalEditor editor = Editor();

        editor.CloseCommand.Execute(null);
        editor.Close();

        Assert.Equal([editor], closed);
        descriptors.Verify(x => x.Write(It.IsAny<uint>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        descriptors.Verify(x => x.Release(It.IsAny<uint>()), Times.Never);
    }

    [Fact]
    public void TheSavedNoteIsListedALineToAnAspect()
    {
        descriptors.Setup(x => x.IsOpen).Returns(true);
        descriptors.Setup(x => x.Note(620)).Returns(new GameNote { AppId = 620, Liked = "Portals\n\nWit", IsRead = true });
        descriptors.Setup(x => x.Tree).Returns(new DescriptorTree());

        AppraisalEditor editor = Editor();

        Assert.True(editor.CanWrite);
        Assert.Equal(["Portals", "Wit"], editor.Liked.Aspects.Select(x => x.Text));
        Assert.Equal(string.Empty, Assert.Single(editor.Disliked.Aspects).Text);
        Assert.Null(editor.Failure);
    }

    [Fact]
    public async Task SaysThatSavingFailedUntilASaveSucceeds()
    {
        descriptors.Setup(x => x.Write(620, "Portals", string.Empty, It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("Disk full."));
        AppraisalEditor editor = Editor();

        editor.Liked.Aspects[0].Text = "Portals";
        await editor.Saving;

        Assert.Equal("Your note could not be saved. Disk full.", editor.Failure);

        editor.Liked.Aspects[0].Text = "Portals and wit";
        await editor.Saving;

        Assert.Null(editor.Failure);
    }

    [Fact]
    public async Task ABannerStillLoadingWhenTheBoxIsClosedIsLeftOut()
    {
        TaskCompletionSource loading = new();
        AppraisalEditor editor = new(descriptors.Object, entry, cancellation => Load(loading.Task, cancellation), closed.Add);

        editor.Close();
        await editor.Loading;

        Assert.Null(editor.Banner);

        async Task<Bitmap?> Load(Task arrived, CancellationToken cancellation)
        {
            await arrived.WaitAsync(cancellation);
            return null;
        }
    }

    private AppraisalEditor Editor()
        => new(descriptors.Object, entry, _ => Task.FromResult<Bitmap?>(null), closed.Add);
}
