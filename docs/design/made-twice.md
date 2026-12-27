# A creature seen again is made a second time (#425)

Status: parked, 24 December: not built, because it would catch 4 of 15 cases in 9,334 pages and misses the case #425 was filed
for. Reopen it if doubles that are fought become more common, or one is seen in play. Counts: `spikes/made-twice-425/pairs.fsx`, offline, over every saved run.

## The fault

A shape waits in the dark. Two pages on it steps into the light, and the answer makes it anew, under the same name and in
the same place. The world now holds two: `shadow-skulker` and `shadow-skulker-2`.

## How often

A page that a replay copied counts once.

| | All runs | Since 20 December |
|---|---|---|
| Turn pages | 39,164 | 9,334 |
| New characters | 3,334 | 419 |
| With the name of one who is alive, in the same place or made up to 3 pages before | 263 | 15 |
| Of these, a later fight had both as foes | 16 | 5 |

It is now rare. Some of the 263 are real second ones (answers that make several at once, "a second
skeleton"). Under another name it also happens, but I found only four likely cases since 20 December, by reading: a figure
that became a rusted suit of armour, one that became a courier, and two pairs with exactly the same look.

## The harm

- **Two foes for one.** The 5 recent ones that were fought are in 4 stories, all of the stand-off runs (#286: 1,872 pages,
  chosen because a foe threatens). The other 7,462 pages have 10 doubles and no such fight. The rusted armour, under another
  name, is one more fight, in a dev run. I did not measure how much harder the fights were, or whether anybody fell because
  of it.
- **The new one comes without its things.** The answer can only use the plain id, which is the first one's. In 107 of the
  263 it asked for other changes to that id, mostly weapons. They go to the first; the new one gets none of them.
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

I read all 80 of the fourth line (`spikes/made-twice-425/labels.tsv`; one reader, not blind). Of the 68 left, 63 are plainly
or very likely one being, 5 I cannot call, and none is plainly a second one. In 39 of the 68 neither has a stat block (old
builds), so the last condition tested nothing there. In the 29 with real blocks, 28 are one being and 1 I cannot call. The
word list stops many true doubles for a stray "more" or "both". That is the safe side, so I leave it.

**What happens then.** As when the arc's own person comes (#356, `comesInstead`): the first keeps its id, hit points and
block, and takes the new attitude (unless Indifferent) and the things it lacks. It also takes the new description. The other
ops already name it. The encounter budget counts one.

**Where.** In `Decide`, after #55's refusal and `castNamesake`. #55 already refuses a *named* person made again in the same
place ("is already here") and lets kinds and roles repeat; this rule covers those, with a swap and no repair. It runs after
#406's step has settled the new one's block, and compares that block: the Resolver's own could never match a creature #406
gave a block it is not offered. So #406's question is still asked for a double. `Denials` already holds the player's words and the answer's ops, and is absent on a round page. It must also be
given the beat: 19 of the 28 that the word list stops are stopped by the beat alone.

## Left as today

- **Another block** (5 of the 73; 1 recent, which was fought). Often a vague "commoner" who proves to be a bandit or a wolf.
  To keep one being there, its block must change, and no event does that yet.
- **Another place** (66 in all, 1 of them fought; 6 recent, none fought). Often a named person who walks into view, but also a guard
  in another building.
- **Another name.** This is the rusted armour, the case that #425 was filed for: the rule does not catch it. Here code cannot tell, and a closed question would be needed. Since 20 December a vague figure followed
  by another name, or an exactly equal look, gives 13 pairs. By my reading 4 are one being, about 7 are not and the rest are
  unclear. That is too little to tune or test a question on. I advise against one now.

## Marks, set before the code

1. Over the saved runs, the rule in Core picks the same 68, or each difference is explained.
2. Unseen pages: read every pick in the played stories (`stories/`, 28 folders, not looked at yet; the counter needs a loader
   for them; only counts are published) and in eval runs made after today, up to the first 20 picks. **None is plainly a
   real newcomer**: one such case takes the rule out again. At the recent rate (4 in 9,334 pages) this fills slowly, and
   `stories/` alone may hold none, which would prove nothing.
3. Answers it does not pick give the same events as before, and both cassettes replay.
4. Tests: a creature with a block of #406, a second one named in the beat, two made at once, a bare kind, a dead first, another block, another place, a round
   page.

No prompt changes, so no GPU is needed for any of these.

## What this does not show

The conditions were chosen on the same runs they are counted on. Most of those are from builds before 13 December, many
without stat blocks. On recent runs the rule would have caught 4 of the 15, with 3 of the 5 fights.

## Counted again at midday, 24 December

The same counter over the runs started since 07:00 that day: 3,160 turn pages, 88 new characters, **1** with the name of someone alive, made on
the page before in another place and never fought. The rule would have caught none. All 34 pairs of a new character with somebody already there were read, by one
reader from the beat and both looks: none is plainly one being under two names. This is weak evidence that the fault is gone: at the
earlier rate (15 of 419) about 3 were to be expected, and none of these runs is a stand-off run (#286), where all 5 fought doubles by name were. It gives
no reason to reopen, so #425 stays parked.

## Since 22 December, and which step (24 December, evening)

Offline, the same counter, runs started from 22 December to 21:20 on the 24th. Pages that a replay copied are left out by hand where the counter took them for new.

| | |
|---|---|
| Different turn pages | 10,299 |
| New characters | 423 |
| With the name of someone alive (same place, or made up to 3 pages before) | 12 |
| Of these, in the same place | 8 |
| Fought beside the first one | 5, all in #286's stand-offs of 22 December |
| The parked rule would have caught | 4 of the 12, 3 of the 5 fought |

- **The Resolver makes the second one.** It asks for a new character with a name it has used, and `Decide` lets it through, because #55 refuses only a named person and #356 looks only at the arc's cast.
  In all 8 in the same place, the first one stood with the party before the page, alive and not hidden, so nothing kept it from the answer. In the other 4 it was in another place.
- **One of the 8 is a real second one** ("a second skeleton is closing in"). The rule's word list lets it stay.
- **Since midday on the 24th:** one double by name, a gondolier in another place, not fought. #317's two stand-off runs were still going: none in their first 382 pages. No fought double has been made since 22 December.
- **Another name:** since midday, the counter found 4 pairs whose first one was rewritten on the same page (some copied by replays). I read them: none is one being made twice.

**Advice: leave it parked.** The rule needs no GPU time, and its marks above still stand. But it would act about 4 times in 10,000 pages, and not on the case the ticket was filed for.

## 27 December

Counted again on every run since 24 December, with blind readers: 16 doubles (1 now cured by #537) and 18 real others in 8,806 pages. Still parked: `known-already.md`.
