# Architecture

## Steam network protocol instead of the Web API

SteamKit2 signs in as a Steam client would, so a user needs only their login. The Web API alternative needs
an API key and a public or own profile id. The trade-off is that the app handles the user's password.

## Owned games from the Player service

The games come from the `Player.GetOwnedGames` service call, which returns names and playtime directly.
Walking the account's licenses and resolving packages through PICS would also reveal DLC and tools, but takes
many more requests and filtering to arrive at a list of games.

## Only the refresh token is persisted

Signing in automatically needs a credential on disk. It is the refresh token Steam issues for a persistent
session, never the password: the token can be revoked from the account and does not reveal the password.

Windows encrypts it with DPAPI. Elsewhere it is a file that only its owner can read. A desktop keyring was
rejected for now because it needs native bindings and is not present or unlocked on every Linux system. The
trade-off is that other programs running as the same user can read the token.

A token is deleted only when Steam answers a logon with a lasting refusal. Network and service failures keep
it, so being offline does not sign the user out.

## Own title bar

The window turns off system decorations and draws its own title bar and resize edges, so that it has the look
of the Steam client from edge to edge. Moving and resizing are still handed to the window manager. Extending
the client area into the system decorations was not used, in favor of one code path for every platform. The
trade-off is that window features the system draws itself, such as its title bar menu, are not available.

## Look of the Steam client

The colors and control looks imitate Steam without using Valve's logo, fonts or images, which are not the
project's to redistribute. The theme overrides Fluent's brushes where it can, so controls keep their states,
and styles control parts only for looks that Fluent has no brush for.

## One connection per load

Each load creates a client and tears it down afterwards, so there is no reconnect or session state to
manage. Only establishing the connection is retried, since some Steam servers refuse or drop it and no
credentials have been sent at that point.

## Separate logon id

The logon uses a random login id so that it does not replace a Steam client signed in on the same machine.
