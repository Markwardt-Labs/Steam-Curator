namespace Markwardt.SteamCurator;

/// <summary>Works out how much space Steam would take to install an application.</summary>
internal interface IInstallSizeRules
{
    /// <summary>
    /// Adds up the files Steam would download: those for the system, in English, without optional content, and for a system the
    /// application is not made for, those for Windows, which Proton runs.
    /// </summary>
    /// <param name="app">Steam's information about the application.</param>
    /// <param name="system">The system, as Steam names it: <c>windows</c>, <c>linux</c> or <c>macos</c>.</param>
    /// <returns>The size in bytes, or zero if the information does not say.</returns>
    long Size(KeyValue app, string system);
}

/// <inheritdoc />
internal sealed class InstallSizeRules : IInstallSizeRules
{
    /// <inheritdoc />
    public long Size(KeyValue app, string system)
    {
        string target = app["common"]["oslist"].Value?.Split(',').Contains(system) == true ? system : "windows";

        // Numbered entries are the sets of files. Those of another application, such as shared runtimes, and those of add ons
        // are not part of this one.
        List<KeyValue> depots = app["depots"].Children
            .Where(x => uint.TryParse(x.Name, out _) && x["depotfromapp"].Value is null && x["dlcappid"].Value is null)
            .Where(x => x["config"]["oslist"].Value is not { Length: > 0 } systems || systems.Split(',').Contains(target))
            .Where(x => x["config"]["language"].Value is null or "" or "english")
            .Where(x => x["config"]["lowviolence"].Value != "1" && x["config"]["realm"].Value != "steamchina" && x["config"]["oscpu"].Value != "arm64")
            .ToList();
        bool has64Bit = depots.Any(x => x["config"]["osarch"].Value == "64");
        return depots
            .Where(x => !has64Bit || x["config"]["osarch"].Value != "32")
            .Sum(x => x["manifests"]["public"]["size"].AsLong());
    }
}
