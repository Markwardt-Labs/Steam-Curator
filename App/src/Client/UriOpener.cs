namespace Markwardt.SteamCurator;

/// <summary>Hands an address or a folder to the program this computer opens it with.</summary>
internal interface IUriOpener
{
    /// <summary>Opens an address, such as a <c>steam://</c> link, or a folder.</summary>
    /// <param name="target">The address or the path.</param>
    /// <returns>A task that completes when it has been handed over.</returns>
    /// <exception cref="SteamClientException">Nothing could be started to open it.</exception>
    Task Open(string target);
}

/// <inheritdoc cref="IUriOpener" />
internal sealed class UriOpener : IUriOpener
{
    /// <inheritdoc />
    public async Task Open(string target)
    {
        try
        {
            // Off the caller's context, since starting a program can block.
            await Task.Run(() =>
            {
                using Process? started = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            });
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            throw new SteamClientException("Nothing on this computer could open it. Is Steam installed?", exception);
        }
    }
}
