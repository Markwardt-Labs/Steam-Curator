# Recommendations

## Flow

1. Take the appraised games, reading store information for any that lack it, since filtering by tag or type
   needs it, the games dismissed without an appraisal and those tracked without one, where the information is known of.
2. Build a taste profile from their tags: what the liked and tracked games have in common, and what the disliked and dismissed ones do.
3. Take the seeds: the games the user added, always, and then, at random from the games appraised Like or higher that pass
   the tag and type filters and are not removed, by default 12 Favorite, 6 Love and 4 Like. Any of those that the appraised
   games cannot fill is drawn from the tracked games, Priority first. A shortfall is filled from the nearest higher appraisals and then the nearest lower, once every
   appraisal has had its own share. Games are drawn in a random order, and each is chosen from the next few for
   being least like those already chosen. Nothing is remembered of earlier runs.
4. Ask the store for the released games similar to each seed, requiring the included tags, unless the same was read
   in the last three days. It cannot filter by type, so more are asked for when a type is chosen.
5. Search the store for games with the user's two or four most telling liked tags, two at a time, together with the
   tags chosen as filters, and read the games found.
6. Drop appraised, dismissed and unreleased games and anything that does not pass the tag and type filters.
7. Merge the lists into one ranking, scoring each game by its matches, its tags, its reviews, how common it is and a
   little chance.
8. Spread the first of the ranking, so that games most like one seed do not take all of it.
9. Read pictures and descriptions only for the cards shown: four rows at first, and two more as the end of the grid
   is scrolled to.

## Choices

- The filters are the recommendations' own, apart from those of the lists, so that what was chosen to browse the
  games does not silently narrow what is suggested. Only tags and types are offered: they say what kind of game is
  wanted, so they narrow what a suggestion is drawn from as well as what is suggested.
- Similarity is Steam's own "more like this", which supplies the candidates. Comparing tags alone was rejected: it needs
  a candidate pool and would rank worse than the store, which also knows what players of a game go on to buy and play.
  The user's tags are used on top of it, as a nudge and as one more place to look.
- Seeds are shared out by appraisal so that a long list of favorites does not shut out what else the user enjoys,
  and drawn at random so that a library with more than fit is covered over several runs. A bigger set than before
  makes a ranking steadier, and the cache of similar games is what pays for it. Preferring games unlike the others
  drawn spreads a run over the user's tastes rather than one of them.
- A suggestion's similarity adds, for each seed that lists it, the seed's weight (Favorite 4, Love 2, Like 1). A
  quarter of that fades with its position in the list: enough to order games with the same matches, too little to
  outweigh having more of them. A game found by tags is worth one weight of 1, as a Like is.
- The taste profile treats a game's foremost tags as worth more, and tags found in few of the user's games as worth
  more than those found in many. A game's affinity, how like the liked profile its tags are, raises its score by up to
  half. Its aversion, how like the disliked and dismissed profile, lowers it by up to 40% of how far it exceeds the
  affinity, so tags that liked and disliked games share count for nothing. Hate counts twice a Dislike, and a
  dismissal half.
- Games Steam lists as similar to many games are often just well known. Once eight lists have been kept, a game in all
  of them loses 40% of its score, in proportion to how many it is in. The lists counted are those not narrowed by tags,
  across the account's recent runs.
- Reviews are weighed by their number: a game's percentage is first drawn toward 75% as if it had 20 more reviews. Below
  70% the score is then multiplied by the square of the percentage over 70, so that it eases in just under the line
  and bites hard far below it. Better reviews earn nothing, as popularity is not what is asked for. Few reviews hardly
  move the percentage, and none leave it at 75%, which is no penalty.
- Each score then moves by up to 10% either way by chance: close games change places between runs, while clearly
  better matches stay ahead.
- The ranking is then spread: each game is placed where its score is highest after 5% is taken off for each time its
  closest seed led one of the last 12 games, beyond a fair share of them. Only games among the next 40 are compared, so a
  clearly better match is never held back for long.
- The seeds are the user's to shape, by the count of each appraisal and by games added and removed, and `SeedChoice`'s
  defaults are the numbers above, so the one place they are written is also what resetting returns to. Added games bypass
  the tag and type filters, since choosing a game by hand says more than a filter does, and come on top of the counts, so
  that adding a game never costs another its place. They weigh as their appraisal does, and as a Like when they have
  none or a lower one. A removed game is only left out of the draw: it still counts in the taste profile and is still
  not suggested if appraised. The choice is kept until sign out, like the recommendation filters, and is not saved.
- Tracking is a weaker verdict than an appraisal, so a tracked game counts only without one. In the taste profile a Priority
  weighs 2 as a Love does, Tracked 1 as a Like does and Backburner 0.1, small because a wishlist is long and its games are
  only wanted. Backburner games do not count among the tags that liked games share, which choose what is searched for by tag.
  As seeds, tracked games only make up what the appraised ones cannot, so appraisals stay the voice that decides, and weigh 2, 1
  and 0.25. Wishlisted games are Backburner, as everywhere in the app.
- Dislike and Hate keep a game from being suggested, and count against games with tags like theirs, but a list of games
  similar to them is not read.
- Owned games can be suggested, being no less worth recommending for it; appraised, dismissed and tracked ones never
  are, since the user has already said what they think of them or means to play them.

## Storage

The similar games of a seed are kept in the account's database for three days, by seed, country, how many were asked for
and the tags the store was asked to narrow by. A copy that cannot be read is as good as none. The number of keeps of each game
across the lists not narrowed by tags is what makes a game common.

## Failures

A seed whose similar games cannot be read is skipped with a warning. After three failures in a row the rest are
not asked, so that a blocked or unreachable store is not hammered. The search fails only if nothing was read. A failed
search by tags leaves the other suggestions, with the same warning.
