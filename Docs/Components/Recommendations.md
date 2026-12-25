# Recommendations

## Seeds

A seed (`SeedSetup`) is what a run goes by: groups, each with added games, a draw count, descriptors to want more of,
games to be less like and filters, plus global filters and games never drawn. Seeds are saved by name like views (`NamedSettings`), except that `Default` is fixed, so there is
always a known starting point of three groups of 5.

One list of seeds drawn across all appraisals gave one blended ranking, in which a narrow interest was outvoted by
everything else. Groups keep interests apart: each finds and ranks its own suggestions, and they take turns, so a narrow
group can be precise and several give variety.

## Flow

1. Take the appraised games, reading store information for any that lack it, since filtering by tag or type needs it,
   and the avoided, expelled and tracked games without an appraisal, where their information is known. Their tags make the taste
   profile.
2. Draw each group's games (`SeedDrawer`).
3. For each group, ask the store for the released games similar to each of its games, requiring the included tags,
   unless the same was read in the last three days. It cannot filter by type, so more are asked for when the group is
   filtered. Then search it for games with the group's most telling tags.
4. Drop appraised, dismissed, tracked and unreleased games, every group's own games, the games to be less like, and what
   does not pass the group's filters and the global ones.
5. Rank each group's candidates by its matches, their tags, likeness to its games, reviews, how common each is and a
   little chance, and spread the first so that games most like one seed do not take all of them.
6. Let the groups take turns. A game a group would list a second time gives its turn to the group's next, and a group
   that runs out drops from the turns.
7. Read pictures and descriptions only for the cards shown: four rows at first, and two more as the end of the grid is
   scrolled to.
8. Have the games described by their descriptors, and offer the order that gives once they are.
9. Look further from each group's best matches, have what that finds described, and offer the new order.

## Drawing

- Only `Favorite` and `Love` games are drawn, as a weaker appraisal pulls a group toward what the user merely accepts.
  Added games can be anything, since choosing a game by hand says more than an appraisal or a filter does.
- A drawn game must be very similar to an added game of its group, or with none added to the first game drawn
  (`GameCloseness`: a descriptor likeness of 0.25, which about one pair in ten of the games a user loves reaches, or a
  tag likeness of 0.4 where either is not described). It is one of the ten closest, and added games take turns. A group
  draws fewer rather than take a weak match.
- Groups with added games draw first, having the less to choose from. A group without takes, of a few random games to
  begin from, the one least like the other groups' games, so that the groups differ. No game is drawn twice.
- Drawn games are never shown. They exist to widen where a group's candidates come from, and showing them invited
  reading them as what the group is about.
- Nothing is remembered of earlier runs.

## Searching by tags

Steam's similar lists lean toward well known games and miss niche ones. So the three tags that best say what a group is
(`DistinctiveTags`: held by at least half of its added games, or its drawn ones where none is added, the rarer among the
games the user knows the better) are searched for two at a time, best rated first, 50 games each. A game found this way
counts as much as one listed by a `Like` game, and one already listed as similar gains nothing. An earlier attempt added
few good games, as the ranking then could not tell them apart. With descriptors and the rules below it can.

## Looking further

A group's own games reach only what Steam lists with them. Once the first games are described, the five that match each
group best by their descriptors are asked for their similar games too, and those not yet found join the group, under its
filters. Each counts for how many of the five list it, then by its reviews and tags, and the first 100 are described. A
run does this once. It is left out while nothing can be described, as games found without descriptors could not be told
apart. The order the first games give is offered without waiting for it.

On the seed benchmark it found one or two more of the 32 hidden games of its groups than the groups' own games did.

## Less like

Avoiding a game says little: it only nudges how tags lean. A game listed under a group says what is wrong with its
suggestions, so it is the difference that counts (`LessLikeness`): what the rejected game has and the group's games do
not, weighed by rarity. A candidate loses up to 70% for having all of it, several rejections compound, and a tenth is
always left. It goes by store tags when the games are found and by descriptors when they are ordered. The rejected game
itself is suggested by no group, since being offered it again by another would look broken. On screen it is taken off at
once without running again, and the new order is offered like any other.

## Choices

- The rating, review count, release date, price, discount and descriptor filters apply to the suggestions only, on this
  machine as in the lists. Drawn games are not filtered by them, since they would otherwise cut the user's taste down to
  games of one price or age. Tags and types say what kind of game is wanted, so they limit what is drawn too.
- The filters are the recommendations' own, apart from those of the lists, so that what was chosen to browse the games
  does not silently narrow what is suggested.
- Similarity is Steam's own "more like this", which supplies the candidates. Comparing tags alone was rejected: it needs
  a candidate pool and would rank worse than the store, which also knows what players of a game go on to buy and play.
  Described games can join a group from outside those lists (see the descriptors).
- A game's score is multiplied by the square of 0.3 plus its tag likeness to the two games of the group it is most like,
  rarer tags counting for more and the most alike candidate counting as 1. Steam's similar lists hold much that shares
  only a genre, and on the test sets this alone took strong matches in the top 20 from 10 to 24 of 100.
- A suggestion's similarity adds, for each game of the group that lists it, that game's weight (Favorite 4, Love 2,
  anything else 1). A quarter of that fades with its position in the list: enough to order games with the same matches,
  too little to outweigh having more of them.
- The taste profile gives each tag a signed lean: the sum over games of the verdict's distance from the average verdict,
  times the tag's share of the game, over the shares' total plus 3 (so one game says little). A verdict is Favorite +3,
  Love +2, Like +1, Dislike -1, Hate -2, avoided -0.5, expelled -1.5 (passed games are not counted), and tracked Priority +2, Tracked +1. Measuring
  from the average is what lets a user who only rates games well still show a taste: a tag of their favorites leans up
  and one of their likes leans down. A game's top five tags count, each 0.4 as much as the one before, shares summing to
  one per game. A Backburner game is a fixed +0.1 lean outside the average, since a wishlist is long and would drag it
  down and make its tags look disliked. A game's lean is its tags' leans weighted by share; four times that, clamped to
  0..1, raises its score by up to half as its affinity, and the same below zero as its aversion lowers it by up to 40% of
  how far it exceeds the affinity. This replaced comparing a game's tags with a liked and a disliked profile as vectors:
  on the author's own appraisals, held out one at a time, it ranked a liked game above a disliked one 67% of the time
  against 62%, and rank-correlated with the verdict at 0.33 against 0.19, and it held across a wide range of settings.
  Steam's weight for each tag, and more than five tags, were tried the same way on 292 appraisals and left out: shares
  taken from the weights ranked a liked game above a disliked one 64% of the time against 67%, and 8 to 20 tags managed
  65 to 66%, ranking liked games above dismissed ones worse the more there were (56% at 20 against 62%). No mix of the two
  was better by more than chance would explain.
- The tags named to the AI when it makes a descriptor tree are the most leaning of those in two or more games, as one
  game's tag is noise. The cosine comparison of tag vectors survives only as the likeness of two games.
- A game Steam marks as for adults only keeps 30% of its score in a group none of whose games is one, unless the group
  asks for such games by its filters or by a sexual descriptor it wants more of. Only the store's mark is used here, as
  mild sexual descriptors are found on many games that are nothing of the kind.
- Games Steam lists as similar to many games are often just well known. Once eight lists have been kept, a game in all of
  them loses 40% of its score, in proportion to how many it is in. The lists counted are those not narrowed by tags,
  across the account's recent runs.
- Reviews are weighed by their number: a game's percentage is first drawn toward 75% as if it had 20 more reviews. Below
  70% the score is then multiplied by the square of the percentage over 70, so that it eases in just under the line and
  bites hard far below it. Above 70% it is multiplied by up to 1.2, in a straight line to 100%. The bonus was up to 1.6,
  which let a well loved mainstream game pass a much closer match with modest reviews, as niche games often have. The
  point is games like the user's, not the best known. Few reviews hardly move the percentage, and none leave it at 75%, which is neutral.
- A game rated below 40% (its percentage as it is) also falls exponentially, by a further factor of e for each ten
  points, so that a game players reject is all but gone however well it matches. A single review brings none of that
  fall, and each one after an equal share more of it, up to all of it at 10, where Steam starts to name a rating: one bad
  review cannot bury a game, and there is no number of reviews at which it suddenly drops.
- Each score then moves by up to 10% either way by chance: close games change places between runs, while clearly better
  matches stay ahead.
- The ranking is then spread: each game is placed where its score is highest after 5% is taken off for each time its
  closest seed led one of the last 12 games, beyond a fair share of them. Only games among the next 40 are compared, so a
  clearly better match is never held back for long.
- Owned games can be suggested, being no less worth recommending for it; appraised, dismissed and tracked ones never are,
  since the user has already said what they think of them or means to play them. Tracking and disliking still count in the
  taste profile.

## Storage

The similar games of a seed are kept in the account's database for three days, by seed, country, how many were asked for
and the tags the store was asked to narrow by, and the results of a search by tags in the same way. A copy that cannot be read is as good as none. The number of keeps of each
game across the lists not narrowed by tags is what makes a game common.

## Failures

A game whose similar games cannot be read, and a search by tags that fails, are skipped with a warning. After three
failures in a row the rest are not asked, so that a blocked or unreachable store is not hammered. The search fails only if nothing was read.
