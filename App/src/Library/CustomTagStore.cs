namespace Markwardt.SteamCurator;

/// <summary>Keeps each account's custom tags. Steam has no record of them.</summary>
internal interface ICustomTagStore
{
    /// <summary>Reads an account's tags.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The tags, of which there are none if none were saved.</returns>
    /// <exception cref="IOException">The file could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Reading the file is not permitted.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    Task<CustomTagSet> Load(string account, CancellationToken cancellation = default);

    /// <summary>Replaces an account's tags.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="tags">The tags.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when they are saved.</returns>
    /// <exception cref="IOException">The file could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Writing the file is not permitted.</exception>
    /// <exception cref="InvalidDataException">The file is damaged, and so was left as it is.</exception>
    Task Save(string account, CustomTagSet tags, CancellationToken cancellation = default);
}

/// <summary>Keeps the custom tags of every account in one JSON file.</summary>
/// <param name="directory">The directory holding the file, created when first needed.</param>
internal sealed class CustomTagStore(string directory) : ICustomTagStore
{
    private readonly string path = Path.Combine(directory, "custom-tags.json");
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly JsonSerializerOptions options = new() { WriteIndented = true };

    /// <inheritdoc />
    public async Task<CustomTagSet> Load(string account, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            return (await Read(cancellation)).GetValueOrDefault(Key(account)) ?? new();
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task Save(string account, CustomTagSet tags, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            // Reading first means that a damaged file fails the change instead of being written over.
            Dictionary<string, CustomTagSet> accounts = await Read(cancellation);
            accounts[Key(account)] = tags;
            await Write(accounts, cancellation);
        }
        finally
        {
            gate.Release();
        }
    }

    // Steam account names ignore case.
    private string Key(string account)
        => account.ToLowerInvariant();

    private async Task<Dictionary<string, CustomTagSet>> Read(CancellationToken cancellation = default)
    {
        if (!File.Exists(path))
        {
            return [];
        }

        string damaged = $"The custom tags file is damaged: {path}";
        try
        {
            await using FileStream stream = File.OpenRead(path);
            Dictionary<string, CustomTagSet>? accounts = await JsonSerializer.DeserializeAsync<Dictionary<string, CustomTagSet>>(stream, options, cancellation);
            return accounts is not null && accounts.Values.All(IsWhole) ? accounts : throw new InvalidDataException(damaged);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(damaged, exception);
        }
    }

    // JSON can put a null wherever the types say there is none.
    private bool IsWhole(CustomTagSet? set)
        => set is { Tags: not null, Games: not null } && set.Tags.All(x => x is { Name: not null }) && set.Games.Values.All(x => x is not null);

    private async Task Write(Dictionary<string, CustomTagSet> accounts, CancellationToken cancellation = default)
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

        // Written aside and moved into place, so that an interrupted save leaves the old tags whole.
        string temporary = $"{path}.new";
        await using (FileStream stream = File.Create(temporary))
        {
            await JsonSerializer.SerializeAsync(stream, accounts, options, cancellation);
        }

        File.Move(temporary, path, true);
    }
}
