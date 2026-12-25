# API

The application has no public API: every type is internal. This document covers the design and flow of the
internal surface the UI is built on.

## Shape

Three types talk to Steam. `ISteamLibrary` signs in over the Steam network protocol: one call turns a password
login into a `SteamSession`, and another takes a session and returns the owned and shared games, a web sign in
and the account's country, handing over the first of these before it is done. No connection outlives a call.
`ISteamStore` reads the public catalog and `ISteamAccount` reads and changes the
wishlist and ignored games. `IImageLoader` downloads pictures, which `IPictureDecoder` decodes, and `IVideoPlayer`
streams trailers and animations.

Nothing above touches the Steam client on the same computer except two types, neither of which uses the network. `ISteamInstall` reads Steam's
files into a `SteamInstallation`: the `InstalledGame`s and the launch options and compatibility tool, as `SteamAppSettings`, of an account. `ISteamLinks`
asks the client to do a `SteamAction` for an app id, or opens a folder. The library view model rereads the first on a timer and
hands each `IGameEntry` what applies to it, and `IGameActions.Steam` puts an entry's request to the second. Both fail as `SteamClientException`.

`ISessionStore` keeps the session between runs. All else that is saved of an account is in its database, which
`IAccountDatabases` opens. `ILibraryCache` keeps the lists there, `ICardCache` and `IPictureCache` what cards show,
and `IAppraisalStore`, `IViewStore` and `ISeedStore` what never leaves the machine. `IEarlierFiles` reads what
earlier versions saved, to be brought in.

`IMainViewModel` holds signing in and out, and `ILibraryViewModel` everything shown after it, including which screen
that is: the title bar shows its `Breadcrumb` and goes back with its `BackCommand`, so screens have no title or way back
of their own. `Taste` and `Settings` are only ever opened over the games, and a game's information over the list it is
in. Each game has one
`IGameEntry` shared by every list, so a change shows everywhere at once. A grid is an `ICardPage` of
`IGameCard`s, one for each game loaded into it, with an `ICardRows` saying how many that is and `IsDetailed` whether
its cards are detailed or posters; the games and the recommendations each have their own. The filters of the games are
`IOwnershipFilter`, `ITagFilter`, `ITraitFilter` for how games are played and whom they are
for, and an `IChoiceFilter` each for appraisal, rating, review count, release date and price. With the `ISortChoice` that orders
the games they are `IFilterChoices`. The views, the named sets of
them, are an `INamedSettings`, which an `ISettingsKeeper` tells what a set holds, asking its questions as an `IViewPrompt`.
The seeds of recommendations are another, through `ISeedStore` as views are through `IViewStore`.

`IRecommendationSeeds` is the seed as edited: `ISeedGroup`s, each with a draw count, `IRecommendationFilters` and an
`IPicker` each of added games, descriptors to want more of and games to be less like (`IPickedItem`s, found through
`IPickerMatch`es), plus the global filters and the games never drawn. It hands them to the recommender as a `RecommendationPlan` of `GroupPlan`s, each with its `GameFilter`.

`IGameDetails` is the state of an information screen, including which of its two tabs is shown, with an `IMediaGallery`
for its videos and screenshots, an `IDescription` for its formatted description and an `IGameReviews` for its users'
reviews, an `IReviewColumn` of `IReviewItem`s for each verdict. `ISteamGuardPrompt` is both the `IAuthenticator` Steam
calls and the bindable state the user answers through. `IUiDispatcher` moves those calls onto the UI thread.

## Flow

1. At startup the view model loads the saved session. If there is one, it opens the library view model with it
   at once and skips to step 5.
2. Otherwise the view model passes the account name, password, prompt and a progress sink to `ISteamLibrary`.
3. The library connects, trying up to five times, then starts a persistent credentials authentication session.
4. If Steam Guard applies, Steam asks the prompt to choose app approval or to supply an app or email code.
   A rejected code is asked for again. The view model then clears the password, resets the prompt, saves the
   session, where failing only shows a warning, and opens the library view model.
5. The library view model takes the account's database into use, reads its views and applies the
   Default view, reads its appraisals and shows the saved lists, then asks `ISteamLibrary` to read with the session.
6. The library connects again, logs on with the token, requests the owned games and a web access token, and
   hands both over. It then adds any games that only the account's licenses show and those its family shares,
   logs off and disconnects.
7. As soon as the first games arrive, and alongside the rest of step 6, the library view model reads the tag
   names, the wishlist and ignored games, and the store information for all of them and the appraised games in
   batches. It saves the lists once the wishlist and ignored games are read, after each batch and when all is read, as
   well as after a change to the wishlist, ignored games or an appraisal.

`IDescriptorService` holds the descriptors of the account in use and describes games, over `IDescriptorStore`,
`IDossierReader` and `IDescriberAi`, telling the library and recommendations as games are described. It asks for
changes to the tree through `ITreeStudy`, told of the user's games by what the library view model puts together with
`ITreeEvidenceBuilder`, and returns them as a `TreeProposal`, its `Proposing` saying how far that has got. `IDescriptorScreen`
is the state of the `Taste` screen, listing the tree as `IDescriptorLine`s and editing one through an `IDescriptorForm`.
`INotePreference` scores what the notes say and what was set by hand, and `IDescriptorSections` splits a filter's descriptors by it into three
`IDescriptorSection`s,
and an `IAppraisalEditor` that of the box where a game is appraised and written about, which
`ILibraryViewModel` holds as its `Appraising` while it is open. It lists each side of a note as an `INoteSection` of
`INoteAspect`s, kept as a line each.

`IRecommendations` is the state of the recommendation screen, which has its own tag and type filters as
`IRecommendationFilters`, reaches the library through `IRecommendationHost` and leaves the choosing and ranking to
`IRecommender`.

Refreshing repeats steps 5 to 7, without reading views, appraisals or the saved lists again, and asks
the store again about the cards shown. All of it runs asynchronously on the UI thread's context, so entries change
between the user's actions and need no locking. Signing out closes the library and its database, which stays.

`GameList` names what is shown: the games or the recommendations. With an included status or custom
tag, or an appraisal filter, the games are arranged from the entries. Otherwise the filters go into a
`StoreSearchQuery`, read further as the end of the grid is reached, and a newer search cancels the one before it. Sorted
by appraisal or last played, the results are led by the entries that have the one sorted by. Sorted by price, the store's
own order is used, and since it cannot be asked for a lowest price, where one begins in that order is found by halving. What the search cannot apply is left out of its results on this machine. A search asked
for before the account's country is known is started once it is.

An `ICardPage` makes a card at once for each game, then reads the descriptions of those added and downloads their
pictures. What `ICardCache` holds is shown first, and the card is renewed once the store has answered. A
card's `IsLoading` is set until all it shows has arrived, or until there is nothing more to get, and is not set again
by renewing it. The `IImageLoader` of the cards looks in `IPictureCache` before downloading.

An `IMediaGallery` holds one `IVideoPlayback` at most, started when the user asks and disposed when another item is
chosen or the screen is left. Its view calls `Update` on a timer, which is when the playback's pictures, position and
errors are read, all on the UI thread. The screen's owner closes it, since a playing video would otherwise go on
unseen.

Each `IReviewColumn` of `IGameReviews` asks `ISteamStore` for a `StoreReviewPage` of its verdict at a time, keeping
those read. A turn back cancels the page still on its way.

## Failures and cancellation

Every Steam network failure surfaces as `SteamLibraryException`, and every store failure as
`SteamStoreException`; both messages are shown as is. A video that cannot be started throws `VideoException`, and one
that fails later says so through `IVideoPlayback.Error`; both are shown over the viewer. While loading, a failed part is reported without
stopping the others or discarding what was loaded before. A wishlist or ignore change, including the one tracking makes, shows only once the
store has accepted it, and an appraisal only once it is saved. Whether a game is ignored follows its appraisal, or the user dismissing it, which an appraisal leaves as it is:
Steam is only asked once that is saved, its refusal leaves the appraisal, and one game is changed one request at a
time, looking at the appraisal again after each.
A `SteamClientException` is shown as is, as the library's error message. Steam's files that are missing or unreadable are not a failure: they read as nothing installed.
Canceling surfaces as `OperationCanceledException` and shows nothing, including while a Steam Guard prompt
is waiting for an answer.

A session that Steam refuses for good is marked by `SteamLibraryException.IsSessionRejected`, and the
view model then deletes it and signs out, whether that happens at startup or on refreshing.
