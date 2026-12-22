# Recommendations

## Flow

1. Take the appraised games, reading store information for any that lack it, since filtering by tag or type
   needs it, the games dismissed without an appraisal and those tracked without one, where the information is known of.
2. Build a taste profile from their tags: for each tag, whether the games with it are better or worse than the user's average game.
3. Take the seeds: the games the user added, always, and then, at random from the games appraised Like or higher that pass
   the tag and type filters and are not removed, by default 12 Favorite, 6 Love and 4 Like. Any of those that the appraised
   games cannot fill is drawn from the tracked games, Priority first. A shortfall is filled from the nearest higher appraisals and then the nearest lower, once every
   appraisal has had its own share. Games are drawn in a random order, and each is chosen from the next few for
   being least like those already chosen. Nothing is remembered of earlier runs.
4. Ask the store for the released games similar to each seed, requiring the included tags, unless the same was read
   in the last three days. It cannot filter by type, so more are asked for when a type is chosen.
5. Search the store for games with the user's two or four most telling liked tags, two at a time, together with the
   tags chosen as filters, and read the games found.
6. Drop appraised, dismissed and unreleased games and anything that does not pass the tag, type, rating, review count, release date, price and discount filters.
7. Merge the lists into one ranking, scoring each game by its matches, its tags, its likeness to the seeds, its
   reviews, how common it is and a little chance.
8. Spread the first of the ranking, so that games most like one seed do not take all of it.
9. Read pictures and descriptions only for the cards shown: four rows at first, and two more as the end of the grid
   is scrolled to.
10. Have the games described by their descriptors, and offer the order that gives once they are.

## Choices

- The rating, review count, release date, price and discount filters are applied to the suggestions only, on this machine as in the lists. The seeds are not
  filtered by them, since they would otherwise cut the user's taste down to games of one price or age. Like a type, they leave fewer
  of the similar games passing, so more are asked for while any is chosen. The store's similar lists are not narrowed by them, so the cache is shared.
- The filters are the recommendations' own, apart from those of the lists, so that what was chosen to browse the
  games does not silently narrow what is suggested. Tags and types say what kind of game is wanted, so they narrow what
  a suggestion is drawn from as well as what is suggested.
- Similarity is Steam's own "more like this", which supplies the candidates. Comparing tags alone was rejected: it needs
  a candidate pool and would rank worse than the store, which also knows what players of a game go on to buy and play.
  The user's tags are used on top of it, as a nudge and as one more place to look.
- Seeds are shared out by appraisal so that a long list of favorites does not shut out what else the user enjoys,
  and drawn at random so that a library with more than fit is covered over several runs. A bigger set than before
  makes a ranking steadier, and the cache of similar games is what pays for it. Preferring games unlike the others
  drawn spreads a run over the user's tastes rather than one of them.
- A game's score is multiplied by the square of 0.3 plus its tag likeness to the two seeds it is most like, rarer
  tags counting for more and the most alike candidate counting as 1. Steam's similar lists hold much that shares only
  a genre, and on the test sets this alone took strong matches in the top 20 from 10 to 24 of 100.
- A suggestion's similarity adds, for each seed that lists it, the seed's weight (Favorite 4, Love 2, Like 1). A
  quarter of that fades with its position in the list: enough to order games with the same matches, too little to
  outweigh having more of them. A game found by tags is worth one weight of 1, as a Like is.
- The taste profile gives each tag a signed lean: the sum over games of the verdict's distance from the average verdict,
  times the tag's share of the game, over the shares' total plus 3 (so one game says little). A verdict is Favorite +3,
  Love +2, Like +1, Dislike -1, Hate -2, dismissed -0.5, expelled -1.5, and tracked Priority +2, Tracked +1. Measuring from the average
  is what lets a user who only rates games well still show a taste: a tag of their favorites leans up and one of
  their likes leans down. A game's top five tags count, each 0.4 as much as the one before, shares summing to one per game.
  A Backburner game is a fixed +0.1 lean outside the average, since a wishlist is long and would drag it down and
  make its tags look disliked. A game's lean is its tags' leans weighted by share; four times that, clamped to 0..1,
  raises its score by up to half as its affinity, and the same below zero as its aversion lowers it by up to 40% of how
  far it exceeds the affinity. This replaced comparing a game's tags with a liked and a disliked profile as vectors: on
  the author's own appraisals, held out one at a time, it ranked a liked game above a disliked one 67% of the time against
  62%, and rank-correlated with the verdict at 0.33 against 0.19, and it held across a wide range of settings.
  Steam's weight for each tag, and more than five tags, were tried the same way on 292 appraisals and left out: shares
  taken from the weights ranked a liked game above a disliked one 64% of the time against 67%, and 8 to 20 tags managed
  65 to 66%, ranking liked games above dismissed ones worse the more there were (56% at 20 against 62%). No mix of the two
  was better by more than chance would explain.
- A pinned tag leans 0.3, as strongly as the strongest learned tags, replacing what was learned. Liked pins come first
  among the tags searched for. Tags that lean down are not left out of that search, only ranked last, so a small profile
  still has tags to search by. The cosine comparison of tag vectors survives only as the likeness of two games, which
  spreads the seeds.
- Games Steam lists as similar to many games are often just well known. Once eight lists have been kept, a game in all
  of them loses 40% of its score, in proportion to how many it is in. The lists counted are those not narrowed by tags,
  across the account's recent runs.
- Reviews are weighed by their number: a game's percentage is first drawn toward 75% as if it had 20 more reviews. Below
  70% the score is then multiplied by the square of the percentage over 70, so that it eases in just under the line
  and bites hard far below it. Above 70% it is multiplied by up to 1.6, in a straight line to 100%, so that a 95% game
  ranks about a half above a 70% one with the same matches. Better reviewed games are likelier to be enjoyed, but the bonus is
  kept below what a seed's own weight or a few matches more are worth, as the point is games like the user's, not the
  best known. Few reviews hardly move the percentage, and none leave it at 75%, which is neutral.
- A game rated below 40% (its percentage as it is) also falls exponentially, by a further factor of e for each ten
  points, so that a game players reject is all but gone however well it matches. A single review brings none of that
  fall, and each one after an equal share more of it, up to all of it at 10, where Steam starts to name a rating: one bad
  review cannot bury a game, and there is no number of reviews at which it suddenly drops.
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
- The taste is shown read only, with pins as the one way to change it, rather than letting the user set a weight per tag: the
  learned leans are many and small, and pinning is the rare correction of a tag the games misjudge. The lists name only
  tags in two or more games, as one game's tag is noise. Pins are kept until sign out, not saved, as the seeds are.
- Tracking is a weaker verdict than an appraisal, so a tracked game counts only without one. In the taste profile a Priority
  counts as a Love, Tracked as a Like and Backburner as the slight lean above, small because a wishlist is long and its games are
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
