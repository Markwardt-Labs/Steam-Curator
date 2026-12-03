namespace Markwardt.SteamCurator;

/// <summary>Keeps the user's appraisals of games, separately for each account. Steam has no record of them.</summary>
internal interface IAppraisalStore
{
    /// <summary>Reads an account's appraisals.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The appraisals by application id.</returns>
    /// <exception cref="IOException">The file could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Reading the file is not permitted.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    Task<IReadOnlyDictionary<uint, Appraisal>> Load(string account, CancellationToken cancellation = default);

    /// <summary>Records or removes the appraisal of a game.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="appId">The game.</param>
    /// <param name="appraisal">The appraisal, or null to remove it.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when the change is saved.</returns>
    /// <exception cref="IOException">The file could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Writing the file is not permitted.</exception>
    /// <exception cref="InvalidDataException">The file is damaged, and so was left as it is.</exception>
    Task Set(string account, uint appId, Appraisal? appraisal, CancellationToken cancellation = default);
}

/// <summary>Keeps the appraisals of every account in one JSON file.</summary>
/// <param name="directory">The directory holding the file, created when first needed.</param>
internal sealed class AppraisalStore(string directory) : IAppraisalStore
{
    private readonly string path = Path.Combine(directory, "appraisals.json");
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly JsonSerializerOptions options = new() { WriteIndented = true };

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<uint, Appraisal>> Load(string account, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            Dictionary<uint, Appraisal> appraisals = [];
            foreach ((uint appId, string name) in (await Read(cancellation)).GetValueOrDefault(Key(account)) ?? [])
            {
                if (Enum.TryParse(name, out Appraisal appraisal) && Enum.IsDefined(appraisal))
                {
                    appraisals[appId] = appraisal;
                }
            }

            return appraisals;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task Set(string account, uint appId, Appraisal? appraisal, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            // Reading first means that a damaged file fails the change instead of being written over.
            Dictionary<string, Dictionary<uint, string>> accounts = await Read(cancellation);
            Dictionary<uint, string> games = accounts.GetValueOrDefault(Key(account)) ?? [];
            accounts[Key(account)] = games;
            if (appraisal is Appraisal value)
            {
                games[appId] = value.ToString();
            }
            else
            {
                games.Remove(appId);
            }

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

    private async Task<Dictionary<string, Dictionary<uint, string>>> Read(CancellationToken cancellation = default)
    {
        if (!File.Exists(path))
        {
            return [];
        }

        try
        {
            await using FileStream stream = File.OpenRead(path);
            return await JsonSerializer.DeserializeAsync<Dictionary<string, Dictionary<uint, string>>>(stream, options, cancellation)
                ?? throw new InvalidDataException($"The appraisals file is damaged: {path}");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"The appraisals file is damaged: {path}", exception);
        }
    }

    private async Task Write(Dictionary<string, Dictionary<uint, string>> accounts, CancellationToken cancellation = default)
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

        // Written aside and moved into place, so that an interrupted save leaves the old appraisals whole.
        string temporary = $"{path}.new";
        await using (FileStream stream = File.Create(temporary))
        {
            await JsonSerializer.SerializeAsync(stream, accounts, options, cancellation);
        }

        File.Move(temporary, path, true);
    }
}
