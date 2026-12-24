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
| hostile, fled, captive | Nothing: the clue waits with someone who will not or cannot talk |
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

- Over half of the turning point's clues (1,767 of 3,204) lie at its own place, so they point nowhere.
- In 19 of the 34 long stories no page ever names the place. The party came there in 7.
- The zero is a floor: bots seldom kill or anger the plot's people. Ryan may.

## 3. The design

**The rule, checked by code after each page: an act's turning point has three clues, found or live.** *Live*: the holder is
in the world and not lost, is not at the turning point's own place, and the words name that place.

**Lost** is only what the state proves: a person dead, hostile or tagged `fled`; a thing destroyed or gone. Somebody left
behind or a stolen thing is not lost: the party can go after them. Captive must wait until Core has a state for it. No
model is asked: the last three questions about the state failed (#336, #435, #327).

**One step fills every gap**, at the act's start and after a loss, behind the picture:

1. **Code lists the open carriers**, at most eight, each with a reason: tied to the old holder or the plan's owner (the web
   of links), or seen with them; based at the turning point's place; what the dead holder carried, or where they fell; a
   place the party knows, or one next to it. That last kind always exists, so the list is never empty.
2. **The model picks one and writes the clue.** It sees the turning point, its place, the reason, what the pages told of
   the carrier, and the old clue.
3. **Code checks**: the carrier is on the list and holds no other clue, the words name the place and do not tell the turning
   point. One retry, then code's plain words ("Tracks lead from here toward the mill"). Count those.
4. The move is one event in the page's log. The DM Screen shows it behind the spoiler toggle.

**The player never sees it.** A found clue never moves. A live one waits at its holder: no page count moves it, and it
never comes to the party. A party that looks nowhere finds nothing.

- **Goes**, for the arc's beats: a dead holder's clue turning up anywhere, the move after six pages, the clue added when idle.
- **Stays**: the reviser replaces a beat whose needed person is dead; this step then gives the new one its clues.
- **Moves**: the turning point's clues are in the notebook from the act's first page, not after most other beats.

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
most 1. Then 6 unseen openings of 15 pages, unchanged v2 against new, with one loss planted at page 5 in both.

| Mark | Bar |
|---|---|
| A page names the turning point's place | new 5 of 6, and 2 more than unchanged v2 |
| The party goes there after that (a reader judges, not Core's place) | new 4 of 6 |
| Failed turns, broken rules | 0 |
| Pages that answer the player's action (two readers) | at most 5 points below unchanged v2 |

This player never forgets, doubts or gets bored, and six stories show only a big change. Ryan playing one act is the real
test.

**GPU: about 60 minutes.** B 5, one more seen run 5, the player's check 3, C 45 (180 pages at 15 s, #336's measure). The
first step changes the arc writer's prompt, so the cassettes need the shared slot.

**Odds, my guess**: A 95%; B 65%, "could know it" is the weak mark; C 45%, since a clue on offer must still be told on the page,
and nobody has measured that for clues that name a place.

**Order**: A and B, then C. If B fails, try code's plain clues at known places: they need no model.
