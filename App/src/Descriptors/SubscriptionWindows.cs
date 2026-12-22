namespace Markwardt.SteamCurator;

/// <summary>Notes how full the subscription's windows were last said to be.</summary>
internal sealed class SubscriptionWindows : IObserver<PromptEvent>
{
    /// <summary>Gets the windows last said.</summary>
    public IReadOnlyList<PromptWindow> Latest { get; private set; } = [];

    /// <inheritdoc />
    public void OnCompleted()
    {
    }

    /// <inheritdoc />
    public void OnError(Exception error)
    {
    }

    /// <inheritdoc />
    public void OnNext(PromptEvent value)
    {
        if (value is PromptWindowsEvent windows)
        {
            Latest = windows.Windows;
        }
    }
}
