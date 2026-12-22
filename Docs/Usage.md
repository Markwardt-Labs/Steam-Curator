# Usage

## Window

The app opens maximized and draws its own title bar. Drag it to move the window, double click it to maximize or restore, and use
the buttons at its right end to minimize, maximize or close. Drag any edge or corner to resize. Once you are signed
in it also holds your account name, which opens a menu. Its middle shows what is being loaded or searched for in the
background, while anything is.

At its left is where you are: `Curator` on the games, followed on any other screen by the way there, such as
`Curator > Recommend`, `Curator > Settings` or `Curator > Recommend >` a game's name. The arrow beside it goes back one
screen. `Recommend`, `Taste` and `Settings`, in the menu under your account name, always lead straight back to the games.

## Signing in

Start the app, enter your Steam account name (not your profile name or email address) and password, and
press `Sign In`.

## Steam Guard

- Mobile authenticator: choose `Approve in App` and confirm in the Steam Mobile App, or choose
  `Enter a Code` and type the code it shows.
- Email: type the code Steam sends you.

`Cancel` abandons the sign in at any point.

## Staying signed in

After a successful sign in, the app goes straight to the games each time it starts, with no password or Steam
Guard prompt, and signs in to Steam behind them. `Sign Out`, in the menu under your account name, ends this and
deletes the saved sign in. The rest of what the app has saved about your games stays on this machine.

If signing in fails, for example because you are offline, your games as last read stay available with the reason;
choose `Refresh` from that menu or press F5 to try again. If Steam no longer accepts the saved sign in, for example because it expired or
you revoked it, the app deletes it and asks you to sign in again. Should signing out fail to delete it,
`Continue as <account>` and `Forget Saved Sign In` are offered.

What is saved is a sign in token, not your password. Anyone who obtains it can use your account, so do not
copy or share it. It is kept in:

- Linux: `~/.local/share/SteamCurator/session`, readable only by your user but not encrypted.
- Windows: `%LOCALAPPDATA%\SteamCurator\session`, encrypted for your Windows user.

Signing out deletes the local copy only. To invalidate the token itself, sign out other devices from your
Steam account's security settings.

## Games

There is one list of games: a grid of cards showing a game's banner, title, type badges, rating, tags, description
and screenshots, with how long you have played it and when you last did if it is in your library. Click a card for
the game's full information. To appraise, track or dismiss the game, right click its card, or focus the card and
press the Menu key: the menu starts with `Play` or `Install` and `Steam`, where they apply, and `Appraise`; then `Prioritize`, `Track` and `Backburn`; then `Dismiss` and `Expel`, each group set apart.
Choosing one the game already has, marked with a tick, takes it away. The information screen has buttons to appraise and track, the tracking one holding the same last two groups.

A card the app has saved from before is shown at once, and changes in place if the store now says otherwise. Any
other is a loading block, which cannot be clicked, until everything on it has arrived. Cards fill from the top of
the grid. All are the same height, so long names, tags and descriptions are cut short.

The filters decide which games it holds and, unless you choose a sort, how they are ordered:

| `Status`, `Tracking` and `Appraisal` | Shows | Order |
| --- | --- | --- |
| No `+` status or tracking level, and no `Appraisal` | Every game on the store | Highest rated first, unless a release date filter says otherwise |
| `+` on `Unreleased` alone | The games of yours, tracked or otherwise known to the app, that are not released yet | Highest rated first |
| `+` on `Owned`, `Shared` or both | Those games of your library | Most recently played first, never played last |
| `+` on a `Tracking` choice, `Priority`, `Tracked`, `Backburner` or `Dismissed`, alone or with others | Your tracked or dismissed games, and those of your library | Highest rated first |
| Only `Appraisal` set | Your appraised games | Highest rated first |

The app starts on the whole store. To start on your library, save `+` on `Owned` and `Shared` to the `Default`
view.

Games you have dismissed without appraising them are not listed with your appraised games, only under `+` on `Dismissed` in
`Tracking`. Appraised games are, dismissed or not, like any appraised game.

Ratings are the share of positive user reviews. Your own games rank them with the number of reviews taken into
account, so a few perfect reviews do not outrank thousands of nearly perfect ones. The store uses its own review
ranking.

Your library contains the games your account holds a license for, including free games you have added to it,
played or not, and the games your Steam Family shares with you. `Owned` is the former and `Shared` the latter,
leaving out those you also hold a license for. Shared games are marked `SHARED WITH YOU`, show your own playtime,
and are wishlisted when you track them, since you do not own them. Games your family cannot share, DLC, demos and tools are not
listed.

## Sorting

The `Sort` section at the top of the sidebar orders the games. Choose one, and press it again to go back to the
order above. Games that are equal are listed by name.

| Sort | First | Last |
| --- | --- | --- |
| `Appraisal` | `Favorite`, then down to `Hate` | Unappraised |
| `Tracking` | `Priority`, then `Tracked`, then `Backburner` | Untracked |
| `Rating` | Highest rated | Unreviewed |
| `Discount` | Biggest discount | Not on sale |
| `Last Played` | Most recently played | Never played |
| `Playtime` | Most hours played | Unplayed |
| `Size On Disk` | Largest installed game | Not installed |
| `Release Date` | Newest, or soonest under `Upcoming` | Without a date |
| `Alphabetical` | A to Z | |
| `Random` | In an order chosen by chance | |

A sort never hides a game. Steam's store knows nothing of your appraisals, tracking or playtime, so when the games come from
the store, `Appraisal` lists your appraised games first, `Tracking` your tracked games and `Last Played` and `Playtime` the games you have played and `Size On Disk` those installed and `Discount` those the app knows to be on sale, those that pass
the filters. The store's matches follow, none of them twice, in the order they would have without a sort.

Under `Appraisal` and `Tracking` each level is headed by its icon and name, with a horizontal bar along the rest of the row, so the
levels do not run together. The first level is headed too, at the top. Games with no appraisal or tracking form a level of their own,
`Unappraised` or `Untracked`, without an icon. Each level starts a new row, so the last row of a level can be left partly empty.

`Random` shuffles the games each time it is chosen and keeps that order until it is chosen again, so games do not move when you
appraise or track one, scroll or filter further. Press it again to go back to the usual order, and once more for a new shuffle. A view
that has it shuffles again whenever it is chosen. Where the games come from the store, which cannot order by chance, the search starts
at a page of matches picked at random and each page is shuffled, so the games vary from one choice to the next, and with
a recent release date range, which the store lists newest first, only each page is shuffled.

Where the games come from the store, it does the ordering:

- `Rating` uses the store's own review ranking.
- `Release Date` lists released games only, unless `Upcoming` is chosen.
- `Rating` leaves `Upcoming` games soonest first, since they have no reviews.
- `Alphabetical` leaves out the games the store gives no name.
- Combined with a release date range, `Rating` and `Alphabetical` may need many presses of `Search Further`, as may
  `Release Date` with a range that ended long ago.

## Type badges

Badges under a card's title show what the store says about the game:

- `Singleplayer`, `Multiplayer` and `Cooperative` are the store's own player categories.
- `Adult` marks what Steam labels as adult only sexual content. Milder nudity or mature content has no badge.

A game the store no longer shows has no badges.

No game or screenshot is hidden for its content, whatever your Steam store preferences. Press `−` beside
`Adult` to hide those games.

## Scrolling

The grid starts with four rows of cards. Each time the second to last row comes into view as you scroll, two more are
added below, and a window tall enough to show that row at once gets more straight away. How many cards a row holds
follows from the window's width. Only the descriptions and pictures of the cards added are downloaded. Changing a
filter starts again at the top with four rows. Which games the store matches is always asked of the store, never
taken from what was saved.

## Details

The `Details` switch at the foot of the filter sidebar chooses how the shown games show: the list of games and the
recommendations each have a switch of their own, and it shows the one of the list in view. The recommendations' switch
is on whenever the app starts, and is no part of a view. On, cards are as described above. Off, each game is only its
upright cover art, in rows centered in the window, with its marks in the top right corner, the hours played and size in
the top left and the price in the bottom left. A thick green line along the bottom marks a game that is ready to play:
released, in your library, and installed with no update waiting, running or paused. Clicking and right clicking work as
before, and pointing at a cover tells the game's name, and among recommendations what it is similar to. A game without
cover art shows its banner, or else its name.

Switching starts the grid again at the top. Views keep the games' switch, so the app starts as the `Default` view has it.

## Filtering

The filters are in a sidebar on the left, open each time the app starts. Drag its right edge to make it wider or
narrower; the width is kept until you close the app. Click `Collapse` at its foot to collapse it and the `Filters`
strip to open it again. Chosen filters keep applying while it is collapsed, and the strip shows how many there are, a name searched
for counting as one.

The sidebar is divided into sections that open and close, of which `Status` starts open. A section shows
what is chosen in it even while closed. Those below `Sort` filter:

| Section | Chooses | Shortcuts |
| --- | --- | --- |
| `Status` | `Owned`, `Shared`, `Installed` and `Unreleased` games to show or hide | |
| `Tracking` | `Priority`, `Tracked`, `Backburner` and `Dismissed` games to show or hide | |
| `Type` | Types to require or hide | |
| `Appraisal` | Lowest and highest appraisal | Each appraisal on its own |
| `Rating` | Lowest and highest percentage of positive reviews | `60%+`, `70%+`, `80%+`, `90%+` |
| `Review Count` | Fewest and most reviews | `10+`, `100+`, `1k+`, `10k+` |
| `Release Date` | Earliest and latest release date | `This Year`, `This Month`, `This Week`, `Upcoming` |
| `Price` | Lowest and highest price | `Under` and `Over` $10, $20, $40 and $60 |
| `Discount` | Smallest and largest percentage off | `20%+`, `40%+`, `60%+`, `80%+` |
| `Tags` | Store tags to require or hide | |
| `Positive`, `Negative` and `Neutral Descriptors` | Descriptors to require or hide | |

- Press `+` beside a type or tag to show only games that have it, or `−` to hide games that have it: a
  game must have all the `+` ones and none of the `−` ones. `Find A Tag` narrows the tags offered.
- Descriptors are offered in three sections, by whether your notes like them, dislike them or neither, the most
  liked or disliked first and those you have chosen above the rest. Each section has its own `Find A Descriptor`.
- Under `Status` and `Tracking` a game only has to be one of the `+` ones, so `+` on `Owned` and `Shared` is your whole
  library. It must still be none of the `−` ones. `Unreleased` is the exception: `+` on it keeps only games not yet
  released, among those the other `+` ones allow. `−` on it hides them, on the store too.
- Limits include the number itself, and either can be left open. Press a chosen shortcut again to undo it.
- While a section filters anything, games for which the value is unknown are hidden: unappraised ones by
  `Appraisal`, unreviewed ones by `Rating` or `Review Count`, and ones without a date or price by `Release Date` or `Price`. A game that is not on sale is none off, so
  `Discount` hides it from any limit above zero.
- Review counts are whole numbers, and `k` stands for a thousand: `2.5k` is 2500.
- Dates and the year, month and week shortcuts show released games only. `Upcoming` shows only games yet to be
  released. A picked date and a shortcut replace each other. Weeks start as your system's calendar has them.
- Price is what the store asks now, sales included, and zero for free games. It is in the currency of your
  account's country whatever the `$` on the shortcuts says. A game no longer sold has no price.
- Discount is the percentage the store has taken off the price, as the cards show it, and games you own count as none off.
  It is read with the rest of what the store says about a game, so it is as old as that was last read.

`Search By Name`, above the sections, narrows the games further. The recommendation screen has a sidebar of its
own instead.

Unless `Status` or a descriptor section has a `+`, or `Appraisal` is set, the games are searched on the store, which is
read further as you scroll down. Also:

- Without a sort, a release date range starting within the last three months, `This Week` and `This Month` among
  them, lists the newest first, and `Upcoming` the soonest first.
- The store cannot exclude types and does not know what is yours, so a `−` type or status is applied
  by the app, as are `Rating`, `Review Count`, `Release Date`, `Price` and `Discount`.
- If filters leave very few games, the app stops after a number of store requests and offers `Search Further`.
  A highest rating, a high lowest price or an old date range can need many presses, and pressing it again and
  again can make Steam ask you to wait.

## Views

A view is a set of filters, a sort and how games are shown, under a name. The dropdown at the top of the filter sidebar
selects one and applies it. `Default` is listed first and the others by name. The app starts with the default view selected,
as it does after signing in. That is the one marked with a house in the dropdown, and is `Default` until you choose another.

Changing a filter or the games' `Details` switch leaves the view as it was saved: an amber dot then marks it until you save.
Resetting, or choosing a view, the selected one included, discards the change.

The colored buttons under the dropdown:

| Button | Does | Asks first |
| --- | --- | --- |
| Green plus | Saves what is chosen as a new view and selects it | For its name |
| Blue disk | Replaces what the selected view has saved | To confirm |
| Grey circling arrow | Puts the filters, sort and `Details` switch back to what the selected view has saved | No |
| Purple house | Makes the selected view the default one, which the app starts on | No |
| Amber pencil | Renames the selected view | For the new name |
| Red bin | Deletes the selected view, then selects `Default` | To confirm |

The house is dimmed while the selected view already is the default. It only marks the view: what the app starts with is what the
view has saved, so save any changes first. Renaming the default view keeps it the default, and deleting it makes `Default` the default
again. `Default` can be saved to, but not renamed or deleted. The disk and the arrow are dimmed while nothing differs from
what is saved. Names
differ by more than their casing. In these prompts Enter goes ahead from the name field and Escape cancels;
confirmations start on `Cancel`.

A view keeps every section of the sidebar, `Sort` included, and the games' `Details` switch, but not `Search By Name`,
which resetting leaves as it is. A view saved before views kept the switch has it on. Its `This Year`, `This Month` or `This Week`
always means the present one.

Views are kept on this machine, separately for each account, and signing out leaves them in place. If they cannot be
read, the app says why and disables the dropdown and buttons.

## Game information

Click a game's card to open its information screen, which fills the window's width. Going back returns to your place
in the grid. A bar along the top, which stays in place as the page scrolls, holds the rating and the buttons
`Appraise`, `Track` and `Open Store Page`. Under the bar are two tabs, and every game's screen opens on `Overview`,
at the top, unless `Open Games On Details` is on in `Settings`, when it opens on `Details`.
The choice is kept for the account, and changing it leaves a screen already open as it is. Switching tabs returns to the top.

- `Overview` has the videos and screenshots on the left, and the banner with the game's logo, summary and facts on the
  right: release date, developer, publisher, price, then, for a game in your library, how long you have played it, and
  what the store says of it: the systems it runs on, how well it runs on a Steam Deck, how it is played, what else it
  offers (such as achievements, cloud saves and controller support) and the languages of its text, voices and, where
  they differ from its text, subtitles. Last come the store's tags. A discounted game shows the percentage off, its
  price before the discount struck through, the price now and when the sale ends. A fact the store does not give is left
  out.
- `Details` has three columns across the window's width: the description, the positive reviews and the negative
  reviews.

## Steam on this computer

Where the Steam client is installed on the computer the app runs on, the app shows what is installed and asks the client to act. Without
a client, none of it is shown. The app reads Steam's files every few seconds, so installing, updating or uninstalling a game, in the app or in Steam, shows
without reopening anything.

- `Installed` under `Status` shows the games installed, and the `Size On Disk` sort orders them by the space they take.
- A game of your library has `Play` when installed and `Install` when not, on the bar of its information screen and in its card
  menu. Neither works from a game you do not own.
- A `Steam` menu, on the same bar and in the card menu, holds `Uninstall` and `Verify Files` for an installed game,
  `Open Install Folder`, `Open Proton Prefix` where the game has one, and `Show In Library`, `Game Properties`, `Open Store
  Page In Steam` and `Open Community Hub`. Steam does the work and asks you to confirm an uninstall.
- The `Overview` tab shows `INSTALLED` with the size and any update, and, where you have set them in Steam, `LAUNCH OPTIONS` and
  `COMPATIBILITY` (the Proton or other tool). They are only shown: change them in Steam, which the app never writes to.
- If Steam cannot be reached or a folder is gone, a message says so.

## Videos and screenshots

The viewer on the information screen cycles through every video and screenshot of the game's store page, videos
first. Use the arrows at its sides or the Left and Right keys, which go round from the last to the first, or click a
thumbnail below it. The viewer grows with the window, but no taller than leaves its thumbnails in view where the
window allows.

Videos do not start by themselves. Click the picture or `Play` to start and pause one. Below it you can move
through the video and set the volume, which is kept for the next video until you close the app. Showing something
else or leaving the screen stops it.

Videos are played with GStreamer, which the app does not include. If it, or a plugin it needs, is missing, a
message over the video says what to install. Screenshots work without it.

## Description

The description, the first column of the `Details` tab, is formatted as on the game's store page: its
headings, paragraphs, text styles, lists, tables, links and pictures. Its short animations play silently, over and
over, while they are on screen. Without GStreamer they show as still pictures. Text can be selected and copied a
paragraph at a time.

## User reviews

The reviews users wrote on Steam are the second and third columns of the `Details` tab: the positive ones, then the
negative ones, each the most helpful first and 10 to a page. Each
heading shows how many reviews there are of its kind. Only English reviews of Steam purchases are shown, over
all time.

`‹` and `›` below a column turn its page and `«` returns to the first. The columns turn separately. Pages can
only be gone through in turn, and their number is an estimate. Long reviews are cut short until you press
`Show More`. Hover a spoiler to read it.

Steam does not give reviewers' names here: `View on Steam` opens the review in your browser, which shows who wrote
it. Only links to Steam's own sites can be followed from a review's text. Reviews are read only; voting on them and
writing your own are left to Steam. Steam may show anonymous readers reviews up to 10 minutes old.

## Appraisals

Choose `Appraise` in a game's card menu, or press the appraisal button on its information screen. A box opens with the
game's banner, which carries its title, the appraisals `Hate`, `Dislike`, `Like`, `Love` and `Favorite` to choose among,
and under them two lists, `What You Liked` and `What You Disliked`. Choosing the appraisal the game has, which is lit,
takes it away. Any game can be appraised, owned or not.

Write one aspect to a line. Enter goes on to a new one, the Up and Down keys to the one above or below, at the end of
its text, Backspace in an empty one or `×` deletes it, and `+ Add Aspect` adds one. Holding Backspace stops once the
aspect is empty, so that deleting it takes another press. Everything is saved as you go, and Escape closes the box. Once a descriptor tree is set up (see
below), the AI turns what you wrote into descriptors, shown in the box, which strongly raise or lower games that have
them: what you write here counts for more than anything else in making the tree and ordering games by it. A like counts
for more the higher you appraised its game, a dislike the lower, and both the more games you say it of. It
may also add judgments, such as tedious item hunting, which are rated from reviews. It reads them after the box is
closed.

A card shows its game's appraisal as an icon in its top right corner, and none for an unappraised game. Point at the
icon to see its name. Beside it, to its left, an amber flag marks a `Priority` game, a green bookmark a `Tracked` game, blue pause bars a `Backburner`
game, a grey crossed circle a dismissed one and a red one an expelled one. A violet clock, furthest left, marks a game the store says is not
released yet.

A game not in your library shows its price in a dark pill, under the rating on a detailed card and in the bottom left corner of
a cover. On sale, the pill also has the percentage off and the price before the discount struck through. Games the store names no price for,
and games you own, show none.

A game with playtime shows the hours played in a dark pill in the card's top left corner, rounded to the nearest hour
and at least `1`, followed by `HR`. From a thousand hours it is rounded to the nearest thousand and written with a `k`, so 2058 hours
shows `2k HR`. Point at it to see the exact playtime and last played date. A pill beside it gives the game's size, such as
`850 MB` or `8.9 GB`, in 1024-based units. For an installed game (see `Steam on this computer`) it is the space the game
takes on disk, with an accent outline while Steam has an update waiting, running or paused. For any other it is the
space Steam's file lists say installing it would take, in English and without add-ons, which can differ a little from
what it ends up taking; a game Steam lists no files for shows none. Point at it to read which. Both also show with
`Details` off.

| Appraisal | Icon |
| --- | --- |
| `Favorite` | Gold star |
| `Love` | Pink heart |
| `Like` | Green thumb up |
| `Dislike` | Orange thumb down |
| `Hate` | Red cross |

Your appraisal decides whether a game is ignored on your Steam account:

- Appraising it `Dislike` or `Hate` ignores it.
- Appraising it `Like` or higher, or removing a `Dislike` or `Hate` with `No Appraisal`, stops ignoring it.
- A game you dismissed stays dismissed and ignored whatever you appraise it, `No Appraisal` included. `No Appraisal` on
  a game without an appraisal changes nothing.
- If Steam cannot be changed at that moment, the appraisal is kept and a message says so. Choose it again later.
- Only what you do in the app counts. Appraisals already saved, and games ignored elsewhere, are left as they are
  until you choose an appraisal for them.

## Dismissing

`Dismiss`, in a game's card menu and in the menu of the tracking button on its information
screen, says a game does not interest you, whether or not you have appraised it. It is saved on this machine as dismissed, the game
is ignored on your Steam account, and tracking stops, taking it off the wishlist if you do not own it. A game that is
ignored on Steam and has no appraisal also counts as dismissed, wherever it was ignored. `+` on `Dismissed` under `Tracking`
lists these games, expelled ones too. Choosing `Dismiss` again, while a game is dismissed and so ticked, forgets the dismissal and stops
ignoring the game, except one with a `Dislike` or `Hate` appraisal, which that appraisal keeps ignored. The tracking button reads `Dismissed` and is
highlighted while a game is dismissed.

`Expel` is a stronger dismissal, for games you want nothing like. It does everything `Dismiss` does, and the game is
ticked under `Expel` instead. A game is either dismissed or expelled, so choosing one while the other is ticked changes it, with
no change to Steam, and choosing `Expel` again forgets it as `Dismiss` does. The card marks it with a red crossed circle and the tracking button reads `Expelled`.
Recommendations take more from an expelled game's tags than from a dismissed one's, and never suggest either.

Tracking a dismissed or expelled game, at any level, brings it back. A game ignored for its `Dislike` or `Hate`
appraisal alone is not dismissed, and tracking it leaves it ignored.

Appraising a dismissed game keeps it dismissed, with the appraisal. Dismissed games are never recommended.
A tracked game whose wishlist entry cannot be removed is not dismissed. Dismissing is saved before Steam is asked to
ignore the game, so a game Steam will not ignore, such as one that has left the store, is still dismissed, and a message says
that Steam did not ignore it. Bringing back a game with no appraisal is refused while Steam still ignores it, since
that is what makes it dismissed; with an appraisal, the game is brought back and a message says that Steam still ignores it.

Steam never sees your appraisals, only the ignoring. They are kept on this machine, separately for each account,
and signing out leaves them in place. If they cannot be read, the app says why and disables appraising.

## Recommendations

Choose `Recommend` from the menu under your account name, choose any filters, and press `Run` at the top of the sidebar. Games like
a set of those you appraised `Like` or higher, and of games with the tags you like best, are shown as cards, the ones
you are likeliest to enjoy first, each naming the games it is similar to or that it has tags you like, more of them
loading as you scroll, as with the games.

Once descriptors are set up (see below), the suggestions show at once and their games are described meanwhile, up to
the first 300. The top bar says how far that has got, and `Update Order`, over the top of the cards, then puts them in
the order the descriptors give. Cards placed by descriptors alone say `Matches by descriptors`.

- The sidebar holds `Seeds` and `Taste` (see below), then `Type`, `Rating`, `Review Count`, `Release Date`, `Price`, `Discount`,
  `Tags` and the three descriptor sections, all sections that start closed and scroll together, with no views, sort or search by name. They work as for
  the games, but are chosen separately: nothing is chosen to begin with, and what filters the games has no effect
  here. They are kept until you sign out or close the app. `Release Date` has no `Upcoming`, as only released games are suggested.
- `Type` and `Tags` apply to both sides: only your appraised games that pass them are compared against, and only games
  that pass them are suggested. If none of your `Like`, `Love` or `Favorite` games passes, nothing is searched. `Rating`,
  `Review Count`, `Release Date`, `Price` and `Discount` apply only to the games suggested, as they say what to look at and not
  what you like, so a favorite that is old or dear still leads to suggestions.
- The set, the games suggestions are similar to, is by default 22 games: 12 `Favorite`, 6 `Love` and 4 `Like`. What one
  appraisal cannot fill is made up from higher appraisals, the nearest first, and failing those from lower ones. With
  fewer appraised games to choose from, the set is made up from your tracked games, those of `Priority` first, then
  `Tracked`, then `Backburner`, and a wishlisted game counts as `Backburner`. A game you appraised is only ever taken by
  its appraisal. The ones taken are drawn at random, with a preference for games that differ from those already taken in
  their tags. `Seeds` changes the set.
- A suggestion ranks higher the more games of the set it is similar to, `Favorite` ones counting for more than `Love`
  ones, and `Love` for more than `Like`. A tracked game in the set counts as a `Love` if it is a `Priority`, as a `Like` if
  `Tracked`, and a quarter of that if `Backburner`. A game found by the tags you like best, which at least two of your liked games
  share, counts as one similar to a `Like`, and says `Has tags you like`.
- Each tag leans toward liked or disliked by how your games with it compare with your average game. Games whose tags
  lean toward liked rank higher, and games whose tags lean away rank lower. A `Favorite` counts for more than a `Love`,
  and a `Love` for more than a `Like`, so a tag your favorites have leans toward liked even if you only rated games well. `Hate` counts
  for more than `Dislike`, expelling without rating for more than a `Dislike` but less than a `Hate`, and dismissing without rating for less. Games you track without appraising them count too: a
  `Priority` as a `Love`, `Tracked` as a `Like`, and `Backburner` as a slight lean toward liked, so that a long wishlist
  does not outweigh what you appraised. A game's first tags count most, and a tag seen in few games leans little.
- Games that are among the similar games of many games, as popular ones are, rank lower, once enough have been read.
- Reviews count against a game when they are below 70% positive, the more the lower, and for it above 70%, the more the
  higher, up to about a half more at 100%. The more reviews there are, the more they count. Few reviews count for
  little, and none for nothing. Below 40% positive a game drops away sharply, more gently while it has under 10 reviews.
- A game whose tags, especially its rarer ones, are like those of the games in the set ranks higher.
- The first suggestions are spread out: when many in a row are most like the same game, the next ones from others come sooner.
- The games similar to one of yours are kept for three days, so a new run only asks the store about games not read since.
- Each run picks a new set and adds a little chance to the ranking, so results differ from run to run.
- Only released games are suggested, and never ones you have appraised, dismissed or tracked. Others in your library
  can be.
- Results stay as they are until you press `Run` again, which takes in changed filters, seeds and appraisals.
- `Clear`, under `Run` once a search has been made, stops any search still under way and forgets the suggestions, leaving the
  filters, seeds and pinned tags, and what `Taste` has learned, as they are.

### Seeds

The `Seeds` section at the top of the sidebar, closed to begin with, chooses the set. Its heading says `Default` or
what differs, such as `10/6/4 Drawn, 2 Added`.

- `Drawn By Appraisal` has `−` and `+` for how many `Favorite`, `Love` and `Like` games are drawn at random, from none to
  30 each. They work as above, so a count an appraisal cannot fill is made up from the others unless all are none.
- `Find A Game` searches the games the app knows the name of, those in your library and any it has shown, and lists up to
  eight. `Add` makes a game one that is always used, whatever its appraisal, even none, and whether or not it passes
  the `Type` and `Tags` filters. It comes on top of those drawn, and is not suggested itself. `Remove` makes a game one
  that is never drawn, though it still is not suggested if appraised. A game is added or removed, not both. Marked
  buttons show what a found game is.
- `Added` and `Removed` list the games chosen, each with `✕` to take it back out.
- `Reset To Default` appears once anything differs and puts everything back: 12, 6 and 4, nothing added or removed.
- Changing the seeds, like the filters, says the results are old. Signing out puts the seeds back to the default, as
  it clears the filters. If the seeds leave no game to draw from, the screen says so.
- Seeds shape only which games are compared against. What you have appraised, dismissed or disliked still shapes the
  ranking as before.

### Taste

The `Taste` section, below `Seeds` and closed to begin with, shows what your games say about tags and lets you overrule it. Its
heading says `Learned`, or how many tags are pinned, such as `2 Liked, 1 Disliked`.

- After a run, `Your Games Lean Toward` and `And Away From` list up to ten tags each, the most leaning first, with a
  tooltip saying how far. A tag appears once at least two of your games have it. Before a run, it says to press `Run`.
- `Find A Tag To Pin` lists up to eight matching tags with `Like` and `Dislike`, marked for what a tag is. A pinned tag
  leans as strongly as the strongest learned tags, whatever your games say, and a liked one is searched for by tag first.
  `Pinned` lists them, each with `✕`, and `Unpin All` appears once any is pinned.
- Pinning, like the filters, says the results are old. Pins and what was learned are cleared on sign out, and are not saved.

## Descriptors

Descriptors are fine-grained things games contain, much more specific than store tags, which an AI finds by reading
about each game. Recommendations are ordered by them, and games can be filtered by them. This needs the
[Claude Code](https://claude.com/claude-code) or Codex command line tool, installed and signed in on this computer.

Choose `Taste` from the menu under your account name. The controls are at the left and the descriptors, which are
together called the tree, fill the rest. Those your notes like are in a column under `Positive` and those they dislike
in one under `Negative`, the strongest at the top of each, and the rest are below under `Neutral`. Each shows its name,
its meaning and a score from -100 to 100 for how much your notes like or dislike it, and is coloured green or red the
more strongly the further that is from zero. A liked thing counts for more the higher you appraised its game, a
disliked one the lower, and both the more games you say it of. 100 or -100 is as much as ranking counts.

The padlock on a descriptor locks it: the AI then suggests no change to it, neither a new meaning or name nor deleting
or merging it. You can still change it by hand, and a lock stays through `Undo Last Change`.

The controls are:

- `AI` chooses `Claude` or `Codex`. Describing spends that subscription, four requests of ten games at a time.
- `Allow Describing` is off to begin with. While it is on and there is a tree, games are described in the background:
  the current suggestions first, then a game you open, then your library, then others shown. Turned off, what is
  running finishes and the rest waits. Waiting games are kept when the app closes, and it pauses at your
  subscription's limit.
- `Redescribe` appears when described games have not been checked against the current tree, and checks them for only
  what is new or redefined.

With no tree, `Create Tree` asks for one made from your notes first, and then the trends in your appraisals, tracked
games and dismissals. Anything you write in the box is covered too. Nothing is described until you have a tree.

With a tree, it is changed three ways:

- `Suggest From Trends` asks for what your notes and games now call for. It never suggests removing a descriptor your
  notes speak of.
- `Suggest From Request` asks for what you wrote in the box, and nothing else.
- `Add Descriptor`, or `Edit` on a descriptor, changes it by hand: its name and meaning, or `Delete`. These are saved
  at once.

Suggestions are marked in the tree before anything changes: added with a green edge, changed with an amber one and
what was there, and removed or merged with a red one and struck through. `Accept` makes them and `Cancel` drops them.

`Undo Last Change` takes changes back one at a time, up to 20, and `Reset Tree` empties the tree, which can be undone
the same way.

A `+` on a descriptor in the sidebar lists only described games that have it, and `−` hides those that do.

## Tracking

`Prioritize`, `Track` and `Backburn` in a card's menu, or in the tracking button on the information screen, say a game is one you are interested in,
and how much: `Priority` for those you want to get to soon, `Backburner` for those that can wait and `Tracked` for those in between. Choosing the level
a game has, which is ticked, stops tracking it, and choosing another level changes it. `+` on a level under `Tracking` lists the games tracked at it,
and `+` on all three lists every tracked game. A game's menu ticks its level, and the button shows it, coloured by it.

A game you do not own is also put on your Steam wishlist when you track it, and taken off it when you untrack it,
right away. Games you own, which Steam does not wishlist, are only tracked in this app. Games already on your
wishlist count as tracked on the `Backburner`, so choosing `Backburn` again takes one off the wishlist. There is no other way to change the
wishlist from the app. A game you untrack, or whose appraisal no longer passes the filter, stays on screen until
you change filters or leave the list.

A change that moves a game in the order, such as appraising or tracking it under the `Appraisal` or `Tracking` sort,
moves its card to the new place right away, even if the game no longer passes the filters. When the games come from
the store, an appraised or tracked game moves up among your own games at the top.

A tracked game's card shows a mark in its corner, and the tracking and dismissing choices tick what the game has.

Appraising a tracked game, with any appraisal, untracks it, taking it off the wishlist if you do not own it. If
Steam refuses, the appraisal is kept, the game stays tracked and a message says so. `No Appraisal` leaves tracking as it
is.

If Steam refuses the wishlist change, the game keeps the tracking it had and a message says so. The choice and
button are disabled until Steam has accepted the sign in, and when your wishlist and ignored games or your tracked
games have never been read.

## Settings

Choose `Settings` from the menu under your account name. Settings are kept for the account.

- `Open Games On Details` opens a game's information screen on its `Details` tab rather than `Overview`.

## Refreshing

The app reads from Steam when you first open it each day, and again whenever you choose `Refresh` from the menu under
your account name or press F5. Opened again the same day, it shows your games as last read and only signs in to Steam,
so that you can still track and dismiss games. A reading that failed, was incomplete or was cut off by closing the app
does not count, and is made again when you next open it. Press F5 after changing your games, wishlist or ignored games
elsewhere, to bring playtime and last played up to date, or when an error asks for it.

A purchase made through the app needs no refresh. After you open a game's store page from the app, either in Steam (`Open Store Page In Steam`) or from the
`Details` screen, and come back to the window, the app looks for new games in your library. A game you bought shows as owned at
once, with its `Install` option, and loses its price. Steam can take a while to list a new purchase, so the app looks
again after 5, 15 and 45 seconds, and when you come back again for the next ten minutes if it still found nothing. A game
Steam has installed that the app does not know as owned also prompts one such look. These looks only add games, and
leave out games shared with you.

You can keep using the app meanwhile; the top bar says what is being read, described or signed in to. Your games as last read show at once,
and games appear in, move within and leave the shown list as answers arrive, without losing your place. The
cards on screen are brought up to date too. Owned games come first, and the ones found
through licenses or your Steam Family a little later. The store is not searched again from the start unless the
search had failed, but games that turn out to be filtered out leave its results. On a first start the store is searched once Steam has said
which country your account is in.

## Saved data

The app keeps one database for each account, holding your appraisals, tracked games and views, your notes
and descriptors, your games, wishlist and ignored games as last read, and what cards you have seen showed, pictures included. It holds no password or token.

- Linux: `~/.local/share/SteamCurator/accounts/account-<name>.db`, readable only by your user
- Windows: `%LOCALAPPDATA%\SteamCurator\accounts\account-<name>.db`

`<name>` is your account name in lower case. Pictures take up most of it, up to 300 MB for an account, after which
those longest unused are dropped. Signing out keeps all of it. To remove it, delete the account's files while the app
is closed.

Steam has no copy of your appraisals or views, so back the database up if you want to keep them. Close
the app first, and take any files beside it whose names end in `-wal` or `-shm` too.

Appraisals and views saved by an earlier version, in `appraisals.json`, `views.json`
and `defaults.json` in the folder above `accounts`, are brought in the first time you sign in with this one. Those
files are left as they are and not read again, so changes made afterwards by an earlier version do not carry over.
The earlier `library.json` is moved into the database.

If a database or one of those files is damaged, the app says which and leaves it untouched. Repair or remove it, then
refresh.
