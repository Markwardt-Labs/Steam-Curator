namespace Markwardt.SteamCurator;

/// <summary>
/// The JSON files that earlier versions of the app kept in place of the databases, each holding every account's. They are
/// read once to bring an account's into its database.
/// </summary>
internal interface IEarlierFiles
{
    /// <summary>Reads an account's appraisals.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The appraisals by application id, as they were written.</returns>
    /// <exception cref="IOException">The file could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Reading the file is not permitted.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    Task<IReadOnlyDictionary<uint, string>> Appraisals(string account, CancellationToken cancellation = default);

    /// <summary>Reads an account's custom tags.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The tags, or null if none were saved.</returns>
    /// <exception cref="IOException">The file could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Reading the file is not permitted.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    Task<CustomTagSet?> CustomTags(string account, CancellationToken cancellation = default);

    /// <summary>Reads an account's views, or the one set of default filters kept before there were views.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The views, or null if neither was saved.</returns>
    /// <exception cref="IOException">A file could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Reading a file is not permitted.</exception>
    /// <exception cref="InvalidDataException">A file is damaged.</exception>
    Task<SavedViews?> Views(string account, CancellationToken cancellation = default);

    /// <summary>Reads the lists last read of an account.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The lists, or null if those saved are not the account's or cannot be read.</returns>
    Task<LibrarySnapshot?> Library(string account, CancellationToken cancellation = default);

    /// <summary>Removes the saved lists, which unlike the other files hold nothing that cannot be read from Steam again.</summary>
    void RemoveLibrary();
}

/// <inheritdoc cref="IEarlierFiles" />
/// <param name="directory">The directory holding the files.</param>
internal sealed class EarlierFiles(string directory) : IEarlierFiles
{
    private readonly JsonSerializerOptions options = new() { IgnoreReadOnlyProperties = true };

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<uint, string>> Appraisals(string account, CancellationToken cancellation = default)
        => (await Read<Dictionary<uint, string>>("appraisals.json", "appraisals", _ => true, cancellation)).GetValueOrDefault(Key(account))
            ?? new Dictionary<uint, string>();

    /// <inheritdoc />
    public async Task<CustomTagSet?> CustomTags(string account, CancellationToken cancellation = default)
        => (await Read<CustomTagSet>("custom-tags.json", "custom tags", x => x?.IsWhole == true, cancellation)).GetValueOrDefault(Key(account));

    /// <inheritdoc />
    public async Task<SavedViews?> Views(string account, CancellationToken cancellation = default)
    {
        if ((await Read<SavedViews>("views.json", "views", x => x?.IsWhole == true, cancellation)).GetValueOrDefault(Key(account)) is SavedViews views)
        {
            return views;
        }

        Dictionary<string, FilterSet> defaults = await Read<FilterSet>("defaults.json", "views", x => x?.IsWhole == true, cancellation);
        return defaults.GetValueOrDefault(Key(account)) is FilterSet filters ? new() { Default = filters } : null;
    }

    /// <inheritdoc />
    public async Task<LibrarySnapshot?> Library(string account, CancellationToken cancellation = default)
    {
        string path = Path.Combine(directory, "library.json");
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
    }

    /// <inheritdoc />
    public void RemoveLibrary()
    {
        try
        {
            File.Delete(Path.Combine(directory, "library.json"));
            File.Delete(Path.Combine(directory, "library.json.new"));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Left behind, it does no harm: it is not read for this account again.
        }
    }

    // Steam account names ignore case.
    private string Key(string account)
        => account.ToLowerInvariant();

    private async Task<Dictionary<string, T>> Read<T>(string file, string name, Func<T?, bool> isWhole, CancellationToken cancellation = default)
        where T : class
    {
        string path = Path.Combine(directory, file);
        if (!File.Exists(path))
        {
            return [];
        }

        string damaged = $"The {name} file is damaged: {path}";
        try
        {
            await using FileStream stream = File.OpenRead(path);
            Dictionary<string, T>? accounts = await JsonSerializer.DeserializeAsync<Dictionary<string, T>>(stream, options, cancellation);
            return accounts is not null && accounts.Values.All(x => x is not null && isWhole(x)) ? accounts : throw new InvalidDataException(damaged);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(damaged, exception);
        }
    }
}
