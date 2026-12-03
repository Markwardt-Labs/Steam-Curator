# API

The application has no public API: every type is internal. This document covers the design and flow of the
internal surface the UI is built on.

## Shape

Three types talk to Steam. `ISteamLibrary` signs in over the Steam network protocol: one call takes a
password login or a saved `SteamSession` and returns the owned and shared games, a web sign in and the account's
country;
no connection outlives it. `ISteamStore` reads the public catalog and `ISteamAccount` reads and changes the
wishlist and ignored games. `IImageLoader` downloads pictures. A password login also returns the session, which
`ISessionStore` keeps between runs. Appraisals never leave the machine and are kept by `IAppraisalStore`.

`IMainViewModel` holds signing in and out, and `ILibraryViewModel` everything shown after it. Each game has one
`IGameEntry` shared by every list, so a change shows everywhere at once. `ITagFilter` is one filter shared by
the lists, and `IGameDetails` is the state of an information screen. `ISteamGuardPrompt` is both the
`IAuthenticator` Steam calls and the bindable state the user answers through. `IUiDispatcher` moves those calls
onto the UI thread.

## Flow

1. At startup the view model loads the saved session. If there is one, it resumes it and skips to step 5.
2. Otherwise the view model passes the account name, password, prompt and a progress sink to `ISteamLibrary`.
3. The library connects, trying up to five times, then starts a persistent credentials authentication session.
4. If Steam Guard applies, Steam asks the prompt to choose app approval or to supply an app or email code.
   A rejected code is asked for again.
5. The library logs on with the token, requests the owned games, adds any that only the account's licenses
   show and those its family shares, requests a web access token, logs off and disconnects.
6. The view model clears the password, resets the prompt and, after a password login, saves the session.
   Failing to save only shows a warning. It then opens the library view model.
7. The library view model reads the account's appraisals, shows the owned games, then reads the tag names, the
   wishlist and ignored games, and the store information for all of them and the appraised games in batches.

`IRecommendations` is the state of the recommendation screen, which reaches the library through
`IRecommendationHost` and leaves the choosing and ranking to `IRecommender`.

Refreshing repeats steps 5 and 7 from the session. The filters apply on screen to the owned, wishlisted and
ignored games. For all games they are sent with a store search, a page at a time, and a newer search cancels
the one before it.

## Failures and cancellation

Every Steam network failure surfaces as `SteamLibraryException`, and every store failure as
`SteamStoreException`; both messages are shown as is. While loading, a failed part is reported without
stopping the others or discarding what was loaded before. A wishlist or ignore change shows only once the
store has accepted it, and an appraisal only once it is saved.
Canceling surfaces as `OperationCanceledException` and shows nothing, including while a Steam Guard prompt
is waiting for an answer.

A resumed session that Steam refuses for good is marked by `SteamLibraryException.IsSessionRejected`, and the
view model then deletes it and signs out, whether that happens at startup or on refreshing.
