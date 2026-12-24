# A creature seen again is made a second time (#425)

Status: a proposal, 24 December. No code yet. Counts: `spikes/made-twice-425/pairs.fsx`, offline, over every saved run.

## The fault

A shape waits in the dark. Two pages on it steps into the light, and the answer makes it anew, under the same name and in
the same place. The world now holds two: `shadow-skulker` and `shadow-skulker-2`.

## How often

A page that a replay copied counts once.

| | All runs | Since 20 December |
|---|---|---|
| New characters | 3,334 | 472 |
| With the name of one who is alive, in the same place or made up to 3 pages before | 263 | 15 |
| Of these, a later fight had both as foes | 16 | 5 |

It is now rare: 15 in 9,334 pages. Some of the 263 are real second ones (answers that make several at once, "a second
skeleton"). Under another name it also happens, but I found only four likely cases since 20 December, by reading: a figure
that became a rusted suit of armour, one that became a courier, and two pairs with exactly the same look.

## The harm

- **Two foes for one.** All 5 recent same-name fights are in the stand-off runs (#286: 1,872 pages, chosen because a foe
  threatens). The other 7,462 pages have 10 doubles and no such fight. The rusted armour, under another name, is one more
  fight, in a dev run. I did not measure how much harder the fights were, or whether anybody fell because of it.
- **The wrong one gets the things.** The answer names the being by its plain id, which is the first one's. In 107 of the 263,
  other ops of the answer (mostly its weapons) went to the first; in none did they reach the new one.
- The first one stays in the place, usually Hostile, though the page tells of one being.

## The rule: code alone, no question

When an answer makes someone new, the one already there stays instead, if all of these hold:

| Condition, each on top of the last | New ones left | Recent | Fought both |
|---|---|---|---|
| Same name (without "The" or a number), same place, alive, not of the party, off a round page | 190 | 9 | 15 |
| The answer makes one of that name, and one was there | 145 | 8 | 14 |
| The first was made at most 3 pages before | 108 | 7 | 12 |
| No word for a second one ("second", "another", "two", "both", "more"...) in the beat or the new one's text | 80 | 7 | 11 |
| The name is not just a stat block's ("Skeleton", "Scout"): there may be many | 73 | 5 | 9 |
| Both have the same stat block | 68 | 4 | 7 |

I read all 80 of the fourth line, one reader, not blind. Of the 68 left, 64 are plainly or very likely one being, 4 I
cannot call (two shadowy figures, a cave dweller, a customs officer), and none is plainly a second one. The word list stops
many true doubles for a stray "more" or "both". That is the safe side, so I leave it.

**What happens then.** As when the arc's own person comes (#356, `comesInstead`): the first keeps its id, hit points and
block, and takes the new attitude (unless Indifferent) and the things it lacks. It also takes the new description. The other
ops already name it. The encounter budget counts one.

**Where.** In `Decide`, beside `castNamesake`, with the same test used by `Creatures` so that #406's question is not asked
for nobody. `Denials` already holds the player's words and the answer's ops, and is absent on a round page. It must also be
given the beat: 19 of the 28 that the word list stops are stopped by the beat alone.

## Left as today

- **Another block** (5 of the 73; 1 recent, which was fought). Often a vague "commoner" who proves to be a bandit or a wolf.
  To keep one being there, its block must change, and no event does that yet.
- **Another place** (66 in all, 6 recent, none of them fought). Often a named person who walks into view, but also a guard
  in another building.
- **Another name.** Here code cannot tell, and a closed question would be needed. Since 20 December a vague figure followed
  by another name, or an exactly equal look, gives 13 pairs. By my reading 4 are one being, about 7 are not and the rest are
  unclear. That is too little to tune or test a question on. I advise against one now.

## Marks, set before the code

1. Over the saved runs, the rule in Core picks the same 68, or each difference is explained.
2. The played stories in `stories/` were not looked at. Run once there and read every one it picks: **none is plainly a real
   newcomer**. One such case stops the rule. Only counts are published.
3. Answers it does not pick give the same events as before, and both cassettes replay.
4. Tests: a second one named in the beat, two made at once, a bare kind, a dead first, another block, another place, a round
   page.

No prompt changes, so no GPU is needed for any of these.

## What this does not show

The conditions were chosen on the same runs they are counted on. Most of those are from builds before 13 December, many
without stat blocks. On recent runs the rule would have caught 4 of the 15, with 3 of the 5 fights.
