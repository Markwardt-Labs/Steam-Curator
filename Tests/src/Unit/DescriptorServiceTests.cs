namespace Markwardt.SteamCurator.Tests;

public sealed class DescriptorServiceTests
{
    private readonly TestDescribing test = new();

    private DescriptorService Service => test.Service;

    [Fact]
    public async Task GamesWaitUntilDescribingIsAllowed()
    {
        test.State = new() { Tree = test.Tree("Gore") };
        await test.Open();

        await Want(QueuePriority.Library, 1, 2);

        Assert.Equal(2, Service.WaitingCount);
        Assert.Empty(test.Asked);

        await Service.Configure(Service.Settings with { IsAllowed = true }, TestContext.Current.CancellationToken);

        Assert.Equal(0, Service.WaitingCount);
        Assert.Equal<uint>([1, 2], Assert.Single(test.Asked).Games);
        Assert.Equal(1, Service.Descriptions[1].Strength(1));
        test.Store.Verify(x => x.Dequeue("user", It.Is<IReadOnlyList<uint>>(ids => ids.Count == 2), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task NothingIsDescribedUntilThereIsATree()
    {
        await test.Open();

        Service.Expand([1]);
        await Want(QueuePriority.Results, 1);
        await Service.Write(1, "The blood", "", TestContext.Current.CancellationToken);

        Assert.Empty(Service.Tree.Descriptors);
        Assert.Empty(test.Asked);
        Assert.False(Service.IsRunning);
        test.Ai.Verify(x => x.Revise(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<TreeEvidence>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);

        await Service.Accept((await Service.Propose("", TestContext.Current.CancellationToken)).Changes, TestContext.Current.CancellationToken);

        Assert.Equal(["Gore", "Puzzles"], Service.Tree.Descriptors.Select(x => x.Name));
        Assert.Equal([1, 2], Assert.Single(test.Asked).Descriptors);
    }

    [Fact]
    public async Task JudgmentsAreOnlyAskedOfGamesTheUserIsLookingAt()
    {
        test.State = new()
        {
            Tree = test.Tree("Gore").Apply([test.Add("Tedious") with { DescriptorKind = DescriptorKind.Judgment }]).Tree,
            Settings = new() { IsAllowed = true }
        };
        await test.Open();

        await Want(QueuePriority.Library, 1);
        await Want(QueuePriority.Results, 2);
        await Want(QueuePriority.Results, 1);

        Assert.Equal([[1], [1, 2], [2]], test.Asked.Select(x => x.Descriptors));
    }

    [Fact]
    public async Task AGameTheAiWillNotDescribeGetsNoDescriptorsAndIsNotAskedAboutAgain()
    {
        test.State = new() { Tree = test.Tree("Gore"), Settings = new() { IsAllowed = false } };
        test.Ai.Setup(x => x.Describe(It.IsAny<PromptProvider>(), It.IsAny<IReadOnlyList<Descriptor>>(), It.Is<IReadOnlyList<GameDossier>>(games => games.Any(g => g.Game.AppId == 2)), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AiRefusedException("No."));
        await test.Open();
        await Want(QueuePriority.Library, 1, 2, 3);

        await Service.Configure(new() { IsAllowed = true }, TestContext.Current.CancellationToken);

        Assert.Equal(0, Service.WaitingCount);
        Assert.NotNull(Service.Descriptions[2].RefusedAt);
        Assert.Empty(Service.Descriptions[2].Present());
        Assert.Equal([1], Service.Descriptions[1].Present());
        Assert.Equal([1], Service.Descriptions[3].Present());

        await Want(QueuePriority.Results, 2);

        Assert.Equal(0, Service.WaitingCount);
    }

    [Fact]
    public async Task ReachingTheLimitKeepsGamesWaiting()
    {
        test.State = new() { Tree = test.Tree("Gore"), Settings = new() { IsAllowed = true } };
        test.Ai.Setup(x => x.Describe(It.IsAny<PromptProvider>(), It.IsAny<IReadOnlyList<Descriptor>>(), It.IsAny<IReadOnlyList<GameDossier>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AiUnavailableException("Limit reached.", test.Clock.Now.AddHours(1)));
        await test.Open();

        await Want(QueuePriority.Library, 1);
        await Want(QueuePriority.Library, 2);

        Assert.Equal("Limit reached.", Service.Problem);
        Assert.Equal(2, Service.WaitingCount);
        Assert.False(Service.IsRunning);
        test.Ai.Verify(x => x.Describe(It.IsAny<PromptProvider>(), It.IsAny<IReadOnlyList<Descriptor>>(), It.IsAny<IReadOnlyList<GameDossier>>(), It.IsAny<CancellationToken>()), Times.Once);
        Service.Close();
    }

    [Fact]
    public async Task RedescribingOnlyAsksAboutWhatIsNew()
    {
        test.State = new() { Tree = test.Tree("Gore"), Settings = new() { IsAllowed = true } };
        await test.Open();
        await Want(QueuePriority.Library, 1);
        IReadOnlyList<TreeChange> changes = [test.Add("Ghosts")];

        Assert.Equal(1, Service.Affected(changes));
        await Service.Accept(changes, TestContext.Current.CancellationToken);

        Assert.Equal(1, Service.OutdatedCount);
        Assert.Single(test.Asked);

        await Service.Redescribe(TestContext.Current.CancellationToken);

        Assert.Equal(0, Service.OutdatedCount);
        Assert.Equal([2], test.Asked[1].Descriptors);
        Assert.Equal([1, 2], Service.Descriptions[1].Present().Order());
    }

    [Fact]
    public async Task TheLastChangeToTheTreeCanBeUndoneWithoutReusingNumbers()
    {
        test.State = new() { Tree = test.Tree("Gore") };
        await test.Open();

        await Service.Accept([test.Add("Ghosts")], TestContext.Current.CancellationToken);
        Assert.True(Service.CanUndo);
        await Service.Undo(TestContext.Current.CancellationToken);

        Assert.Equal(["Gore"], Service.Tree.Descriptors.Select(x => x.Name));
        Assert.Equal(3, Service.Tree.NextId);
        Assert.False(Service.CanUndo);
    }

    [Fact]
    public async Task EveryChangeCanBeUndoneInTurn()
    {
        test.State = new() { Tree = test.Tree("Gore") };
        await test.Open();
        await Service.Accept([test.Add("Ghosts")], TestContext.Current.CancellationToken);
        await Service.Accept([new() { Kind = TreeChangeKind.Remove, Id = 1 }], TestContext.Current.CancellationToken);

        await Service.Undo(TestContext.Current.CancellationToken);

        Assert.Equal(["Gore", "Ghosts"], Service.Tree.Descriptors.Select(x => x.Name));

        await Service.Undo(TestContext.Current.CancellationToken);

        Assert.Equal(["Gore"], Service.Tree.Descriptors.Select(x => x.Name));
        Assert.False(Service.CanUndo);
    }

    [Fact]
    public async Task AResetTreeIsEmptyUntilItIsUndoneOrMadeAnew()
    {
        test.State = new()
        {
            Tree = test.Tree("Gore"),
            Settings = new() { IsAllowed = true },
            Notes = [new() { AppId = 1, Liked = "Blood", IsRead = true, Marks = [new() { DescriptorId = 1, IsLiked = true }] }]
        };
        await test.Open();

        await Service.Reset(TestContext.Current.CancellationToken);
        await Want(QueuePriority.Library, 2);

        Assert.Empty(Service.Tree.Descriptors);
        Assert.Empty(test.Asked);
        Assert.True(Service.CanUndo);
        test.Store.Verify(x => x.SaveExpandedSeeds("user", It.Is<IReadOnlyList<string>>(seeds => seeds.Count == 0), It.IsAny<CancellationToken>()));

        await Service.Undo(TestContext.Current.CancellationToken);

        Assert.Equal(["Gore"], Service.Tree.Descriptors.Select(x => x.Name));
        Assert.Equal(1, Assert.Single(Service.Note(1)!.Marks).DescriptorId);
        Assert.Equal([1], Assert.Single(test.Asked).Descriptors);
    }

    [Fact]
    public async Task ATreeMadeAfterAResetHasNotesReadAgain()
    {
        test.State = new()
        {
            Tree = test.Tree("Gore"),
            Settings = new() { IsAllowed = false },
            Notes = [new() { AppId = 1, Liked = "Blood", IsRead = true, Marks = [new() { DescriptorId = 1, IsLiked = true }] }]
        };
        await test.Open();
        await Service.Reset(TestContext.Current.CancellationToken);

        await Service.Accept([test.Add("Blood")], TestContext.Current.CancellationToken);

        Assert.False(Service.Note(1)!.IsRead);
        Assert.Empty(Service.Note(1)!.Marks);
    }

    [Fact]
    public async Task ResettingAbandonsWhatIsUnderWay()
    {
        TaskCompletionSource<IReadOnlyList<GameReading>> answer = new();
        test.State = new() { Tree = test.Tree("Gore"), Settings = new() { IsAllowed = true } };
        test.Ai.Setup(x => x.Describe(It.IsAny<PromptProvider>(), It.IsAny<IReadOnlyList<Descriptor>>(), It.IsAny<IReadOnlyList<GameDossier>>(), It.IsAny<CancellationToken>()))
            .Returns((PromptProvider _, IReadOnlyList<Descriptor> _, IReadOnlyList<GameDossier> _, CancellationToken cancellation) => answer.Task.WaitAsync(cancellation));
        await test.Open();
        await Want(QueuePriority.Library, 1);
        Assert.True(Service.IsRunning);

        await Service.Reset(TestContext.Current.CancellationToken);

        Assert.False(Service.IsRunning);
        Assert.Equal(1, Service.WaitingCount);
        Assert.Empty(Service.Descriptions);
    }

    [Fact]
    public async Task MergingMovesWhatGamesHadToTheDescriptorThatStays()
    {
        test.State = new()
        {
            Tree = test.Tree("Gore", "Blood"),
            Descriptions = [new() { AppId = 1, Ratings = new Dictionary<int, DescriptorRating> { [1] = new(DescriptorLevel.Absent, 1), [2] = new(DescriptorLevel.Core, 1) } }],
            Notes = [new() { AppId = 1, Liked = "Blood", IsRead = true, Marks = [new() { DescriptorId = 2, IsLiked = true }] }]
        };
        await test.Open();

        await Service.Accept([new() { Kind = TreeChangeKind.Merge, Id = 2, IntoId = 1 }], TestContext.Current.CancellationToken);

        Assert.Equal(1, Service.Descriptions[1].Strength(1));
        Assert.Equal(1, Assert.Single(Service.Note(1)!.Marks).DescriptorId);
    }

    [Fact]
    public async Task ANoteBecomesMarksWithNewDescriptorsWhereNoneSaysIt()
    {
        test.State = new() { Tree = test.Tree("Gore"), Settings = new() { IsAllowed = true } };
        test.Ai.Setup(x => x.ReadNote(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<GameDossier>(), It.IsAny<GameNote>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new() { DescriptorId = 1, IsLiked = true }, new() { IsLiked = false, Added = test.Add("Tedium") }]);
        await test.Open();

        await Service.Write(1, " The blood ", "Grinding", TestContext.Current.CancellationToken);

        GameNote note = Service.Note(1)!;
        Assert.True(note.IsRead);
        Assert.Equal("The blood", note.Liked);
        Assert.Equal([(1, true), (2, false)], note.Marks.Select(x => (x.DescriptorId, x.IsLiked)));
        Assert.Equal("Tedium", Service.Tree.Find(2)!.Name);

        await Service.Write(1, "", " ", TestContext.Current.CancellationToken);

        Assert.Null(Service.Note(1));
    }

    [Fact]
    public async Task NotesAreReadOneAtATimeAndBeforeGamesSoThatEachSeesWhatTheOthersAdded()
    {
        test.State = new()
        {
            Tree = test.Tree("Gore"),
            Settings = new() { IsAllowed = false },
            Notes = [new() { AppId = 1, Liked = "Salvaging wrecks" }, new() { AppId = 2, Liked = "Wreck salvage" }]
        };
        TaskCompletionSource<IReadOnlyList<NoteFinding>> first = new();
        List<int> seen = [];
        test.Ai.Setup(x => x.ReadNote(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<GameDossier>(), It.IsAny<GameNote>(), It.IsAny<CancellationToken>()))
            .Returns((PromptProvider _, DescriptorTree tree, GameDossier _, GameNote _, CancellationToken _) =>
            {
                seen.Add(tree.Descriptors.Count);
                return seen.Count == 1 ? first.Task : Task.FromResult<IReadOnlyList<NoteFinding>>([]);
            });
        await test.Open();
        await Want(QueuePriority.Library, 3);

        await Service.Configure(new() { IsAllowed = true }, TestContext.Current.CancellationToken);

        Assert.Single(seen);
        Assert.Empty(test.Asked);
        first.SetResult([new() { IsLiked = true, Added = test.Add("Salvage") }]);

        Assert.Equal([1, 2], seen);
        Assert.Single(test.Asked);
    }

    [Fact]
    public async Task ANoteBeingWrittenIsSavedButNotReadUntilItIsReleased()
    {
        test.State = new() { Tree = test.Tree("Gore"), Settings = new() { IsAllowed = true } };
        test.Ai.Setup(x => x.ReadNote(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<GameDossier>(), It.IsAny<GameNote>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new() { DescriptorId = 1, IsLiked = true }]);
        await test.Open();
        List<uint> told = [];
        Service.Described += told.AddRange;

        Service.Hold(1);
        await Service.Write(1, "Blo", "", TestContext.Current.CancellationToken);
        await Service.Write(1, "Blood", "", TestContext.Current.CancellationToken);

        Assert.Equal("Blood", Service.Note(1)!.Liked);
        Assert.False(Service.Note(1)!.IsRead);
        Assert.Empty(told);
        test.Store.Verify(x => x.SaveNote("user", It.Is<GameNote>(note => note.Liked == "Blood"), It.IsAny<CancellationToken>()));
        test.Ai.Verify(x => x.ReadNote(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<GameDossier>(), It.IsAny<GameNote>(), It.IsAny<CancellationToken>()), Times.Never);

        Service.Release(1);

        Assert.True(Service.Note(1)!.IsRead);
        Assert.Equal(1u, told[0]);
        test.Ai.Verify(x => x.ReadNote(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<GameDossier>(), It.Is<GameNote>(note => note.Liked == "Blood"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ANoteWrittenBackToWhatItWasIsNotReadAgain()
    {
        test.State = new()
        {
            Tree = test.Tree("Gore"),
            Settings = new() { IsAllowed = true },
            Notes = [new() { AppId = 1, Liked = "Blood", IsRead = true, Marks = [new() { DescriptorId = 1, IsLiked = true }] }]
        };
        await test.Open();

        Service.Hold(1);
        await Service.Write(1, "Bloody", "", TestContext.Current.CancellationToken);
        await Service.Write(1, "Blood", "", TestContext.Current.CancellationToken);
        Service.Release(1);

        Assert.True(Service.Note(1)!.IsRead);
        Assert.Equal(1, Assert.Single(Service.Note(1)!.Marks).DescriptorId);
        test.Ai.Verify(x => x.ReadNote(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<GameDossier>(), It.IsAny<GameNote>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task PickedSeedsAddToTheTreeOnceAndBeforeGamesAreDescribed()
    {
        test.State = new() { Tree = test.Tree("Gore"), Settings = new() { IsAllowed = false } };
        test.Ai.Setup(x => x.Expand(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<IReadOnlyList<GameDossier>>(), It.IsAny<IReadOnlyList<(GameNote Note, Appraisal? Appraisal)>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([test.Add("Ghosts")]);
        await test.Open();

        Service.Expand([2, 1]);
        await Want(QueuePriority.Results, 3);
        Assert.True(Service.IsExpanding([1, 2]));
        await Service.Configure(new() { IsAllowed = true }, TestContext.Current.CancellationToken);
        Service.Expand([1, 2]);

        Assert.False(Service.IsExpanding([1, 2]));
        Assert.Equal([1, 2], Assert.Single(test.Asked).Descriptors);
        test.Ai.Verify(x => x.Expand(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<IReadOnlyList<GameDossier>>(), It.IsAny<IReadOnlyList<(GameNote Note, Appraisal? Appraisal)>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TrendsNeverSuggestTakingOutWhatNotesSpeakOfThoughARequestMay()
    {
        test.State = new()
        {
            Tree = test.Tree("Gore", "Traps"),
            Notes = [new() { AppId = 1, Liked = "Blood", IsRead = true, Marks = [new() { DescriptorId = 1, IsLiked = true }] }]
        };
        List<TreeEvidence> told = [];
        test.Ai.Setup(x => x.Revise(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<TreeEvidence>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback((PromptProvider _, DescriptorTree _, TreeEvidence evidence, string _, CancellationToken _) => told.Add(evidence))
            .ReturnsAsync([new() { Kind = TreeChangeKind.Remove, Id = 1 }, new() { Kind = TreeChangeKind.Remove, Id = 2 }]);
        await test.Open();

        IReadOnlyList<TreeChange> suggested = (await Service.Propose(" ", TestContext.Current.CancellationToken)).Changes;
        IReadOnlyList<TreeChange> requested = (await Service.Propose("drop both", TestContext.Current.CancellationToken)).Changes;

        Assert.Equal([2], suggested.Select(x => x.Id));
        Assert.Equal([1, 2], requested.Select(x => x.Id));
        Assert.Equal(1, Assert.Single(told[0].Marks).DescriptorId);
    }

    [Fact]
    public async Task WhatPickedSeedsAddIsToldWhatWasWrittenOfThem()
    {
        test.State = new()
        {
            Tree = test.Tree("Gore"),
            Settings = new() { IsAllowed = true },
            Notes = [new() { AppId = 1, Liked = "Ghosts", IsRead = true }, new() { AppId = 9, Liked = "Puzzles", IsRead = true }]
        };
        await test.Open();
        Service.Appraised = x => x == 1 ? Appraisal.Love : null;

        Service.Expand([1, 2]);

        test.Ai.Verify(
            x => x.Expand(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<IReadOnlyList<GameDossier>>(), It.Is<IReadOnlyList<(GameNote Note, Appraisal? Appraisal)>>(notes => notes.Count == 1 && notes[0].Note.Liked == "Ghosts" && notes[0].Appraisal == Appraisal.Love), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GamesAreReadBeforeATreeIsMadeOrRevisedByTrendsButNotForARequest()
    {
        test.State = new() { Tree = test.Tree("Gore") };
        Service.Evidence = _ => Task.FromResult(new TreeEvidence { Games = [new() { AppId = 5, Name = "Five", Verdict = "Love", IsWanted = true }] });
        List<IReadOnlyList<string>> told = [];
        test.Ai.Setup(x => x.Revise(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<TreeEvidence>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback((PromptProvider _, DescriptorTree _, TreeEvidence evidence, string _, CancellationToken _) => told.Add(evidence.Games[0].Contents))
            .ReturnsAsync([]);
        await test.Open();

        await Service.Propose(string.Empty, TestContext.Current.CancellationToken);
        await Service.Propose("more traps", TestContext.Current.CancellationToken);

        Assert.Equal(["Thing of 5"], told[0]);
        Assert.Empty(told[1]);
    }

    [Fact]
    public async Task SuggestionsComeWithHowTheyFaredOnGamesAndWhatIsBeingDoneIsTold()
    {
        Service.Evidence = _ => Task.FromResult(new TreeEvidence { Games = [new() { AppId = 5, Name = "Five", Verdict = "Love", IsWanted = true }] });
        await test.Open();
        List<ProposalStage> stages = [];
        Service.Changed += () =>
        {
            if (Service.Proposing is { } now && (stages.Count == 0 || stages[^1] != now.Stage))
            {
                stages.Add(now.Stage);
            }
        };

        TreeProposal proposal = await Service.Propose(string.Empty, TestContext.Current.CancellationToken);

        Assert.Null(proposal.Problem);
        Assert.All(proposal.Changes, x => Assert.Equal((0, 1, 1, 1), (x.Id, x.Trial!.Fits, x.Trial.Checked, x.Trial.Wanted)));
        Assert.Equal([ProposalStage.Reading, ProposalStage.Suggesting, ProposalStage.Checking], stages);
        Assert.Null(Service.Proposing);
        Assert.Empty(Service.Descriptions);
    }

    [Fact]
    public async Task SuggestionsThatCannotBeTriedAreStillOffered()
    {
        Service.Evidence = _ => Task.FromResult(new TreeEvidence { Games = [new() { AppId = 5, Name = "Five", Verdict = "Love", IsWanted = true }] });
        test.Ai.Setup(x => x.Describe(It.IsAny<PromptProvider>(), It.IsAny<IReadOnlyList<Descriptor>>(), It.IsAny<IReadOnlyList<GameDossier>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AiUnavailableException("Full."));
        await test.Open();

        TreeProposal proposal = await Service.Propose(string.Empty, TestContext.Current.CancellationToken);

        Assert.Equal(2, proposal.Changes.Count);
        Assert.All(proposal.Changes, x => Assert.Null(x.Trial));
        Assert.Contains("Full.", proposal.Problem, StringComparison.Ordinal);
        Assert.Null(Service.Proposing);
    }

    [Fact]
    public async Task ClosingForgetsTheAccount()
    {
        test.State = new() { Tree = test.Tree("Gore") };
        await test.Open();
        await Want(QueuePriority.Library, 1);

        Service.Close();
        await Want(QueuePriority.Library, 2);

        Assert.False(Service.IsOpen);
        Assert.Empty(Service.Tree.Descriptors);
        Assert.Equal(0, Service.WaitingCount);
    }

    [Fact]
    public async Task FourRequestsOfTenGamesRunAtOnce()
    {
        test.State = new() { Tree = test.Tree("Gore"), Settings = new() { IsAllowed = true } };
        TaskCompletionSource<IReadOnlyList<GameReading>> answer = new();
        test.Ai.Setup(x => x.Describe(It.IsAny<PromptProvider>(), It.IsAny<IReadOnlyList<Descriptor>>(), It.IsAny<IReadOnlyList<GameDossier>>(), It.IsAny<CancellationToken>()))
            .Returns(answer.Task);
        await test.Open();

        await Want(QueuePriority.Library, Enumerable.Range(1, 55).Select(x => (uint)x).ToArray());

        Assert.Equal(40, Service.RunningCount);
        Assert.Equal(15, Service.WaitingCount);
        test.Ai.Verify(x => x.Describe(It.IsAny<PromptProvider>(), It.IsAny<IReadOnlyList<Descriptor>>(), It.Is<IReadOnlyList<GameDossier>>(games => games.Count == 10), It.IsAny<CancellationToken>()), Times.Exactly(4));
        Service.Close();
    }

    [Fact]
    public async Task TheAiSuggestsNoChangeToALockedDescriptor()
    {
        test.State = new() { Tree = test.Tree("Gore", "Puzzles", "Traps"), Locked = [1] };
        TreeEvidence? told = null;
        IReadOnlyList<TreeChange> suggested =
        [
            new() { Kind = TreeChangeKind.Redefine, Id = 1, Definition = "Other." },
            new() { Kind = TreeChangeKind.Rename, Id = 1, Name = "Blood" },
            new() { Kind = TreeChangeKind.Remove, Id = 1 },
            new() { Kind = TreeChangeKind.Merge, Id = 1, IntoId = 2 },
            new() { Kind = TreeChangeKind.Merge, Id = 2, IntoId = 1 },
            new() { Kind = TreeChangeKind.Remove, Id = 3 },
            test.Add("Ghosts")
        ];
        test.Ai.Setup(x => x.Revise(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<TreeEvidence>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback((PromptProvider _, DescriptorTree _, TreeEvidence evidence, string _, CancellationToken _) => told = evidence)
            .ReturnsAsync(suggested);
        await test.Open();

        IReadOnlyList<TreeChange> changes = (await Service.Propose("tidy up", TestContext.Current.CancellationToken)).Changes;

        Assert.Equal([(TreeChangeKind.Remove, 3), (TreeChangeKind.Add, 0)], changes.Select(x => (x.Kind, x.Id)));
        Assert.Equal([1], told!.Locked);
    }

    [Fact]
    public async Task AScoreSetByHandReplacesTheNotesAndIsKeptThroughUndoUntilTakenOff()
    {
        test.State = new()
        {
            Tree = test.Tree("Gore"),
            Notes = [new() { AppId = 1, Liked = "Blood", IsRead = true, Marks = [new() { DescriptorId = 1, IsLiked = true }] }]
        };
        await test.Open();
        await Service.Accept([test.Add("Ghosts")], TestContext.Current.CancellationToken);
        int changed = 0;
        int reordered = 0;
        Service.Changed += () => changed++;
        Service.Described += _ => reordered++;

        await Service.SetScore(1, -250, TestContext.Current.CancellationToken);
        await Service.SetScore(1, -100, TestContext.Current.CancellationToken);
        await Service.Undo(TestContext.Current.CancellationToken);

        Assert.Equal((-100, -100), (Service.SetScores[1], Service.Scores[1]));
        Assert.Equal(17, Service.NoteScores[1]);
        test.Store.Verify(x => x.SaveSetScores("user", It.Is<IReadOnlyDictionary<int, int>>(scores => scores.Count == 1), It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal((2, 2), (changed, reordered));

        await Service.SetScore(1, null, TestContext.Current.CancellationToken);

        Assert.Empty(Service.SetScores);
        Assert.Equal(17, Service.Scores[1]);
        test.Store.Verify(x => x.SaveSetScores("user", It.Is<IReadOnlyDictionary<int, int>>(scores => scores.Count == 0), It.IsAny<CancellationToken>()), Times.Once);

        await Service.SetScore(1, 50, TestContext.Current.CancellationToken);
        Service.Close();

        Assert.Empty(Service.SetScores);
    }

    [Fact]
    public async Task ScoresSetByHandAreReadWithTheTree()
    {
        test.State = new() { Tree = test.Tree("Gore"), SetScores = new Dictionary<int, int> { [1] = 67 } };

        await test.Open();

        Assert.Equal(67, Service.Scores[1]);
    }

    [Fact]
    public async Task TrendsNeverSuggestTakingOutWhatWasGivenAScore()
    {
        test.State = new() { Tree = test.Tree("Gore", "Traps"), SetScores = new Dictionary<int, int> { [1] = -50, [9] = 17 } };
        List<TreeEvidence> told = [];
        test.Ai.Setup(x => x.Revise(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<TreeEvidence>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback((PromptProvider _, DescriptorTree _, TreeEvidence evidence, string _, CancellationToken _) => told.Add(evidence))
            .ReturnsAsync([new() { Kind = TreeChangeKind.Remove, Id = 1 }, new() { Kind = TreeChangeKind.Remove, Id = 2 }]);
        await test.Open();

        IReadOnlyList<TreeChange> suggested = (await Service.Propose(string.Empty, TestContext.Current.CancellationToken)).Changes;

        Assert.Equal([2], suggested.Select(x => x.Id));
        Assert.Equal([(1, -50)], told[0].SetScores.Select(x => (x.Key, x.Value)));
    }

    [Fact]
    public async Task MergingCarriesAScoreSetByHandToTheDescriptorThatStays()
    {
        test.State = new() { Tree = test.Tree("Gore", "Blood", "Traps", "Snares"), SetScores = new Dictionary<int, int> { [1] = 50, [3] = 17, [4] = -17 } };
        await test.Open();

        await Service.Accept([new() { Kind = TreeChangeKind.Merge, Id = 1, IntoId = 2 }, new() { Kind = TreeChangeKind.Merge, Id = 3, IntoId = 4 }], TestContext.Current.CancellationToken);

        Assert.Equal([(2, 50), (4, -17)], Service.Scores.OrderBy(x => x.Key).Select(x => (x.Key, x.Value)));
        test.Store.Verify(x => x.SaveSetScores("user", It.Is<IReadOnlyDictionary<int, int>>(scores => scores[2] == 50), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ALockIsKeptThroughUndoUntilTakenOff()
    {
        test.State = new() { Tree = test.Tree("Gore") };
        await test.Open();
        await Service.Accept([test.Add("Ghosts")], TestContext.Current.CancellationToken);
        int changed = 0;
        Service.Changed += () => changed++;

        await Service.Lock(1, true, TestContext.Current.CancellationToken);
        await Service.Lock(1, true, TestContext.Current.CancellationToken);
        await Service.Undo(TestContext.Current.CancellationToken);

        Assert.Equal([1], Service.Locked);
        Assert.Equal(2, changed);
        test.Store.Verify(x => x.SaveLocked("user", It.Is<IReadOnlyList<int>>(ids => ids.Count == 1), It.IsAny<CancellationToken>()), Times.Once);

        await Service.Lock(1, false, TestContext.Current.CancellationToken);

        Assert.Empty(Service.Locked);
        test.Store.Verify(x => x.SaveLocked("user", It.Is<IReadOnlyList<int>>(ids => ids.Count == 0), It.IsAny<CancellationToken>()), Times.Once);

        await Service.Lock(1, true, TestContext.Current.CancellationToken);
        Service.Close();

        Assert.Empty(Service.Locked);
    }

    private Task Want(QueuePriority priority, params uint[] appIds)
        => Service.Want(appIds, priority, TestContext.Current.CancellationToken);
}
