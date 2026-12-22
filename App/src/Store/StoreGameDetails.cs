namespace Markwardt.SteamCurator;

/// <summary>Everything shown on a game's information screen.</summary>
internal sealed record StoreGameDetails
{
    /// <summary>Gets the name, tags and rating.</summary>
    public required StoreGame Game { get; init; }

    /// <summary>Gets the one paragraph summary.</summary>
    public string ShortDescription { get; init; } = string.Empty;

    /// <summary>Gets the developer's own note on the game's mature content, which is only read with the cards.</summary>
    public string ContentNote { get; init; } = string.Empty;

    /// <summary>Gets the full description as plain text.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Gets the full description with the store's formatting tags, which only the information screen asks for.</summary>
    public string DescriptionMarkup { get; init; } = string.Empty;

    /// <summary>Gets the address of the banner graphic.</summary>
    public string? BannerUrl { get; init; }

    /// <summary>Gets the address of the small banner that carries the game's title.</summary>
    public string? HeaderUrl { get; init; }

    /// <summary>Gets the address of the same banner at twice the size.</summary>
    public string? HeaderLargeUrl { get; init; }

    /// <summary>
    /// Gets where the title lettering made to lie over <see cref="BannerUrl"/> would be, or null where the banner carries the title
    /// itself. The store does not list it, so there may be none there.
    /// </summary>
    public string? LogoUrl { get; init; }

    /// <summary>Gets the address of the upright cover art.</summary>
    public string? PosterUrl { get; init; }

    /// <summary>Gets the addresses of the first screenshot thumbnails, which cards show.</summary>
    public IReadOnlyList<string> ScreenshotUrls { get; init; } = [];

    /// <summary>Gets every video and screenshot of the store page, videos first. Cards are not told of videos.</summary>
    public IReadOnlyList<StoreMedia> Media { get; init; } = [];

    /// <summary>Gets the developers' names.</summary>
    public IReadOnlyList<string> Developers { get; init; } = [];

    /// <summary>Gets the publishers' names.</summary>
    public IReadOnlyList<string> Publishers { get; init; } = [];

    /// <summary>Gets when the game was or will be released, if the store says.</summary>
    public DateTimeOffset? ReleaseDate { get; init; }

    /// <summary>Gets the price as the store words it, with any discount taken off, if it has one.</summary>
    public string? Price { get; init; }

    /// <summary>Gets the price as the store words it before any discount, only while there is one.</summary>
    public string? OriginalPrice { get; init; }

    /// <summary>Gets how many percent the price is discounted by, or 0 for none.</summary>
    public int DiscountPercent { get; init; }

    /// <summary>Gets when the discount ends, if there is one and the store says.</summary>
    public DateTimeOffset? DiscountEnds { get; init; }

    /// <summary>Gets the systems the game runs on.</summary>
    public IReadOnlyList<string> Platforms { get; init; } = [];

    /// <summary>Gets how well it runs on a Steam Deck, as <c>Verified</c>, <c>Playable</c> or <c>Unsupported</c>, or null if Valve has not said.</summary>
    public string? DeckStatus { get; init; }

    /// <summary>Gets the ways it is played, such as single-player and co-op.</summary>
    public IReadOnlyList<string> PlayerModes { get; init; } = [];

    /// <summary>Gets what else it offers, such as achievements, cloud saves and controller support.</summary>
    public IReadOnlyList<string> Features { get; init; } = [];

    /// <summary>Gets the languages of the text in the game, English first.</summary>
    public IReadOnlyList<string> InterfaceLanguages { get; init; } = [];

    /// <summary>Gets the languages it is spoken in, English first.</summary>
    public IReadOnlyList<string> AudioLanguages { get; init; } = [];

    /// <summary>Gets the languages it has subtitles in, English first.</summary>
    public IReadOnlyList<string> SubtitleLanguages { get; init; } = [];
}
