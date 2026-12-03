namespace Markwardt.SteamCurator.Tests;

/// <summary>Builds the collaborators shared by tests.</summary>
internal sealed class TestPrompts
{
    /// <summary>Creates a prompt whose dispatcher runs work immediately on the calling thread.</summary>
    /// <returns>The prompt.</returns>
    public SteamGuardPrompt Create()
    {
        Mock<IUiDispatcher> dispatcher = new();
        dispatcher.Setup(x => x.Invoke(It.IsAny<Func<Task<string>>>())).Returns((Func<Task<string>> action) => action());
        dispatcher.Setup(x => x.Invoke(It.IsAny<Func<Task<bool>>>())).Returns((Func<Task<bool>> action) => action());
        return new(dispatcher.Object);
    }
}
