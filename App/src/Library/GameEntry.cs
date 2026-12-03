namespace Markwardt.SteamCurator;

/// <summary>A game as lists show it. One instance stands for a game in every list.</summary>
internal interface IGameEntry : INotifyPropertyChanged
{
    /// <summary>Gets the Steam application id.</summary>
    uint AppId { get; }

    /// <summary>Gets or sets the account's record of the game, or null if it is not owned.</summary>
    OwnedGame? Owned { get; set; }

    /// <summary>Gets or sets the store's information, or null if it has not been loaded or there is none.</summary>
    StoreGame? Info { get; set; }

    /// <summary>Gets or sets whether the game is on the wishlist.</summary>
    bool IsWishlisted { get; set; }

    /// <summary>Gets or sets whether the game is ignored.</summary>
    bool IsIgnored { get; set; }

    /// <summary>Gets or sets whether the wishlist and ignored games can be changed.</summary>
    bool CanEdit { get; set; }

    /// <summary>Gets the game's name.</summary>
    string Name { get; }

    /// <summary>Gets whether the account owns the game.</summary>
    bool IsOwned { get; }

    /// <summary>Gets whether a wishlist button applies: Steam does not wishlist owned games.</summary>
    bool CanWishlist { get; }

    /// <summary>Gets Steam's wording for the reviews.</summary>
    string RatingLabel { get; }

    /// <summary>Gets the share and number of positive reviews.</summary>
    string RatingText { get; }

    /// <summary>Gets the most relevant tag names.</summary>
    string TagsText { get; }

    /// <summary>Gets when the account last played the game.</summary>
    string LastPlayedText { get; }

    /// <summary>Gets how long the account has played the game.</summary>
    string PlaytimeText { get; }

    /// <summary>Gets the label of the wishlist button.</summary>
    string WishlistText { get; }

    /// <summary>Gets the label of the ignore button.</summary>
    string IgnoreText { get; }

    /// <summary>Gets the command that changes whether the game is wishlisted.</summary>
    IAsyncRelayCommand ToggleWishlistCommand { get; }

    /// <summary>Gets the command that changes whether the game is ignored.</summary>
    IAsyncRelayCommand ToggleIgnoreCommand { get; }

    /// <summary>Gets the command that shows the game's information screen.</summary>
    IRelayCommand OpenCommand { get; }

    /// <summary>Rereads the tag names, after they have been loaded.</summary>
    void RefreshTags();
}

/// <inheritdoc cref="IGameEntry" />
internal sealed partial class GameEntry : ObservableObject, IGameEntry
{
    private readonly IGameActions actions;

    /// <summary>Initializes a new instance of the <see cref="GameEntry"/> class.</summary>
    /// <param name="appId">The game.</param>
    /// <param name="actions">Carries out what the entry's buttons ask.</param>
    public GameEntry(uint appId, IGameActions actions)
    {
        AppId = appId;
        this.actions = actions;
        ToggleWishlistCommand = new AsyncRelayCommand(() => actions.ToggleWishlist(this), () => CanEdit);
        ToggleIgnoreCommand = new AsyncRelayCommand(() => actions.ToggleIgnore(this), () => CanEdit);
        OpenCommand = new RelayCommand(() => actions.Open(this));
    }

    /// <inheritdoc />
    public uint AppId { get; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial OwnedGame? Owned { get; set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial StoreGame? Info { get; set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsWishlisted { get; set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsIgnored { get; set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool CanEdit { get; set; }

    /// <inheritdoc />
    public string Name => Info?.Name ?? Owned?.Name ?? $"App {AppId}";

    /// <inheritdoc />
    public bool IsOwned => Owned is not null;

    /// <inheritdoc />
    public bool CanWishlist => !IsOwned || IsWishlisted;

    /// <inheritdoc />
    public string RatingLabel => Info?.ReviewLabel ?? string.Empty;

    /// <inheritdoc />
    public string RatingText => Info?.RatingText ?? "-";

    /// <inheritdoc />
    public string TagsText => string.Join(", ", (Info?.TagIds ?? []).Select(actions.TagName).OfType<string>().Take(4));

    /// <inheritdoc />
    public string LastPlayedText => Owned?.LastPlayedText ?? "-";

    /// <inheritdoc />
    public string PlaytimeText => Owned?.PlaytimeText ?? string.Empty;

    /// <inheritdoc />
    public string WishlistText => IsWishlisted ? "♥ Wishlisted" : "♡ Wishlist";

    /// <inheritdoc />
    public string IgnoreText => IsIgnored ? "Unignore" : "Ignore";

    /// <inheritdoc />
    public IAsyncRelayCommand ToggleWishlistCommand { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand ToggleIgnoreCommand { get; }

    /// <inheritdoc />
    public IRelayCommand OpenCommand { get; }

    /// <inheritdoc />
    public void RefreshTags()
        => OnPropertyChanged(nameof(TagsText));

    partial void OnOwnedChanged(OwnedGame? value)
        => OnPropertyChanged(string.Empty);

    partial void OnInfoChanged(StoreGame? value)
        => OnPropertyChanged(string.Empty);

    partial void OnIsWishlistedChanged(bool value)
    {
        OnPropertyChanged(nameof(WishlistText));
        OnPropertyChanged(nameof(CanWishlist));
    }

    partial void OnIsIgnoredChanged(bool value)
        => OnPropertyChanged(nameof(IgnoreText));

    partial void OnCanEditChanged(bool value)
    {
        ToggleWishlistCommand.NotifyCanExecuteChanged();
        ToggleIgnoreCommand.NotifyCanExecuteChanged();
    }
}
