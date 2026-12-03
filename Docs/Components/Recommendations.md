# Recommendations

## Flow

1. Take the appraised games, reading store information for any that lack it, since filtering by tag or type
   needs it.
2. Pick the seeds: games appraised Like or higher that pass the current filters, highest appraisal first, then
   most played, at most 12.
3. Ask the store for the released games similar to each seed, requiring the included tags. It cannot filter by
   type or name, so more are asked for when those filters are set.
4. Drop appraised and ignored games and anything that does not pass the filters.
5. Merge the lists into one ranking.
6. Read pictures and descriptions only for the page being shown, 24 at a time.

## Choices

- Both the seeds and the suggestions must pass the filters, so the filters narrow what a suggestion is drawn
  from as well as what is suggested.
- Similarity is Steam's own "more like this". Comparing tags locally was rejected: it needs a candidate pool
  and would rank worse than the store, which also knows what players of a game go on to buy and play.
- A suggestion scores, for each seed that lists it, the seed's weight (Favorite 4, Love 2, Like 1) divided by a
  factor that grows with its position in that list. Being near several seeds therefore counts for more than
  being near one. Rating only breaks ties.
- Dislike and Hate keep a game from being suggested but do not count against games similar to it.
- Owned and wishlisted games can be suggested; only appraised and ignored ones cannot.

## Failures

A seed whose similar games cannot be read is skipped with a warning. After three failures in a row the rest are
not asked, so that a blocked or unreachable store is not hammered. The search fails only if nothing was read.
