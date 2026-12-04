namespace Markwardt.SteamCurator.Tests;

/// <summary>A directory of its own for the databases and files of one test, removed after it.</summary>
internal sealed class TestStorage : IDisposable
{
    /// <summary>Gets the directory, which is not made until something is saved in it.</summary>
    public string Folder { get; } = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

    /// <summary>Opens the databases as a new run of the app would.</summary>
    /// <returns>The databases.</returns>
    public AccountDatabases Databases()
        => new(Folder);

    /// <summary>Gets what an earlier version of the app saved.</summary>
    /// <returns>The files.</returns>
    public EarlierFiles Earlier()
        => new(Folder);

    /// <summary>Gets where a file is.</summary>
    /// <param name="name">The file's name.</param>
    /// <returns>Its path.</returns>
    public string PathOf(string name)
        => Path.Combine(Folder, name);

    /// <summary>Writes a file.</summary>
    /// <param name="name">The file's name.</param>
    /// <param name="content">What it holds.</param>
    /// <returns>A task that completes when it is written.</returns>
    public Task Write(string name, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathOf(name))!);
        return File.WriteAllTextAsync(PathOf(name), content, TestContext.Current.CancellationToken);
    }

    /// <summary>Reads a file.</summary>
    /// <param name="name">The file's name.</param>
    /// <returns>What it holds.</returns>
    public Task<string> Read(string name)
        => File.ReadAllTextAsync(PathOf(name), TestContext.Current.CancellationToken);

    /// <inheritdoc />
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(Folder))
        {
            Directory.Delete(Folder, true);
        }
    }
}
