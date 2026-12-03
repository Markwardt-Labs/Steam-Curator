namespace Markwardt.SteamCurator;

/// <summary>Keeps the Steam session between runs of the application.</summary>
internal interface ISessionStore
{
    /// <summary>Reads the saved session.</summary>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The session, or null if none is saved or it cannot be read.</returns>
    Task<SteamSession?> Load(CancellationToken cancellation = default);

    /// <summary>Saves a session, replacing any saved before.</summary>
    /// <param name="session">The session.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when the session is saved.</returns>
    /// <exception cref="IOException">The file could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Writing the file is not permitted.</exception>
    Task Save(SteamSession session, CancellationToken cancellation = default);

    /// <summary>Removes any saved session.</summary>
    /// <param name="cancellation">Abandons the removal.</param>
    /// <returns>A task that completes when nothing is saved.</returns>
    /// <exception cref="IOException">The file could not be removed.</exception>
    /// <exception cref="UnauthorizedAccessException">Removing the file is not permitted.</exception>
    Task Delete(CancellationToken cancellation = default);
}

/// <summary>
/// Keeps the session in a file. On Windows it is encrypted for the current user; elsewhere it is only protected by
/// being readable by its owner alone.
/// </summary>
/// <param name="directory">The directory holding the file, created when first needed.</param>
internal sealed class SessionStore(string directory) : ISessionStore
{
    private readonly string path = Path.Combine(directory, "session");

    /// <inheritdoc />
    public async Task<SteamSession?> Load(CancellationToken cancellation = default)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            byte[] data = await File.ReadAllBytesAsync(path, cancellation);
            if (OperatingSystem.IsWindows())
            {
                data = ProtectedData.Unprotect(data, null, DataProtectionScope.CurrentUser);
            }

            SteamSession? session = JsonSerializer.Deserialize<SteamSession>(data);
            return string.IsNullOrEmpty(session?.AccountName) || string.IsNullOrEmpty(session.RefreshToken) ? null : session;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CryptographicException or JsonException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task Save(SteamSession session, CancellationToken cancellation = default)
    {
        byte[] data = JsonSerializer.SerializeToUtf8Bytes(session);
        FileStreamOptions options = new() { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (OperatingSystem.IsWindows())
        {
            data = ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser);
            Directory.CreateDirectory(directory);
        }
        else
        {
            // Set at creation, so the token is never in a file that others can read.
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        // Written aside and moved into place, so that an interrupted save leaves no partial session.
        string temporary = $"{path}.new";
        File.Delete(temporary);
        await using (FileStream stream = new(temporary, options))
        {
            await stream.WriteAsync(data, cancellation);
        }

        File.Move(temporary, path, true);
    }

    /// <inheritdoc />
    public Task Delete(CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        if (Directory.Exists(directory))
        {
            File.Delete(path);
            File.Delete($"{path}.new");
        }

        return Task.CompletedTask;
    }
}
