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

    /// <summary>Gets or sets whether the user tracks the game by their own record, whatever the wishlist says.</summary>
    bool IsTrackedByUser { get; set; }

    /// <summary>Gets or sets whether Steam can be changed.</summary>
    bool CanEdit { get; set; }

    /// <summary>Gets or sets whether the tracked games were read, so that tracking can be changed.</summary>
    bool CanTrack { get; set; }

    /// <summary>Gets or sets the user's appraisal, or null if there is none.</summary>
    Appraisal? Appraisal { get; set; }

    /// <summary>Gets or sets whether the appraisal can be changed.</summary>
    bool CanAppraise { get; set; }

    /// <summary>Gets or sets the user's custom tags on the game, by name.</summary>
    IReadOnlyList<CustomTag> CustomTags { get; set; }

    /// <summary>Gets or sets whether custom tags can be changed.</summary>
    bool CanTag { get; set; }

    /// <summary>Gets the game's name.</summary>
    string Name { get; }

    /// <summary>Gets whether the game is in the account's library, owned or shared.</summary>
    bool IsOwned { get; }

    /// <summary>Gets whether the game is only shared with the account.</summary>
    bool IsShared { get; }

    /// <summary>Gets the ways the game belongs to the account.</summary>
    GameOwnership Ownership { get; }

    /// <summary>Gets how the game is in the library, for a game that is.</summary>
    string OwnershipText { get; }

    /// <summary>Gets whether the game is tracked: the user tracks it, or it is on the wishlist.</summary>
    bool IsTracked { get; }

    /// <summary>Gets whether tracking the game also wishlists it: Steam does not wishlist owned games, but does shared ones.</summary>
    bool WishlistsWhenTracked { get; }

    /// <summary>Gets whether the store says the game can be played alone.</summary>
    bool IsSinglePlayer { get; }

    /// <summary>Gets whether the store says the game can be played with or against others.</summary>
    bool IsMultiplayer { get; }

    /// <summary>Gets whether the store says the game can be played co-operatively.</summary>
    bool IsCoOp { get; }

    /// <summary>Gets whether the store marks the game's sexual content as for adults only.</summary>
    bool IsAdult { get; }

    /// <summary>Gets Steam's wording for the reviews.</summary>
    string RatingLabel { get; }

    /// <summary>Gets the share and number of positive reviews.</summary>
    string RatingText { get; }

    /// <summary>Gets the most relevant tag names.</summary>
    string TagsText { get; }

    /// <summary>Gets the names of the custom tags.</summary>
    string CustomTagsText { get; }

    /// <summary>Gets the items of the game's menu of custom tags.</summary>
    IReadOnlyList<ICustomTagToggle> CustomTagToggles { get; }

    /// <summary>Gets how long the account has played the game, and when it last did if that is known.</summary>
    string PlayedText { get; }

    /// <summary>Gets the label of the track button.</summary>
    string TrackText { get; }

    /// <summary>Gets what choosing to track the game from a menu does.</summary>
    string TrackActionText { get; }

    /// <summary>Gets whether the game is dismissed: ignored on Steam, and without an appraisal.</summary>
    bool IsDismissed { get; }

    /// <summary>Gets whether the game can be dismissed or be brought back, which an appraised game cannot.</summary>
    bool CanDismiss { get; }

    /// <summary>Gets what choosing to dismiss the game from a menu does.</summary>
    string DismissActionText { get; }

    /// <summary>Gets the label of the appraisal button.</summary>
    string AppraisalText { get; }

    /// <summary>Gets whether the game is appraised Like or higher.</summary>
    bool IsLiked { get; }

    /// <summary>Gets whether the game is appraised Dislike or lower.</summary>
    bool IsDisliked { get; }

    /// <summary>Gets the command that appraises the game, or removes the appraisal when given null.</summary>
    IAsyncRelayCommand<Appraisal?> AppraiseCommand { get; }

    /// <summary>Gets the command that tracks the game, or stops tracking it if it is tracked.</summary>
    IAsyncRelayCommand ToggleTrackedCommand { get; }

    /// <summary>Gets the command that dismisses the game, or brings it back if it is dismissed.</summary>
    IAsyncRelayCommand ToggleDismissCommand { get; }

    /// <summary>Gets the command that shows the game's information screen.</summary>
    IRelayCommand OpenCommand { get; }

    /// <summary>Rereads the tag names, after they have been loaded.</summary>
    void RefreshTags();

    /// <summary>Rereads the menu of custom tags, after the tags or those of the game have changed.</summary>
    void RefreshCustomTags();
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
        ToggleTrackedCommand = new AsyncRelayCommand(() => actions.ToggleTracked(this), () => CanEdit && CanTrack);
        ToggleDismissCommand = new AsyncRelayCommand(() => actions.ToggleDismissed(this), () => CanEdit && CanDismiss);
        OpenCommand = new RelayCommand(() => actions.Open(this));
        AppraiseCommand = new AsyncRelayCommand<Appraisal?>(appraisal => actions.Appraise(this, appraisal), _ => CanAppraise);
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
    public partial bool IsTrackedByUser { get; set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool CanEdit { get; set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool CanTrack { get; set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial Appraisal? Appraisal { get; set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool CanAppraise { get; set; }

    /// <inheritdoc />
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CustomTagsText))]
    public partial IReadOnlyList<CustomTag> CustomTags { get; set; } = [];

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool CanTag { get; set; }

    /// <inheritdoc />
    public string Name => Info?.Name ?? Owned?.Name ?? $"App {AppId}";

    /// <inheritdoc />
    public bool IsOwned => Owned is not null;

    /// <inheritdoc />
    public bool IsShared => Owned?.IsShared == true;

    /// <inheritdoc />
    public GameOwnership Ownership => (IsShared ? GameOwnership.Shared : IsOwned ? GameOwnership.Owned : GameOwnership.None)
        | (IsTracked ? GameOwnership.Tracked : GameOwnership.None) | (IsDismissed ? GameOwnership.Dismissed : GameOwnership.None);

    /// <inheritdoc />
    public string OwnershipText => IsShared ? "SHARED WITH YOU" : "IN YOUR LIBRARY";

    /// <inheritdoc />
    public bool IsTracked => IsTrackedByUser || IsWishlisted;

    /// <inheritdoc />
    public bool WishlistsWhenTracked => !IsOwned || IsShared;

    /// <inheritdoc />
    public bool IsSinglePlayer => Has(GameTraits.SinglePlayer);

    /// <inheritdoc />
    public bool IsMultiplayer => Has(GameTraits.Multiplayer);

    /// <inheritdoc />
    public bool IsCoOp => Has(GameTraits.CoOp);

    /// <inheritdoc />
    public bool IsAdult => Has(GameTraits.Adult);

    /// <inheritdoc />
    public string RatingLabel => Info?.ReviewLabel ?? string.Empty;

    /// <inheritdoc />
    public string RatingText => Info?.RatingText ?? "-";

    /// <inheritdoc />
    public string TagsText => string.Join(", ", (Info?.TagIds ?? []).Select(actions.TagName).OfType<string>().Take(6));

    /// <inheritdoc />
    public string CustomTagsText => string.Join(", ", CustomTags.Select(x => x.Name));

    /// <inheritdoc />
    public IReadOnlyList<ICustomTagToggle> CustomTagToggles => actions.CustomTagToggles(this);

    /// <inheritdoc />
    public string PlayedText => Owned switch
    {
        null => string.Empty,
        { LastPlayed: null } => Owned.PlaytimeText,
        _ => $"{Owned.PlaytimeText}, last played {Owned.LastPlayedText}"
    };

    /// <inheritdoc />
    public string TrackText => IsTracked ? "♥ Tracked" : "♡ Track";

    /// <inheritdoc />
    public string TrackActionText => IsTracked ? "Untrack" : "Track";

    /// <inheritdoc />
    public bool IsDismissed => IsIgnored && Appraisal is null;

    /// <inheritdoc />
    public bool CanDismiss => Appraisal is null;

    /// <inheritdoc />
    public string DismissActionText => IsDismissed ? "Undismiss" : "Dismiss";

    /// <inheritdoc />
    public string AppraisalText => Appraisal?.ToString() ?? "Appraise";

    /// <inheritdoc />
    public bool IsLiked => Appraisal >= SteamCurator.Appraisal.Like;

    /// <inheritdoc />
    public bool IsDisliked => Appraisal <= SteamCurator.Appraisal.Dislike;

    /// <inheritdoc />
    public IAsyncRelayCommand<Appraisal?> AppraiseCommand { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand ToggleTrackedCommand { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand ToggleDismissCommand { get; }

    /// <inheritdoc />
    public IRelayCommand OpenCommand { get; }

    /// <inheritdoc />
    public void RefreshTags()
        => OnPropertyChanged(nameof(TagsText));

    /// <inheritdoc />
    public void RefreshCustomTags()
        => OnPropertyChanged(nameof(CustomTagToggles));

    private void NotifyTracking()
    {
        OnPropertyChanged(nameof(IsTracked));
        OnPropertyChanged(nameof(TrackText));
        OnPropertyChanged(nameof(TrackActionText));
        OnPropertyChanged(nameof(Ownership));
    }

    private void NotifyDismissal()
    {
        OnPropertyChanged(nameof(IsDismissed));
        OnPropertyChanged(nameof(CanDismiss));
        OnPropertyChanged(nameof(DismissActionText));
        OnPropertyChanged(nameof(Ownership));
        ToggleDismissCommand.NotifyCanExecuteChanged();
    }

    private bool Has(GameTraits trait)
        => Info?.Traits.HasFlag(trait) == true;

    partial void OnOwnedChanged(OwnedGame? value)
        => OnPropertyChanged(string.Empty);

    partial void OnInfoChanged(StoreGame? value)
        => OnPropertyChanged(string.Empty);

    partial void OnIsWishlistedChanged(bool value)
        => NotifyTracking();

    partial void OnIsTrackedByUserChanged(bool value)
        => NotifyTracking();

    partial void OnIsIgnoredChanged(bool value)
        => NotifyDismissal();

    partial void OnAppraisalChanged(Appraisal? value)
    {
        OnPropertyChanged(nameof(AppraisalText));
        OnPropertyChanged(nameof(IsLiked));
        OnPropertyChanged(nameof(IsDisliked));
        NotifyDismissal();
    }

    partial void OnCanAppraiseChanged(bool value)
        => AppraiseCommand.NotifyCanExecuteChanged();

    partial void OnCanEditChanged(bool value)
    {
        ToggleTrackedCommand.NotifyCanExecuteChanged();
        ToggleDismissCommand.NotifyCanExecuteChanged();
    }

    partial void OnCanTrackChanged(bool value)
        => ToggleTrackedCommand.NotifyCanExecuteChanged();
}
