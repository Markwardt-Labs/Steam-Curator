# API

The application has no public API: every type is internal. This document covers the design and flow of the
internal surface the UI is built on.

## Shape

`ISteamLibrary` is the only type that talks to Steam. One call takes a password login or a saved
`SteamSession` and returns the owned games; no connection outlives it. A password login also returns the
session, which `ISessionStore` keeps between runs. `IMainViewModel` holds all window state, and
`ISteamGuardPrompt` is both the `IAuthenticator` Steam calls and the bindable state the user answers
through. `IUiDispatcher` moves those calls onto the UI thread.

## Flow

1. At startup the view model loads the saved session. If there is one, it resumes it and skips to step 5.
2. Otherwise the view model passes the account name, password, prompt and a progress sink to `ISteamLibrary`.
3. The library connects, trying up to five times, then starts a persistent credentials authentication session.
4. If Steam Guard applies, Steam asks the prompt to choose app approval or to supply an app or email code.
   A rejected code is asked for again.
5. The library logs on with the token, requests the owned games, logs off and disconnects.
6. The view model lists the games, clears the password, resets the prompt and, after a password login, saves
   the session. Failing to save only shows a warning.

## Failures and cancellation

Every Steam or network failure surfaces as `SteamLibraryException`, whose message is shown as is.
Canceling surfaces as `OperationCanceledException` and shows nothing, including while a Steam Guard prompt
is waiting for an answer.

A resumed session that Steam refuses for good is marked by `SteamLibraryException.IsSessionRejected`, and the
view model then deletes it.
