# Clues that heal themselves (#486)

24 December 2026, on v2 `303ad7d7`. Paper and counts only: nothing is built, no model was asked.

**Healing is right, but it is the smaller half. No clue in the saved stories lost a good holder. The way to the act's end
was missing from the start: of 34 long stories, 2 had one clue that names the place, and none had three. So lay three
real clues first, then heal them with the same code.**

## 1. What happens to a clue today

A beat has three clues ("routes"). Each is held by a person, a place or a thing, or can turn up anywhere.

| The holder is | Today |
|---|---|
| dead, destroyed | The clue can turn up anywhere, in its old words. The reviser is asked only if the beat itself needs that person |
| hostile | Nothing: it is still offered when they are with the party, as if they would talk |
| fled, captive | Nothing: it waits with them |
| left behind | It waits there. After six pages with no clue in reach, all move to "anywhere" |
| a thing taken from the party | The clue goes with the thing |
| never made | Made only when the story leans toward its beat; the turning point's come last |

After 8 idle pages the reviser may add a clue. It gave 121 of 194 to a holder who was not in the world.

## 2. The counts

`spikes/clues-486/count.fsx`, full output beside it. Bots played these stories. "Where" is Core's place, often wrong (#435).

| | 64 long stories (20+ turn pages) | 1,085 stories (6+) |
|---|---|---|
| Pages where the turning point's clues are in the notebook | 7.8% | 1.4% |
| Pages where one is on offer | 2.7% | 0.6% |
| Act 1's turning point, as first written, is not where the story starts | 34 | 614 |
| ... no findable clue lies somewhere else | 16 | 231 |
| ... no findable clue elsewhere names the place | **32** | **598** |
| Clues whose good holder was lost in play | **0** | **0** |
| Beats lost because their person died or their thing broke | 5 | 15 |

- Over half of the turning point's clues lie at its own place, so they point nowhere (53% where the beat itself says its
  place, which is 811 of 1,071; for the rest the count takes the place from a clue's holder).
- "Names" is a match on the full name, so it counts too few. I read 31 of the others: 5 clearly point to the place, 3 may.
  Three are still out of reach: only 56 of the 614 have three findable clues elsewhere, whatever they say.
- In 19 of the 34 long stories no page ever names the place. The party came there in 7.
- The zero is a floor: only 942 clues ever had a person or a thing to lose, and bots seldom kill or anger. Ryan may.

## 3. The design

**The rule, checked by code after each page: an act's turning point has three clues, found or live.** *Live*: the holder is
in the world and not lost, does not stand at the turning point's own place, and the words send a reader there. No clue is
needed while the party stands there already.

**Lost** is only what the state proves: a person dead, hostile or tagged `fled`; a thing destroyed or gone. That hostile
counts is my choice: they could be made to talk, but the party should not need to. Somebody left behind or a stolen thing is not lost: the party can go after them. Captive must wait until Core has a state for it. No
model is asked: the last three questions about the state failed (#336, #435, #327).

**One step fills every gap**, at the act's start and after a loss, behind the picture:

1. **Code lists the open carriers**, at most eight, each with a reason: tied to the old holder or the plan's owner (the web
   of links), or seen with them; someone who has been at the turning point's place and is elsewhere now; what the dead holder carried, or where they fell; a
   place the party knows, or one next to it. That last kind always exists, so the list is never empty.
2. **The model picks one and writes the clue.** It sees the turning point, its place, the reason, what the pages told of
   the carrier, and the old clue.
3. **Code checks**: the carrier is on the list and holds no other clue, the words name the place and do not tell the turning
   point. Naming is not enough (section 5), so one closed question follows: "Which of these places does this send you
   to?", four places, the clue alone. A wrong answer is a refusal. One retry, then code's plain words ("Tracks lead from here toward the mill"). Count those.
4. The move is one event in the page's log. The DM Screen shows it behind the spoiler toggle.

**The player never sees it.** A found clue never moves. A live one waits at its holder: no page count moves it, and it
never comes to the party. A party that looks nowhere finds nothing.

- **Goes**, for the arc's beats: a dead holder's clue turning up anywhere, the move after six pages, the clue added when idle.
- **Stays**: the reviser replaces a beat whose needed person is dead; this step then gives the new one its clues.
- **Moves**: the turning point's clues are in the notebook from the act's first page, not after most other beats, in a place
  of their own (it holds two open secrets, and the plotter needs one).
- **Early finds**: two found clues open a beat today, and the push brings an opened beat to the party 4 pages later. The
  turning point must still wait until the other beats let it, or two early finds would pull it to the party. **The pushes
  stay until the turn can start at its place (#339)**; until then it can still come to a party that did not go.

## 4. How it fits the others

- **#337, what the party believes.** Its branch holds the turning point's clues back while a belief stands. That must give
  way: a clue that names the true place is what should turn a mistaken belief. The lead at the wrong place stays as the
  last resort. As an ordinary clue lying there, it would no longer need #336 (not tried).
- **How the turning point starts** (session 7b1623e6). Clues say *where*. They should not also be the key: a party that
  walks in without them has arrived.
- **A gap outside this ticket**: 454 of 1,068 first acts turn where the story starts. They need no clue, and have no journey.

## 5. The test

**A. By code.** A loss planted in every saved story (killed, angered, fled, destroyed): the rule holds after the step, no
found clue moves, the list is never empty, and stories with no loss fold as now.

**B. The clue alone.** Planted losses on saved pages: 8 seen, for the wording; 16 unseen, frozen first, twice each.

A free pilot says the last mark is the hard one. #337's seen run wrote six leads of this kind (lies here, points there). All six
name the place; by my reading 3 fail: one points the wrong way, one lies at the place itself, one lies at a third place.

| Mark, 32 unseen clues, two readers | Bar |
|---|---|
| Kept with at most one retry | 30 |
| True to what was told | 30 |
| This carrier could know or hold it | 28 |
| The clue alone tells a reader where to go | 30 |

**C. A player who looks for clues.** Our bots follow the latest page. This one keeps a list of leads: after each page one
call copies out, in the page's words, each place, person or thing it points to, and code drops any that are not on the page.
Code picks the oldest untried lead; the bot writes the line that goes there or asks. Two tries, then the next. It sees only
the pages and the journal. Checked first on 20 saved pages, half with a planted clue: it takes up 9 of 10 and invents at
most 1. Then 6 unseen openings of 15 pages, unchanged v2 twice (the noise) and new once, one loss planted at page 5 in each.

| Mark | Bar |
|---|---|
| A page names the turning point's place | new 5 of 6, and 2 more than the better v2 run |
| The party goes there after that (a reader judges, not Core's place) | new 4 of 6 |
| Failed turns, broken rules | 0 |
| Pages that answer the player's action (two readers) | below the worse v2 run by no more than the gap between the two, or 5 points |

This player never forgets, doubts or gets bored, and six stories show only a big change. Ryan playing one act is the real
test.

**GPU: about 80 minutes.** B 5, one more seen run 5, the player's check 3, C 68 (270 pages at 15 s, #336's measure). The
first step changes the arc writer's prompt, so the cassettes need the shared slot.

**Odds, my guess**: A 95%; B 50%, for the pilot's reason; C 40%, since a clue on offer must still be told on the page,
and nobody has measured that for clues that name a place.

**Order**: A and B, then C. If B fails, try code's plain clues at known places: they need no model.
