namespace Markwardt.SteamCurator;

/// <summary>Runs work on the UI thread.</summary>
internal interface IUiDispatcher
{
    /// <summary>Starts work on the UI thread and waits for it to complete.</summary>
    /// <typeparam name="T">The type of the work's result.</typeparam>
    /// <param name="action">The work.</param>
    /// <returns>The work's result.</returns>
    Task<T> Invoke<T>(Func<Task<T>> action);
}

/// <inheritdoc />
internal sealed class UiDispatcher : IUiDispatcher
{
    /// <inheritdoc />
    public Task<T> Invoke<T>(Func<Task<T>> action)
        => Dispatcher.UIThread.InvokeAsync(action);
}
