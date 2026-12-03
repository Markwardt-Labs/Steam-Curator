namespace Markwardt.SteamCurator.Tests;

public sealed class SteamGuardPromptTests
{
    private readonly SteamGuardPrompt prompt = new TestPrompts().Create();

    [Fact]
    public async Task DeviceCodeReturnsTheTrimmedInput()
    {
        Task<string> code = prompt.GetDeviceCodeAsync(false);
        Assert.True(prompt.IsCodeRequested);
        Assert.False(prompt.SubmitCodeCommand.CanExecute(null));

        prompt.Code = " AB12C ";
        prompt.SubmitCodeCommand.Execute(null);

        Assert.Equal("AB12C", await code);
        Assert.False(prompt.IsCodeRequested);
    }

    [Fact]
    public void EmailCodeNamesTheAddressAndReportsAWrongCode()
    {
        _ = prompt.GetEmailCodeAsync("example.com", true);

        Assert.Equal("That code was not accepted. Enter the code Steam emailed to example.com.", prompt.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConfirmationReturnsTheChoice(bool useApp)
    {
        Task<bool> choice = prompt.AcceptDeviceConfirmationAsync();

        (useApp ? prompt.ApproveInAppCommand : prompt.EnterCodeCommand).Execute(null);

        Assert.Equal(useApp, await choice);
        Assert.False(prompt.IsConfirmationRequested);
    }

    [Fact]
    public async Task ResetCancelsPendingChallenges()
    {
        Task<string> code = prompt.GetDeviceCodeAsync(false);
        Task<bool> choice = prompt.AcceptDeviceConfirmationAsync();

        prompt.Reset();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => code);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => choice);
        Assert.Null(prompt.Message);
        Assert.False(prompt.IsCodeRequested);
        Assert.False(prompt.IsConfirmationRequested);
    }
}
