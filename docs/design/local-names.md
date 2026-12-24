# A local names an ordinary place (#426)

*24 December 2026. The check is built (`Replies.withHubs`); the set and the marks are below, written before the run. Read with `people-answer.md` (#379) and `map.md` (#340).*

**What happens now.** `Replies.check` drops a spoken line that names anything the players do not know. That guards the arc, and it also stops "try the inn".

## 1. The count (offline)

| | |
|---|---|
| Pages with a spoken line, in 16 runs with #379's build | 590 of 1,077 |
| Lines dropped for a name | **1**: Orrin's "the Gull's got a roof" (The Weeping Gull, a hub), after a remark on the weather |
| Lines in those runs that ask for an inn, a smith or a bed | **1** ("is the inn any good?", three times); the lady answers, and names nothing |

So the drop is rare because nobody asked. Two limits: the one-turn runs do not record a drop, and their fixtures have no arc, so it can hardly fire there. So it is 1 of the 209 lines written in the five story runs.

How often the case is there to happen, over 3,780 saved pages of 24 December (373 stories):

| The arc made a place that the players do not know, and it is | Pages |
|---|---|
| any place | 2,014 (53%) |
| marked safe or a hub | 1,138 (30%) |
| **a hub that no unearned secret names** | **460 (12%)**; one way from the party on 394 |

The hubs are what a local would name: Saltmarsh, The Fish Market, The Blue Anchor Inn, The Driftwood Inn. "Safe" alone is too wide: it holds The Scavenger's Cache and The Silt-Dredger's Den.

## 2. What a local may name

| | May they? | Why |
|---|---|---|
| A place the arc marks as a **hub**, that no unearned secret names | **yes, new** | "Strangers come and go" there: everybody knows it. Also when an act turns there: the name does not say so |
| Any other place the arc made and the party has not found | no, as now | It may be the hiding place |
| A person or thing the arc made and nobody has told of | no, as now | Their part in the arc is the secret. A local may say "the smith", without the name |
| A new place or person ("the smithy on Tanner Row") | yes, as now | It is ordinary, since the arc does not have it. See section 4 |

**The change is in Core only:** `Replies.check` skips such hubs. No prompt, no question and no other reader of `namesHidden` changes. A story with no hub mark (older logs) plays as now.

## 3. The map

It needs nothing new. A place shows once a page names it. Tried offline on the dropped page, with Orrin's line put back: The Weeping Gull comes on the map as in sight, with its name and no
description, and "Go there" works. The short name "the Gull" is enough. What waits there stays hidden.

## 4. A place that is in no list yet

On most pages there is no hub, and "is there a smith?" gets a new place or none. The Resolver can make that place itself, and sometimes does, on the page that tells of it: Nonna Pell's Low Quay, the
ferryman's shed and the Briar Cleft (3 of 504 pages with a spoken line, where hardly anybody asked). It is then in the world and on the map like any other. Its prompt asks for this only "when the party
reaches a place", so other answers may name one that is nowhere: Rook's North Gate, which no event holds.

The run below counts how often a named place is nowhere. If it is one answer in five or more, the next step is one sentence in the reply note: a place that a person tells of is made with `CreateLocation`.
That is a prompt change, so it would get its own marks.

## 5. Marks, before any run

**The set, unseen:** 24 spots in saved stories with somebody present who can answer, picked by code from 24 stories: 12 with such a hub unknown, 12 with none. An agent that has read no code, prompt or design
writes one line for each from the page alone ("where can I sleep?", "is there a smith?", "who sells rope?"). Played on one turn, twice: 48 pages.

**One arm is enough.** The prompts are the same, so the old check is asked of the same replies, offline.

| # | Mark | Needed |
|---|---|---|
| 1 | Lines that name such a hub and nothing else unknown: kept, and the place is on the map with its name only | all; with fewer than 6 such lines, no verdict |
| 2 | Kept lines that name anything else the players do not know | 0 |
| 3 | Pages that tell what waits at the place, or whose part it plays (two blind readers) | at most 1 of 48 |
| 4 | Pages where the person says where, or says plainly that there is none (the same readers) | 80% |
| - | Answers that send the party to a place that is nowhere: a reader lists each place the person points to, by name or not, and code looks for it in the world after the page | counted, no mark (section 4) |

Each mark of the readers holds only when it holds for both.

**The set as made** (`evals/scenarios/asks/`, run with `run asks --seeds 2`): the spots by `spikes/local-names-426/spots.fsx` from the runs of 22 to 24 December (239 stories, 60 with such a hub), at most five from
one opening and two for one hub. The writer saw the page, the heroes and who is there, and was asked never to name the place hoped for. Four spots are in a fight or hard pressed, which stays in the count.
Marks 1 and 2 by `score.fsx`. "Unknown" is taken before the page's own words. The start pages lose what their plot step wrote, as in every set that plays on.

**GPU:** 48 pages of about 10 s: 8 minutes one at a time, about 5 in eval mode. I ask for **10**.
