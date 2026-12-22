using Markwardt.LiveAi.Testing;

namespace Markwardt.SteamCurator.Tests;

public sealed class DescriberAiTests
{
    private readonly FakePrompter prompter = new();
    private readonly DescriberAi ai;
    private readonly IReadOnlyList<Descriptor> descriptors =
    [
        new() { Id = 1, Name = "Gore", Definition = "Shows gore.", Category = "Violence" },
        new() { Id = 2, Name = "Tedious", Definition = "Is tedious.", Category = "Play", Kind = DescriptorKind.Judgment },
        new() { Id = 3, Name = "Ghosts", Definition = "Has ghosts.", Category = "Creatures" }
    ];

    private readonly GameDossier game = new() { Game = new() { AppId = 7, Name = "Seven" }, PositiveReviews = ["Good", "Great"] };

    public DescriberAiTests()
        => ai = new(prompter, Path.GetTempPath());

    [Fact]
    public async Task DescribesAtBalancedCapabilityAndMediumEffortAndLeavesNoConversationBehind()
    {
        prompter.OnCreate = x => x.Reply(new DescribeAnswer { Games = [new() { Key = 0, Core = [1, 99], Unknown = [2] }, new() { Key = 5 }] });

        GameReading reading = Assert.Single(await Describe());

        Assert.Equal(7u, reading.AppId);
        Assert.Equal(
            new Dictionary<int, DescriptorLevel> { [1] = DescriptorLevel.Core, [2] = DescriptorLevel.Unknown, [3] = DescriptorLevel.Absent },
            reading.Levels);
        FakePromptSession session = Assert.Single(Sessions);
        Assert.Equal(PromptCapability.Balanced, session.Configuration.Capability);
        Assert.Equal(PromptEffort.Medium, session.Configuration.Effort);
        Assert.Contains("under 18", session.Configuration.Instructions, StringComparison.Ordinal);
        Assert.True(session.IsDisposed);
        Assert.Empty(prompter.Sessions);
    }

    [Fact]
    public async Task UsesTheChosenTool()
    {
        prompter.OnCreate = x => x.Reply(new DescribeAnswer { Games = [] });

        await ai.Describe(PromptProvider.Codex, descriptors, [game], TestContext.Current.CancellationToken);

        Assert.IsType<CodexSetup>(Assert.Single(prompter.Created));
    }

    [Fact]
    public async Task AnAnswerThatCannotBeReadIsARefusal()
    {
        prompter.OnCreate = x => x.Reply("I would rather not.");

        await Assert.ThrowsAsync<AiRefusedException>(Describe);
    }

    [Theory]
    [InlineData("Usage limit reached.", "limit")]
    [InlineData("The tool is not logged in.", "not logged in")]
    public async Task AFailingToolIsUnavailable(string failure, string expected)
    {
        prompter.OnCreate = x => x.Fail(failure);

        AiUnavailableException exception = await Assert.ThrowsAsync<AiUnavailableException>(Describe);

        Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ProposesChangesAndAddedDescriptors()
    {
        prompter.OnCreate = x => x.Reply(new ChangeAnswer { Changes = [new() { Kind = TreeChangeKind.Add, Name = "Riddles", Definition = "Has riddles.", Category = "Play", IsJudgment = true }] });

        TreeChange change = Assert.Single(await ai.Revise(PromptProvider.Claude, new(), new(), string.Empty, TestContext.Current.CancellationToken));

        Assert.Equal(("Riddles", DescriptorKind.Judgment), (change.Name, change.DescriptorKind));

        prompter.OnCreate = x => x.Reply(new AddedAnswer { Added = [new() { Name = "Traps", Definition = "Has traps.", Category = "Play" }] });

        change = Assert.Single(await ai.Expand(PromptProvider.Claude, new(), [game], TestContext.Current.CancellationToken));

        Assert.Equal((TreeChangeKind.Add, "Traps"), (change.Kind, change.Name));
    }

    [Fact]
    public async Task ReadsANoteIntoMarksOfDescriptorsThereOrNew()
    {
        DescriptorTree tree = new() { Descriptors = descriptors };
        prompter.OnCreate = x => x.Reply(new NoteAnswer
        {
            Marks = [new() { Id = 1, Liked = true }, new() { Id = 42, Liked = true }, new() { Liked = false, Name = "Grind" }, new() { Liked = false }]
        });

        IReadOnlyList<NoteFinding> findings = await ai.ReadNote(PromptProvider.Claude, tree, game, new() { AppId = 7, Liked = "Gore" }, TestContext.Current.CancellationToken);

        Assert.Equal(2, findings.Count);
        Assert.Equal((1, true, null), (findings[0].DescriptorId, findings[0].IsLiked, findings[0].Added));
        Assert.Equal(("Grind", false), (findings[1].Added!.Name, findings[1].IsLiked));
    }

    [Theory]
    [InlineData(false, "", "built from the trends", "as the player asks")]
    [InlineData(false, "more traps", "built from the trends", "as the player asks")]
    [InlineData(true, "", "fit the trends", "as the player asks")]
    [InlineData(true, "more traps", "as the player asks", "fit the trends")]
    public async Task ATreeComesFromTrendsAndIsThenChangedByThemOrByRequestAlone(bool hasTree, string request, string asked, string notAsked)
    {
        prompter.OnCreate = x =>
        {
            Sessions.Add(x);
            x.Reply(new ChangeAnswer { Changes = [] });
        };
        TreeEvidence evidence = new() { Trends = [("Gore", true, 4, 1)], Games = [("Seven", "Love", "Gore")] };

        await ai.Revise(PromptProvider.Claude, hasTree ? new() { Descriptors = descriptors } : new(), evidence, request, TestContext.Current.CancellationToken);

        string sent = Assert.Single(Assert.Single(Sessions).Prompts).Text;
        Assert.Contains(asked, sent, StringComparison.Ordinal);
        Assert.DoesNotContain(notAsked, sent, StringComparison.Ordinal);
        Assert.Contains("GamesWanted", sent, StringComparison.OrdinalIgnoreCase);
    }

    private List<FakePromptSession> Sessions { get; } = [];

    private Task<IReadOnlyList<GameReading>> Describe()
    {
        Action<FakePromptSession>? script = prompter.OnCreate;
        prompter.OnCreate = x =>
        {
            Sessions.Add(x);
            script?.Invoke(x);
        };
        return ai.Describe(PromptProvider.Claude, descriptors, [game], TestContext.Current.CancellationToken);
    }
}
