namespace Markwardt.SteamCurator.Tests;

/// <summary>Builds a descriptor service over a mocked file, reader and AI, which keeps what it is given.</summary>
internal sealed class TestDescribing
{
    /// <summary>Initializes a new instance of the <see cref="TestDescribing"/> class.</summary>
    public TestDescribing()
    {
        Store.Setup(x => x.Load("user", It.IsAny<CancellationToken>())).ReturnsAsync(() => State);
        Store.Setup(x => x.LoadDossiers("user", It.IsAny<IReadOnlyList<uint>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, IReadOnlyList<uint> ids, CancellationToken _) => ids.ToDictionary(x => x, Dossier));
        Reader.Setup(x => x.Read("user", It.IsAny<IReadOnlyList<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, IReadOnlyList<uint> ids, string _, CancellationToken _) => ids.ToDictionary(x => x, Dossier));
        Ai.Setup(x => x.Describe(It.IsAny<PromptProvider>(), It.IsAny<IReadOnlyList<Descriptor>>(), It.IsAny<IReadOnlyList<GameDossier>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PromptProvider _, IReadOnlyList<Descriptor> asked, IReadOnlyList<GameDossier> games, CancellationToken _) =>
            {
                Asked.Add((games.Select(x => x.Game.AppId).ToArray(), asked.Select(x => x.Id).ToArray()));
                return games.Select(game => new GameReading { AppId = game.Game.AppId, Levels = asked.ToDictionary(x => x.Id, _ => DescriptorLevel.Core) }).ToList();
            });
        Ai.Setup(x => x.Revise(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<TreeEvidence>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Add("Gore"), Add("Puzzles")]);
        Ai.Setup(x => x.Observe(It.IsAny<PromptProvider>(), It.IsAny<IReadOnlyList<GameDossier>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PromptProvider _, IReadOnlyList<GameDossier> games, CancellationToken _) => games.Select(x => new GameObservation { AppId = x.Game.AppId, Contents = [$"Thing of {x.Game.AppId}"] }).ToList());
        Ai.Setup(x => x.Expand(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<IReadOnlyList<GameDossier>>(), It.IsAny<IReadOnlyList<(GameNote Note, Appraisal? Appraisal)>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        Ai.Setup(x => x.ReadNote(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<GameDossier>(), It.IsAny<GameNote>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        Service = new DescriptorService(Store.Object, Reader.Object, Ai.Object, Clock);
    }

    /// <summary>Gets the mocked file.</summary>
    public Mock<IDescriptorStore> Store { get; } = new();

    /// <summary>Gets the mocked reading of games.</summary>
    public Mock<IDossierReader> Reader { get; } = new();

    /// <summary>Gets the mocked AI, which by default finds every descriptor at the core of every game.</summary>
    public Mock<IDescriberAi> Ai { get; } = new();

    /// <summary>Gets the clock.</summary>
    public TestClock Clock { get; } = new();

    /// <summary>Gets the games and descriptors of every request to describe.</summary>
    public List<(uint[] Games, int[] Descriptors)> Asked { get; } = [];

    /// <summary>Gets or sets what the file holds.</summary>
    public DescriptorState State { get; set; } = new() { Settings = new() { IsAllowed = true } };

    /// <summary>Gets the service under test.</summary>
    public DescriptorService Service { get; }

    /// <summary>Makes the change that adds a descriptor.</summary>
    /// <param name="name">Its name.</param>
    /// <returns>The change.</returns>
    public TreeChange Add(string name)
        => new() { Kind = TreeChangeKind.Add, Name = name, Definition = $"Has {name}." };

    /// <summary>Builds a tree of descriptors with the given names, numbered from one.</summary>
    /// <param name="names">The names.</param>
    /// <returns>The tree.</returns>
    public DescriptorTree Tree(params string[] names)
        => new DescriptorTree().Apply(names.Select(Add).ToList()).Tree;

    /// <summary>Opens the service for the account.</summary>
    /// <returns>A task.</returns>
    public Task Open()
        => Service.Open("user", "US", TestContext.Current.CancellationToken);

    private GameDossier Dossier(uint appId)
        => new() { Game = new() { AppId = appId, Name = $"Game {appId}" } };
}
