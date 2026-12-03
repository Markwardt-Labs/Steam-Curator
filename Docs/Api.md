# API

The application has no public API: every type is internal. This document covers the design and flow of the
internal surface the UI is built on.

## Shape

`ISteamLibrary` is the only type that talks to Steam. One call takes a login, returns the owned games and
leaves nothing behind: no connection or session outlives it. `IMainViewModel` holds all window state, and
`ISteamGuardPrompt` is both the `IAuthenticator` Steam calls and the bindable state the user answers
through. `IUiDispatcher` moves those calls onto the UI thread.

## Flow

1. The view model passes the account name, password, prompt and a progress sink to `ISteamLibrary`.
2. The library connects, trying up to three times, then starts a credentials authentication session.
3. If Steam Guard applies, Steam asks the prompt to choose app approval or to supply an app or email code.
   A rejected code is asked for again.
4. The library logs on with the resulting token, requests the owned games, logs off and disconnects.
5. The view model lists the games, clears the password and resets the prompt.

## Failures and cancellation

Every Steam or network failure surfaces as `SteamLibraryException`, whose message is shown as is.
Canceling surfaces as `OperationCanceledException` and shows nothing, including while a Steam Guard prompt
is waiting for an answer.
