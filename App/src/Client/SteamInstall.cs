namespace Markwardt.SteamCurator;

/// <summary>Reads what the Steam client on this computer keeps in files: the games installed and what the user has set for them.</summary>
internal interface ISteamInstall
{
    /// <summary>Reads the files. Nothing is changed in them.</summary>
    /// <param name="accountName">The account whose settings are read.</param>
    /// <param name="cancellation">Abandons the reading.</param>
    /// <returns>What they say, or an installation that is not found if there is none or it cannot be read.</returns>
    Task<SteamInstallation> Read(string accountName, CancellationToken cancellation = default);
}

/// <inheritdoc cref="ISteamInstall" />
/// <param name="roots">Where Steam may be installed, the first that is being used.</param>
internal sealed class SteamInstall(IReadOnlyList<string> roots) : ISteamInstall
{
    private readonly uint installed = 4;
    private readonly uint pending = 2;
    private readonly uint paused = 512;
    private readonly uint running = 256 | 1024 | 1048576 | 2097152 | 4194304;

    // Those files read again only when they have changed, since Steam keeps them large and the whole of them is not wanted.
    private readonly Dictionary<string, (DateTime Stamp, long Length, Dictionary<uint, string> Values)> remembered = [];

    /// <summary>Initializes a new instance of the <see cref="SteamInstall"/> class, looking where Steam is usually installed.</summary>
    public SteamInstall()
        : this(Usual())
    {
    }

    /// <inheritdoc />
    public Task<SteamInstallation> Read(string accountName, CancellationToken cancellation = default)
        => Task.Run(() => ReadFiles(accountName, cancellation), cancellation);

    private SteamInstallation ReadFiles(string accountName, CancellationToken cancellation)
    {
        string? root = roots.FirstOrDefault(x => Directory.Exists(Path.Combine(x, "steamapps")));
        if (root is null)
        {
            return new();
        }

        Dictionary<uint, InstalledGame> games = [];
        foreach (string library in Libraries(root))
        {
            cancellation.ThrowIfCancellationRequested();
            ReadLibrary(library, games);
        }

        Dictionary<uint, string> launchOptions = [];
        Dictionary<uint, string> tools = [];
        if (AccountId(root, accountName) is uint account)
        {
            launchOptions = Remember(Path.Combine(root, "userdata", account.ToString(CultureInfo.InvariantCulture), "config", "localconfig.vdf"), LaunchOptions);
        }

        tools = Remember(Path.Combine(root, "config", "config.vdf"), CompatTools);
        Dictionary<uint, SteamAppSettings> settings = launchOptions.Keys.Concat(tools.Keys).Distinct().ToDictionary(
            appId => appId,
            appId => new SteamAppSettings { LaunchOptions = launchOptions.GetValueOrDefault(appId), CompatTool = tools.GetValueOrDefault(appId) });
        return new() { IsFound = true, Games = games, Settings = settings };
    }

    private IEnumerable<string> Libraries(string root)
    {
        yield return root;
        KeyValue? folders = Load(Path.Combine(root, "steamapps", "libraryfolders.vdf"));
        foreach (KeyValue folder in folders?.Children ?? [])
        {
            if (folder["path"].Value is string path && path.Length > 0 && !string.Equals(Path.GetFullPath(path), Path.GetFullPath(root), StringComparison.Ordinal))
            {
                yield return path;
            }
        }
    }

    private void ReadLibrary(string library, Dictionary<uint, InstalledGame> games)
    {
        string apps = Path.Combine(library, "steamapps");
        if (!Directory.Exists(apps))
        {
            return;
        }

        IEnumerable<string> manifests;
        try
        {
            manifests = Directory.EnumerateFiles(apps, "appmanifest_*.acf").ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (string manifest in manifests)
        {
            KeyValue? state = Load(manifest);
            if (state is null || !uint.TryParse(state["appid"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out uint appId))
            {
                continue;
            }

            uint flags = state["StateFlags"].AsUnsignedInteger();
            string? directory = state["installdir"].Value;

            // A game whose download was started and paused has a manifest too, and is not installed.
            if ((flags & installed) == 0 || string.IsNullOrEmpty(directory))
            {
                continue;
            }

            string prefix = Path.Combine(apps, "compatdata", appId.ToString(CultureInfo.InvariantCulture));
            games[appId] = new()
            {
                AppId = appId,
                Path = Path.Combine(apps, "common", directory),
                SizeOnDisk = state["SizeOnDisk"].AsLong(),
                Update = (flags & running) != 0 ? InstallUpdate.Running : (flags & paused) != 0 ? InstallUpdate.Paused : (flags & pending) != 0 ? InstallUpdate.Pending : InstallUpdate.None,
                PrefixPath = Directory.Exists(prefix) ? prefix : null
            };
        }
    }

    // The folder of the account's data is named by the number in its id, which is the low half of the id in loginusers.vdf.
    private uint? AccountId(string root, string accountName)
    {
        KeyValue? users = Load(Path.Combine(root, "config", "loginusers.vdf"));
        KeyValue? user = users?.Children.FirstOrDefault(x => string.Equals(x["AccountName"].Value, accountName, StringComparison.OrdinalIgnoreCase));
        return user is not null && ulong.TryParse(user.Name, NumberStyles.None, CultureInfo.InvariantCulture, out ulong id) ? (uint)(id & 0xFFFFFFFF) : null;
    }

    private Dictionary<uint, string> LaunchOptions(KeyValue file)
        => Collect(file["Software"]["Valve"]["Steam"]["apps"], "LaunchOptions");

    private Dictionary<uint, string> CompatTools(KeyValue file)
        => Collect(file["Software"]["Valve"]["Steam"]["CompatToolMapping"], "name");

    private Dictionary<uint, string> Collect(KeyValue section, string property)
    {
        Dictionary<uint, string> values = [];
        foreach (KeyValue app in section.Children)
        {
            if (uint.TryParse(app.Name, NumberStyles.None, CultureInfo.InvariantCulture, out uint appId) && app[property].Value is { Length: > 0 } value)
            {
                values[appId] = value;
            }
        }

        return values;
    }

    private Dictionary<uint, string> Remember(string path, Func<KeyValue, Dictionary<uint, string>> read)
    {
        try
        {
            FileInfo info = new(path);
            if (!info.Exists)
            {
                return [];
            }

            if (remembered.TryGetValue(path, out (DateTime Stamp, long Length, Dictionary<uint, string> Values) known) && known.Stamp == info.LastWriteTimeUtc && known.Length == info.Length)
            {
                return known.Values;
            }

            Dictionary<uint, string> values = Load(path) is KeyValue file ? read(file) : [];
            remembered[path] = (info.LastWriteTimeUtc, info.Length, values);
            return values;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private KeyValue? Load(string path)
    {
        try
        {
            return File.Exists(path) ? KeyValue.LoadAsText(path) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or FormatException)
        {
            return null;
        }
    }

    private static IReadOnlyList<string> Usual()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        List<string> places = [];
        if (OperatingSystem.IsWindows())
        {
            using Microsoft.Win32.RegistryKey? key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            if (key?.GetValue("SteamPath") is string path)
            {
                places.Add(path);
            }

            places.Add(@"C:\Program Files (x86)\Steam");
        }
        else if (OperatingSystem.IsMacOS())
        {
            places.Add(Path.Combine(home, "Library", "Application Support", "Steam"));
        }
        else
        {
            places.AddRange(
            [
                Path.Combine(home, ".local", "share", "Steam"),
                Path.Combine(home, ".steam", "steam"),
                Path.Combine(home, ".steam", "root"),
                Path.Combine(home, "snap", "steam", "common", ".local", "share", "Steam"),
                Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam")
            ]);
        }

        return places;
    }
}
