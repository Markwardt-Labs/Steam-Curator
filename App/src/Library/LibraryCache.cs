namespace Markwardt.SteamCurator;

/// <summary>Keeps the lists of the last account to be shown, between runs of the application.</summary>
internal interface ILibraryCache
{
    /// <summary>Reads an account's lists.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The lists, or null if none are saved for the account or they cannot be read.</returns>
    Task<LibrarySnapshot?> Load(string account, CancellationToken cancellation = default);

    /// <summary>Saves an account's lists, replacing any saved before.</summary>
    /// <param name="snapshot">The lists.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when the lists are saved.</returns>
    /// <exception cref="IOException">The file could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Writing the file is not permitted.</exception>
    Task Save(LibrarySnapshot snapshot, CancellationToken cancellation = default);

    /// <summary>Removes any saved lists.</summary>
    /// <param name="cancellation">Abandons the removal.</param>
    /// <returns>A task that completes when nothing is saved.</returns>
    /// <exception cref="IOException">The file could not be removed.</exception>
    /// <exception cref="UnauthorizedAccessException">Removing the file is not permitted.</exception>
    Task Delete(CancellationToken cancellation = default);
}

/// <summary>Keeps the lists in a JSON file.</summary>
/// <param name="directory">The directory holding the file, created when first needed.</param>
internal sealed class LibraryCache(string directory) : ILibraryCache
{
    private readonly string path = Path.Combine(directory, "library.json");
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly JsonSerializerOptions options = new() { IgnoreReadOnlyProperties = true };

    /// <inheritdoc />
    public async Task<LibrarySnapshot?> Load(string account, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            await using FileStream stream = File.OpenRead(path);
            LibrarySnapshot? snapshot = await JsonSerializer.DeserializeAsync<LibrarySnapshot>(stream, options, cancellation);

            // Steam account names ignore case.
            return snapshot is { Games: not null, Info: not null, Tags: not null } && string.Equals(snapshot.Account, account, StringComparison.OrdinalIgnoreCase)
                ? snapshot
                : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task Save(LibrarySnapshot snapshot, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            if (OperatingSystem.IsWindows())
            {
                Directory.CreateDirectory(directory);
            }
            else
            {
                // The saved session shares this directory.
                Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }

            // Written aside and moved into place, so that an interrupted save leaves the old lists whole.
            string temporary = $"{path}.new";
            await using (FileStream stream = File.Create(temporary))
            {
                await JsonSerializer.SerializeAsync(stream, snapshot, options, cancellation);
            }

            File.Move(temporary, path, true);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task Delete(CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            if (Directory.Exists(directory))
            {
                File.Delete(path);
                File.Delete($"{path}.new");
            }
        }
        finally
        {
            gate.Release();
        }
    }
}
