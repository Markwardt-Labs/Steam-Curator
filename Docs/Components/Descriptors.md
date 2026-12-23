# Descriptors

Store tags are too general to tell what a game is after: extreme gore and unease are both `Psychological Horror`.
Descriptors are much finer, factual things a game contains, listed in what is called the tree, which an AI makes from
the user's games and checks other games against. They are used on top of the tags, never instead of them.

## Parts

- `DescriptorTree` - the descriptors, as a flat list. A number is never given to a second descriptor, and a redefined
  one gets a new revision, so what was found under the old meaning is told apart.
- `DescriptorService` - the queue, the jobs, the tree with its history and what is known of each game. It is used from
  the UI thread only.
- `DescriberAi` - the four things asked of the AI: describe games, add what the games added to a group share, revise the tree, and
  read a note.
- `DossierReader` - what a game is described from: the store's description and mature content note, its tags, and the
  most helpful reviews of each kind that say enough, kept for 90 days.
- `DescriptorRanker`, `DescriptorSuggestions` and `DescriptorMeasure` - the order of recommendations, and how alike two
  games are.
- `NotePreference` - how much the user likes or dislikes each descriptor: what their notes say, or the score they set
  by hand. The ranker goes by it, and the `Taste` screen and the descriptor filters show it on a scale of -100 to 100,
  so what is shown is what ranks.

## The AI

It runs through the Claude or Codex command line tool and the user's own subscription, at balanced capability and
medium effort, with no tools allowed. API key variables are cleared from the app's environment, so a tool never bills
a key instead. Every request is a new conversation in one workspace folder and is deleted afterwards.

Every game is described, adult ones included. No sexual descriptor is assigned to, or made from, sexual content
involving characters who are or appear to be under 18. A game the AI will not answer about gets no descriptors and
stays in every list. A refused batch is asked again a game at a time to find which one it was.

## Queue

Games wait in a queue saved with the account: those of the current results first, then an opened one, then the
library, then anything shown. Nothing runs until `Allow Describing` is on, and turning it off lets running requests
finish. Reaching the subscription's limit pauses until it resets, and any other failure for a few minutes.

Ten games are asked about per request, four requests at a time, except that notes are read first and alone. The
requests read their games' reviews through one limit, so Steam is asked about no more than eight games at once. A game is
described once; it is only checked again when it is part of new results, or when the user redescribes, and then only
for descriptors that are new or redefined. "Not checked" is stored apart from "does not have it".

A note is saved as it is written but not read while its box is open, so that the AI is not asked about half a sentence.
One written back to what it was keeps what had been made of it.

Judgments (how well a game does something) come only from the user's notes or requests, take several reviews to rate,
are only asked of games the user is looking at, and stay `Unknown` when nothing read says either way. They never
match a seed, which is about content.

## Notes come first

What the user wrote of what they liked and disliked is the closest thing to their taste there is, as verdicts and tags
only say which games were wanted and not why. So it outweighs them wherever descriptors are made or games ordered by
them.

- Making and growing the tree, the AI is told to start from the notes, give every thing they name a descriptor as
  specific as the user was, and go by them where they disagree with the trends. It is told which descriptors the notes
  speak of, so that it keeps them. A suggestion from trends to remove one is dropped, as a prompt alone does not ensure
  it; a request or a hand edit may still remove it.
- How much a thing said matters goes by the verdict on its game: what was liked counts for more the higher the game
  was appraised, and what was disliked the lower. A game without an appraisal counts as a `Like` or, for dislikes, the
  same.
- What several games say is common to the user's taste, so it counts for more the more say it. That only adds up where
  it is one descriptor, so the AI is told to say a thing once however it was worded, and to read a note into a
  descriptor the tree already has wherever it means the same. A new one is added only where the tree's are broader or
  mean something else. Notes are read one at a time, so that each sees what the ones before it added.
- In the order, they raise and lower games, and tell games apart more (see below).

## The tree

Only the user makes it: nothing is described, and added games bring nothing, until a tree exists. That way the first
tree can take what the user asks for and is seen before it spends anything on games.

A first tree is made from the notes and from trends: the store tags the user's verdicts lean toward and away from, with
how many wanted and unwanted games have each, every appraised, tracked and dismissed game. Each kind of verdict is
capped on its own, so that none crowds out another. After that the AI is asked one of two different things. From the
trends, it may add, merge and remove. From a request, it changes only what was asked, with the games there to explain
what is meant. It also grows by what the games added to a group share.

A locked descriptor is not changed by the AI: it is told which are locked, and whatever it suggests for one all the
same is dropped, merging another into it included. Locks are kept apart from the trees, so that undoing unlocks nothing.

A score set by hand replaces what the notes say of a descriptor rather than adding to it, which would keep moving as
notes are written and be hard to foresee. It is chosen in tens. Like a lock it is kept apart from the trees, so that
undoing loses nothing. A suggestion from the trends may not remove a descriptor that has one, the AI is told the scores
there, and a merge carries a score to the descriptor that stays unless that has its own. A request and hand edits may
still remove it.

Proposed changes are shown on the tree itself before they are made, and hand edits go through the same kinds of change.
A merge carries what games had to the descriptor that stays. Up to 20 earlier trees are kept to undo to, and a reset is
one more change, so it can be undone. Numbers are never given out again, so ratings made under an older tree stay
right when it comes back. A note that shares no descriptor with a tree that replaced the old one is read again.

## Order of recommendations

The usual results show at once. Once their games are described, `Update Order` offers the new order. Each seed group is
ordered on its own and the groups then take turns. A described game only changes places with other described games while
some are still to be described; once none are, undescribed games go below described ones.

A group is judged by the games added to it, or with none added by those drawn. Drawn games vary, and counted beside an
added game they outvoted it: on one test set of three added horror games with adult content, not one of the first 30
suggestions had any sexual content until only the added games were counted, and 18 did after.

Any described game that passes the group's filters can join it, when it scores at least as well as the middle one of the
group's suggestions. A score multiplies:

- Match: mostly the share of what the group's games have that the game has, each descriptor weighed by how rare it is and
  by the cube of the share of games having it, plus the likeness to the two it is closest to, the whole squared. What a
  game's own note liked of it counts as had in full and what it disliked is not sought, unless the descriptor's score is
  set by hand, and one scored below zero is never sought.
- Required: what nearly every one of two or more games strongly has. A game with little of it keeps a fraction of its
  score, less with three games than with two, which may share things by chance. Rarity is squared here, so that
  generalities the games happen to share count for little beside what sets them apart.
- What the order was without descriptors, and store tag likeness to the group's games, which together only nudge it, as
  descriptors say far more exactly what a game is.
- Overall taste, from what the notes say of what the game has and how the appraised games most like it were enjoyed,
  at most half again either way. Unlimited it let liked things unrelated to a group swamp what the group was after.
- Descriptors set by hand, up to four times each and twenty in all.
- The reviews.
- What the group wants more of: two and a half times for each such descriptor a game has in full, up to six in all. A
  game without one loses nothing, which is what sets this apart from a filter.
- What the group is to be less like: up to 70% for each listed game, by how much the candidate has of what sets that game
  apart from the group's own.
- What is major and new: a game loses up to 30% for the share of its `Core` content, weighed by rarity, that none of the
  judged games has at all. A game Steam marks as for adults only keeps 15% where no judged game is one, and one built on
  sexual content keeps half where no judged game has any. Extra descriptors otherwise cost next to nothing, which let
  adult games into groups of family games.

## How it was chosen

The groups' weights were set on the author's library against sets of added games, adult and not, by looking at what each
brought to the top, and were not measured as strictly as what follows. A match by descriptors ranks above one by tags
because on five sets of seeds, with every candidate scored by an AI that saw no descriptors, strong matches in the top 20
went from 24 of 100 by tag likeness to 32 by descriptors, and 38 with both. Describing the first 300 candidates found
clearly more strong matches than the first 120. A further 100 of the games found by searching for tags are described,
which would otherwise be too far down to be.

On 292 appraisals held out one at a time, adding the likeness by descriptors to the taste learned from tags ranked a
`Love` or `Favorite` above a `Like` 72% of the time against 68%. A preference per descriptor, as tags have, did worse
than tags and is not used.
