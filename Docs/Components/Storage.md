# Storage

Everything saved of a Steam account is in one SQLite database of its own. Only the sign in token is kept apart, in
its own file, since signing out deletes it and nothing else.

## What is in it

| Kept | Written | Read |
| --- | --- | --- |
| Appraisals, a row each | When changed | When the account is opened |
| Tracked games, dismissed games at each level, views, seeds and preferences, each whole as JSON | When changed | When the account is opened |
| Owned games, store information about games, wishlist and ignored games, a row each | As a refresh goes, and after a change | When the account is opened |
| Store tag names, whole | With the lists | When the account is opened |
| When all of it was last read from Steam | After a refresh without a failure | When the account is opened |
| What cards show, a row each | When the store answers | When a card is first shown |
| The games similar to a game, and those a search by tags found, a row each, in a table made when it is first used | When the store answers | When recommendations are searched |
| The sizes games take to install, a row each, in a table made when it is first used | When Steam answers | When a card is shown |
| Pictures, as downloaded | When downloaded | Before downloading |
| The descriptor tree, up to 20 earlier ones to undo to, the locked descriptors, the scores set by hand and the describing settings, each whole as JSON | When changed | When the account is opened |
| What games were found to have, notes, and the games waiting to be described, a row each | As games are described, and when changed | When the account is opened |
| What games are described from, a row each | When read for describing | Before reading again, for 90 days |

Values are mostly JSON in a column, since the app filters and sorts in memory and asks the database for little more
than rows by game. The layout has a version number, and a database of a newer one is not used.

## Writing only what changed

Lists are saved as a snapshot, compared row by row with what is there, so a refresh that finds nothing new writes
next to nothing and one that is cut off keeps what it got that far. Owned games and list entries that are gone are
removed. Store information is never removed, so a game that returns to a list is shown at once. A snapshot without
lists or tags, taken before they were read, leaves those saved as they are. Nothing is saved before the saved lists
have been read, as the snapshot would lack them.

## Caches

What cards show, their pictures, install sizes and the games similar to games are only copies, so their failures are
treated as nothing being kept. The similar games are dropped three days after they were read, and a size is asked for
again after a week. A picture's address changes whenever the picture does, so a kept one never needs to be checked. An
account's pictures are limited to 300 MB, past which those longest unused are dropped down to nine tenths of that.
Nothing else is ever dropped. Only the pictures of cards are kept, not the full size ones of the information screen.

Pictures are in the database, not in files beside it, so that an account's data is one thing to keep or remove.

## Failures

Appraisals, views and seeds cannot be read from anywhere else, so a database that is damaged is reported and
left as it is, never deleted or made anew. The next use tries it again, so repairing or removing it needs no restart.

## Threads and files

SQLite does its work synchronously, so all of it runs off the UI thread, one piece at a time. A write ahead log
keeps writes cheap. Closing the account or the app folds the log into the database; until then the `-wal` and `-shm`
files beside it are part of it. The database is created readable only by the user where the system has such
permissions.

## Earlier files

Versions before the databases kept `library.json`, `appraisals.json`, `views.json` and, before
views, `defaults.json`. An account's part of each is brought into its database the first time it is wanted, and this
is noted there, so that what has since been changed or removed does not come back. A file that is damaged is
reported and tried again later.

The files holding the user's own choices are left in place as a backup. `library.json` holds only what Steam has, so
it is removed once its account has it.
