namespace Markwardt.SteamCurator;

/// <summary>Keeps each account's views.</summary>
internal interface IViewStore
{
    /// <summary>Reads an account's views.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The views, which are only a Default view filtering by nothing if none were saved.</returns>
    /// <exception cref="IOException">A file could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Reading a file is not permitted.</exception>
    /// <exception cref="InvalidDataException">A file is damaged.</exception>
    Task<SavedViews> Load(string account, CancellationToken cancellation = default);

    /// <summary>Replaces an account's views.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="views">The views.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when they are saved.</returns>
    /// <exception cref="IOException">The file could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Writing the file is not permitted.</exception>
    /// <exception cref="InvalidDataException">The file is damaged, and so was left as it is.</exception>
    Task Save(string account, SavedViews views, CancellationToken cancellation = default);
}

/// <summary>Keeps the views of every account in one JSON file.</summary>
/// <param name="directory">The directory holding the file, created when first needed.</param>
internal sealed class ViewStore(string directory) : IViewStore
{
    private readonly string path = Path.Combine(directory, "views.json");

    // Where earlier versions kept the one set of filters an account started with.
    private readonly string defaultsPath = Path.Combine(directory, "defaults.json");
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly JsonSerializerOptions options = new() { WriteIndented = true, IgnoreReadOnlyProperties = true };

    /// <inheritdoc />
    public async Task<SavedViews> Load(string account, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            if ((await Read<SavedViews>(path, IsWhole, cancellation)).GetValueOrDefault(Key(account)) is SavedViews views)
            {
                return views;
            }

            FilterSet? earlier = (await Read<FilterSet>(defaultsPath, IsWhole, cancellation)).GetValueOrDefault(Key(account));
            return new() { Default = earlier ?? new() };
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task Save(string account, SavedViews views, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            // Reading first means that a damaged file fails the change instead of being written over.
            Dictionary<string, SavedViews> accounts = await Read<SavedViews>(path, IsWhole, cancellation);
            accounts[Key(account)] = views;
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

    private async Task<Dictionary<string, T>> Read<T>(string file, Func<T, bool> isWhole, CancellationToken cancellation = default)
        where T : class
    {
        if (!File.Exists(file))
        {
            return [];
        }

        string damaged = $"The views file is damaged: {file}";
        try
        {
            await using FileStream stream = File.OpenRead(file);
            Dictionary<string, T>? accounts = await JsonSerializer.DeserializeAsync<Dictionary<string, T>>(stream, options, cancellation);
            return accounts is not null && accounts.Values.All(x => x is not null && isWhole(x)) ? accounts : throw new InvalidDataException(damaged);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(damaged, exception);
        }
    }

    // JSON can put a null wherever the types say there is none.
    private bool IsWhole(FilterSet? filters)
        => filters is { IncludedTags: not null, ExcludedTags: not null, IncludedCustomTags: not null, ExcludedCustomTags: not null, Appraisals: not null, Rating: not null, Release: not null, Price: not null }
            && filters.IncludedTags.Concat(filters.ExcludedTags).All(x => x is { Name: not null });

    private bool IsWhole(SavedViews views)
        => IsWhole(views.Default) && views.Named is not null && views.Named.All(x => x is { Name: not null } && IsWhole(x.Filters));

    private async Task Write(Dictionary<string, SavedViews> accounts, CancellationToken cancellation = default)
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

        // Written aside and moved into place, so that an interrupted save leaves the old views whole.
        string temporary = $"{path}.new";
        await using (FileStream stream = File.Create(temporary))
        {
            await JsonSerializer.SerializeAsync(stream, accounts, options, cancellation);
        }

        File.Move(temporary, path, true);
    }
}
