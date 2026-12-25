# Architecture

## Steam network protocol instead of the Web API

SteamKit2 signs in as a Steam client would, so a user needs only their login. The Web API alternative needs
an API key and a public or own profile id. The trade-off is that the app handles the user's password.

## Library from three sources

The `Player.GetOwnedGames` service call returns names and playtime directly, but leaves out some games the
account owns. So the account's licenses are also resolved to applications through PICS, and any game found
only that way is added, with its playtime from `Player.ClientGetLastPlayedTimes`. Only applications the first
call did not name are read about, which keeps the extra requests to mostly DLC and tools.

A license counts only if it is the account's own and in force, which leaves out borrowed, expired, cancelled and
free weekend ones, and the package every account holds. Of its applications only those typed as games are added.

Shared games come from the `FamilyGroups` service, which is asked for the account's family and then for what the
others in it share. Only games it does not mark as excluded from sharing are added. Borrowed licenses were not
used for this, since they would not say which games can actually be played.

A source that fails costs only its own games: the rest are shown with a warning.

## Store requests for what SteamKit2 lacks

SteamKit2 offers no wishlist, ignored games or catalog browsing, so those are read from the store over HTTPS,
signed in with a short lived access token from the same session. A Web API key was rejected for the same reason
as above. The trade-off is reliance on requests Valve does not document.

## One list, filtered

The library, the tracked games and the store are not separate screens: status is a filter like the others, so that
they can be combined and narrowed the same way. Where the games come from follows from the filters. Only this
machine knows what belongs to the account and what is appraised, so asking for either lists the games it has, and
anything else searches the store. Excluding a status does not ask for games of this machine, so it
filters the store's matches.

A sort hides nothing, so it does not change where the games come from. The store does the ordering of its own
matches, except by appraisal, tracking and playtime, which only this machine knows: a search ordered by any is led by the
games this machine knows them of, followed by the store's matches without repeating any. Listing only those games
was rejected, since choosing an order would then hide games. Without a chosen sort the filters pick the order most
useful for what they ask for, which is why no sort is itself a choice. A sort is kept in views like a filter but is
not one: it hides nothing, so it is neither counted nor cleared with them.

Included statuses and tracking levels are alternatives, unlike included types and tags: a game is seldom more than one of
them, so requiring all would show next to nothing. Statuses and tracking levels are one filter and one saved choice,
shown in two sections, since both only ask how a game stands with the account. Unreleased is the one choice that
narrows instead: together with others, a game must be released-not-yet and one of them. Since only this machine knows
which games it has information about, including it lists those, and the store's unreleased games are found with the
release date's `Upcoming` instead.

The store is viewed from the account's country, which decides prices and what is sold, so its first search waits
until that is known from what was saved or from Steam.

## One entry per game

Lists are views over a single set of entries rather than copies, so tracking or appraising a game in one place
needs no synchronizing. The names, ratings, tags, prices and release dates of owned, wishlisted and ignored games
are read whole, since sorting and filtering them needs all of it. The store's games number in the tens of
thousands, so the store filters and sorts them as far as it can.

## Types from store categories

Singleplayer, multiplayer, cooperative and adult come from the store's player categories and content
descriptors, not from its user applied tags of similar names. Categories are what the developer declares, and
they arrive with data that is read anyway.

## Nothing hidden for its content

Left to itself, the store hides games with sexual content from visitors who are not signed in and keeps mature
screenshots apart. The app asks for both, so that the only thing hiding a game is a filter the user chose.

## Cards loaded as they are scrolled to

Descriptions and pictures are far the heaviest part of a game, so a grid starts with four rows of cards and adds two
whenever the second to last comes into view, which leaves a row in hand while they load. Counting rows rather than
games keeps the end of the grid even whatever the window's width, and a narrower window never takes away what was
scrolled to. The view only reports the width and the reaching of the end, to `ICardRows`; the owner of the grid
decides whether that shows more of what it has or reads the store further. A card keeps its pictures until the grid is
rebuilt, so memory grows with how far one scrolls, by about 2 MB a card as measured. Freeing those scrolled past was
left out: it needs a grid that virtualizes and pictures read again on the way back.

A card is made either detailed or as its poster alone, and downloads only what that shows: a poster card has one
picture. Changing between the two therefore makes the grid's cards anew rather than hiding parts of them, with what
the store said of the games still at hand. Views keep which is shown in their `FilterSet`, but it is applied apart
from the filters, as it changes no game's place in a list and so is no reason to search again.

A card with nothing saved is a loading block until its text and all its pictures have arrived, so that it is never
read while it is still changing. One with something saved is shown with it at once and asked about meanwhile, and
only what differs changes, new pictures only once all of them have arrived. If the store cannot be read or no longer knows the game, it shows what its entry knows instead, so
no game is missing from its list. Its height follows from its width alone, which keeps cards from moving as others
fill: text that does not fit is cut short.

Pictures are downloaded for three cards at a time, in the order of the grid, and the store is asked about the first
three on their own. Measured against Steam, the first of 24 cards is then complete in about 0.8 seconds instead
of 2.3, and the first six in 1.3 instead of 2.5, with all 24 taking as long as before. Filling strictly one card at a
time was no quicker for the first and made all 24 over half as long again, and asking the store
about each game separately would have added a request and its wait to every card.

Excluded types and statuses and the rating, review count, release date and price limits are applied to search
results on this machine, since the store search cannot do them. The store is therefore asked for more until the rows
wanted are full. Such filters can leave very few games, so one reading stops after 10 requests and the user chooses
whether to go on, rather than reading the whole store and being throttled; for the same reason, reaching the end does
not repeat a reading that stopped or failed. A recently starting release window is searched newest first, which finds
its games at once and shows where to stop.

## Filters are values

Besides status, tags and types, each filter's choice is one immutable value that says what passes it. The
sidebar, the grid and the saved views all use that value, so they cannot disagree. A
release period is kept as the period, not as dates, so that a saved "this week" stays this week.

## Videos through the system's GStreamer

The store offers trailers only as adaptive streams, and the UI toolkit has no video control. GStreamer is called
directly, and its pictures are drawn by the app, so a video behaves like any other part of the screen on every
platform. It was chosen because desktop Linux usually has most of it and nothing has to be shipped. Shipping LibVLC
or FFmpeg with the app was rejected: either adds far more than the app weighs, and FFmpeg would also leave sound
and its timing to be written. The trade-off is that videos depend on what the user has installed, which on Windows
is usually nothing.

The player starts no threads of its own and raises no events: the viewer asks it for news and the newest picture
about 30 times a second. Pictures are scaled down to at most 1280 by 720 before they are copied to the screen.

## Descriptions drawn by the app

Store descriptions are formatted, and the UI toolkit has no web view. Embedding a browser was rejected for its size
and for running whatever a page holds, so the app reads the store's markup itself and lays it out with ordinary
controls. The trade-off is that the look follows the store's styles by hand and will not follow changes to them.

The store sends most pictures of descriptions only as AVIF, which the toolkit cannot decode, so libvips is shipped
for that. ImageMagick would have done too, at about twice the size, and the system's libraries were rejected because
Windows has none. Animations are short videos, played with GStreamer like the trailers.

## Reviews a page at a time

Reviews are read when a game's screen is opened, apart from the rest of it, so that neither waits for or fails with
the other. They are not saved, since they change constantly and are only read in passing.

The positive and the negative reviews are read as two lists of their own, each the most helpful first, rather than
as one list split afterwards, since a game's few negative reviews would otherwise be lost among its many positive
ones. Each pages on its own. Steam reaches a page only through the one before, so the pages cannot be jumped
between. Those already passed are kept, which makes going back free. An endless list was rejected for the same
reason as for cards.

They sit with the description in a tab of their own, three columns across the whole width, since that much text
does not fit beside the videos and the facts.

Any user may have written a review, so its links are only followed to Steam's own sites, lest it lead somewhere
that poses as them.

## A database for each account

So that there is something to show before Steam answers, what is read of an account is saved, along with what only
the app knows of it. It is a SQLite database for each account: whole JSON files would be rewritten for every change,
and saving pictures and the progress of a refresh would make that often. One database for each account, rather than
one shared or a separate cache, makes an account's data one thing to keep, move or remove. It is kept when signing
out, since the next sign in is quicker with it.

Which games a store search finds is not saved. A saved first page could be of other games than the search now finds.

## Appraisals kept by the app

Steam has no five step rating, and its reviews are public and only for owned games, so appraisals are kept by the
app. The trade-off is that appraisals do not follow the user to another machine.

## Ignoring and dismissing

Steam has only one way to mark a game as not wanted, ignoring, which the curator gives two meanings: an ignored game
with a Dislike or Hate is ignored for that, and one without an appraisal is dismissed as avoided, the user's way to say a game
holds no interest. Dismissing is also a status of its own, saved on this machine for any game, appraised or not, and so independent of what
Steam and the appraisal say: a game is dismissed when it is saved so, or else when it is ignored without an appraisal,
which keeps what was ignored before the status existed or on Steam itself. Dismissing ignores the game on Steam as well, after it is saved, so that a game Steam will not ignore can still be dismissed. Dislike
and Hate ignore a game, and the other choices, removing a Dislike or Hate included, stop it, unless the game is
dismissed. Dismissing is a choice of its own, kept with the tracking ones since it is their opposite, so that it is
a filter choice like the others rather than a list. Dismissing has three levels, each saved apart, which behave the same everywhere but for what the taste profile takes from them: they are one filter choice, and a passed game weighs nothing, an avoided one 0.5 against it and an expelled one 1.5. Pass exists so that a game can be kept from being suggested without that counting against games like it, so passed games are left out of everything that learns the user's taste. Tracking and dismissing undo each other, so no game is both. Dismissed games are not listed among the appraised ones and need not be:
the games shown by default are those the user has appraised.

This happens as part of the user's own choice, never to what is merely read: applying it to saved appraisals or to
Steam's list would change the account or the appraisals in bulk without being asked, and a game can be ignored on
Steam for having been played elsewhere, which is no dislike.

## Tracking over the wishlist

Steam's wishlist cannot hold a game the account owns, so it cannot be what the user means by being interested in a
game. Tracking, which has a level of backburner, tracked or priority, is the user's own record, kept on this machine, and the wishlist follows it for games that are not
owned, so that Steam's own pages show them too. A game on the wishlist counts as tracked on the backburner even without the record, so
the existing wishlist is not lost to the change and untracking it takes it off. The wishlist is never changed by
anything but tracking, so the app has no wishlist control of its own.

Tracking does the wishlist change first, since Steam may refuse it, and only then saves the record, so a refusal
leaves the game as it was. A record that cannot be saved after the wishlist was changed is reported, and trying
again finishes it.

## Recommendations run on request

Unlike the list of games, recommendations do not follow every filter change: one search asks the store about every game
of the seed, which are kept for a few days, so it runs when the user asks and earlier results are marked as out of date.

## AI through the user's subscription

Descriptors are found by the Claude or Codex command line tools under the user's own sign in, rather than an API key:
there is nothing to set up or secure, and the cost is bounded by the subscription, so the app tracks no usage. It is
off until the user allows it, and everything works without it.

## Card actions in a menu

Cards carry no buttons, only what describes the game and the icon of its appraisal, and their actions are in a
context menu. The trade-off is that the menu has to be discovered.

## Views

The Default view is applied when an account is opened, before there are games to show, and afterwards the filters
change only when the user changes them or chooses a view: a refresh must not undo what the user has chosen since.

Changes are not saved to the selected view as they are made, since a view would then not survive being looked
around from. Resetting goes back to what is saved, and so does choosing the selected view again, which is why the
dropdown is a button with a menu: a combo box reports nothing when its selection is chosen again.

Prompts are drawn over the games rather than as windows of their own, which would need their own title bar and
could not be placed the same way on every platform. A change shows only once it is saved.

Like appraisals, views are kept on this machine. Tag names are saved with their ids, so that chosen tags can be
shown before the store has been read.

## Toggled games stay until the list is rebuilt

Removing a card as soon as its game is toggled would move another game under the pointer and take away the way
to undo. It also keeps the cards after it where they are.

## Opening reads Steam once a day

A full reading takes long enough to be in the way of a second look at the app, and little changes within a day, so
opening reads Steam only if it has not been read without a failure since midnight. The day was preferred to a span of
24 hours, which would push the reading ever later for someone who opens the app at about the same time each day. An
opening that skips it still signs in to the store, as changing the wishlist and ignored games needs that, and so still
learns of a session Steam no longer accepts.

## Refreshing changes the grid in place

What the user asks for, another list or filter, builds a new grid read from its top. What arrives by itself, or by
scrolling to the end, is applied to the shown one as insertions, moves and removals of cards, which keeps the loaded
cards and scroll position.
Replacing it, or disabling controls until a refresh ends, was rejected: reading a large library takes long enough
to be in the way.

Three things follow from acting on partial answers:

- Games are removed from the library only when every source of it was read, since a shared or license only game
  is not known until late.
- A wishlist or ignore change made while those lists are being read is applied over the answer, which may predate
  it.
- A game known only by its id is left out until the store has been asked about it.

## The local Steam client does the doing

Playing, installing, uninstalling and the rest are `steam://` links opened through the desktop (`Process.Start` with the shell), so the
installed client handles them and the app needs no knowledge of how a game runs. Folders open the same way. A link cannot say whether it worked, and
one sent while Steam is starting can be lost; the app only reports a link nothing could open.

What is installed and set is read from Steam's own files and never written: `steamapps/appmanifest_*.acf` of every library folder in
`libraryfolders.vdf` (a game is installed when `StateFlags` has bit 4, its size is the `SizeOnDisk` Steam recorded, never a scan of the folder),
`config.vdf` for the compatibility tool and `userdata/<account>/config/localconfig.vdf` for launch options. A running Steam keeps
`localconfig.vdf` in memory and overwrites the file on exit, so editing it would be lost or corrupt Steam's state; launch options and tools are
therefore shown, not edited. The account's folder is found from `loginusers.vdf` by account name. Steam's folders are looked for in the usual places
of each system. A polling timer rereads them, since watching files is unreliable across the several libraries, and updates entries only when a reading differs from the last.

## Sizes from product information

The store's catalog gives no install size, and the publisher's system requirements are free text, so the size of a
game that is not installed is added up from the file lists in Steam's product information (PICS): the files for this
system, or for Windows where the game is not made for it, since Proton runs those. It is read over an anonymous
connection, which needs none of the account, at the cost of the few games Steam only describes to their owners.
Only games on cards are asked about, and the answers are kept for a week.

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
and styles control parts only for looks that Fluent has no brush for. The scroll bar is the exception, its template
replaced as a whole: Fluent's has arrow buttons and shrinks to a hairline when the pointer is elsewhere, which no
brush changes.

## One connection per call

Each call, including a refresh, creates a client and tears it down afterwards, so there is no reconnect or session
state to manage. A password sign in therefore connects twice, which keeps signing in separate from reading. Only establishing the connection is retried, since some Steam servers refuse or drop it and no
credentials have been sent at that point.

## Purchases are looked for, not waited on

Steam tells nothing of a purchase made in its client or on its website to an app that connects only per call, and keeping a
connection open for the license push was rejected for that reason. Instead the app looks when a purchase is likely: when the window
returns to the front after a store page was opened from it, and when Steam's files show a game installed that the library does not
hold. The look is `ReadOwned`, which signs in and reads only Steam's list and the licenses, not the shared games, web sign in
or store, so it is quick enough to repeat. Steam's list trails a purchase, so a look that finds nothing is repeated a few times at
growing intervals, and an expectation lasts ten minutes. Because the read is partial it only adds games and never removes any.
Installed games that are not owned are looked for once each, as tools Steam installs itself would otherwise be looked for forever.

## Separate logon id

The logon uses a random login id so that it does not replace a Steam client signed in on the same machine.
