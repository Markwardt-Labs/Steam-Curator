# Usage

## Window

The app draws its own title bar. Drag it to move the window, double click it to maximize or restore, and use
the buttons at its right end to minimize, maximize or close. Drag any edge or corner to resize.

## Signing in

Start the app, enter your Steam account name (not your profile name or email address) and password, and
press `Sign in`.

## Steam Guard

- Mobile authenticator: choose `Approve in app` and confirm in the Steam Mobile App, or choose
  `Enter a code` and type the code it shows.
- Email: type the code Steam sends you.

`Cancel` abandons the sign in at any point.

## Staying signed in

After a successful sign in, the app signs in by itself each time it starts, with no password or Steam Guard
prompt. `Sign out` ends this and deletes what was saved.

If the automatic sign in fails or you cancel it, `Continue as <account>` tries again and
`Forget saved sign in` deletes it. If Steam no longer accepts it, for example because it expired or you
revoked it, the app deletes it and asks you to sign in again.

What is saved is a sign in token, not your password. Anyone who obtains it can use your account, so do not
copy or share it. It is kept in:

- Linux: `~/.local/share/SteamCurator/session`, readable only by your user but not encrypted.
- Windows: `%LOCALAPPDATA%\SteamCurator\session`, encrypted for your Windows user.

Signing out deletes the local copy only. To invalidate the token itself, sign out other devices from your
Steam account's security settings.

## Browsing games

Games are listed by name with their total playtime and the date last played. Type in the filter box to
narrow the list. `Sign out` discards the list and returns to the sign in form. Restart the app to refresh.

The list contains the account's own games, including free games it has played. DLC, tools and games borrowed
through Family Sharing are not listed.
