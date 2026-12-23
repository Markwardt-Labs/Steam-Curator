namespace Markwardt.SteamCurator;

/// <summary>What <see cref="NamedSettings{TSettings}"/> needs to know of one kind of settings.</summary>
/// <typeparam name="TSettings">What a set holds.</typeparam>
internal interface ISettingsKeeper<TSettings>
{
    /// <summary>Gets what one set is called, such as view.</summary>
    string Noun { get; }

    /// <summary>Gets what a set holds, such as filters.</summary>
    string Contents { get; }

    /// <summary>Gets whether the Default set is always the same, and so cannot be saved over.</summary>
    bool IsDefaultFixed { get; }

    /// <summary>Gets what the Default set holds before anything is read.</summary>
    TSettings Initial { get; }

    /// <summary>Gets whether the user has chosen anything, which reading the sets must then not replace.</summary>
    bool HasChoices { get; }

    /// <summary>Reads an account's sets.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The sets.</returns>
    Task<SettingsCollection<TSettings>> Load(string account, CancellationToken cancellation = default);

    /// <summary>Replaces an account's sets.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="settings">The sets.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when they are saved.</returns>
    Task Save(string account, SettingsCollection<TSettings> settings, CancellationToken cancellation = default);

    /// <summary>Gets what is chosen now.</summary>
    /// <returns>It, as a set.</returns>
    TSettings Capture();

    /// <summary>Chooses what a set holds, in place of what was chosen.</summary>
    /// <param name="settings">The set.</param>
    void Apply(TSettings settings);

    /// <summary>Tells whether what is chosen is what a set holds.</summary>
    /// <param name="settings">The set.</param>
    /// <returns>Whether nothing differs.</returns>
    bool IsKept(TSettings settings);
}
