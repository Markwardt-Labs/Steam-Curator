# Recommendations

## Flow

1. Take the appraised games, reading store information for any that lack it, since filtering by tag or type
   needs it.
2. Pick the seeds at random from the games appraised Like or higher that pass the tag and type filters: 8 Favorite,
   4 Love and 2 Like. A shortfall is filled from the nearest higher appraisals and then the nearest lower, once every
   appraisal has had its own share.
3. Ask the store for the released games similar to each seed, requiring the included tags. It cannot filter by type,
   so more are asked for when a type is chosen.
4. Drop appraised and dismissed games and anything that does not pass the tag and type filters.
5. Merge the lists into one ranking, scoring each game by its matches, its reviews and a little chance.
6. Read pictures and descriptions only for the cards shown: four rows at first, and two more as the end of the grid
   is scrolled to.

## Choices

- The filters are the recommendations' own, apart from those of the lists, so that what was chosen to browse the
  games does not silently narrow what is suggested. Only tags and types are offered: they say what kind of game is
  wanted, so they narrow what a suggestion is drawn from as well as what is suggested.
- Similarity is Steam's own "more like this". Comparing tags locally was rejected: it needs a candidate pool
  and would rank worse than the store, which also knows what players of a game go on to buy and play.
- Seeds are shared out by appraisal so that a long list of favorites does not shut out what else the user enjoys,
  and drawn at random so that a library with more than fit is covered over several runs.
- A suggestion's similarity adds, for each seed that lists it, the seed's weight (Favorite 4, Love 2, Like 1). A
  quarter of that fades with its position in the list: enough to order games with the same matches, too little to
  outweigh having more of them.
- Below 70% positive reviews the score is multiplied by the square of the percentage over 70, so that it eases in
  just under the line and bites hard far below it. Better reviews earn nothing, as popularity is not what is asked
  for. No reviews are no penalty.
- Each score then moves by up to 10% either way by chance: close games change places between runs, while clearly
  better matches stay ahead.
- Dislike and Hate keep a game from being suggested but do not count against games similar to it.
- Owned games can be suggested, being no less worth recommending for it; appraised, dismissed and wishlisted ones never
  are, since the user has already said what they think of them or means to play them.

## Failures

A seed whose similar games cannot be read is skipped with a warning. After three failures in a row the rest are
not asked, so that a blocked or unreachable store is not hammered. The search fails only if nothing was read.
