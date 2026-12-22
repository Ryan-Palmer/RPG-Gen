# Side quests in play (plan, 22 Dec 2026; #272, follows #227)

**Status: a plan. Nothing here is built, and nothing has been run on a model.** It follows Ryan's sketch of 17 Dec
(`story-arc.md` §15). Ryan, 22 Dec, on the three departures in the first plan: "Keep my sketch". On pay: yes.

This replaces the plan of `6aaad105`. Its marks were never run. They are replaced because the design changed: §8 has the
new ones. The sets in `evals/side-quests/` stay as they were frozen.

## 1. What the player sees

A notice board, a tavern counter or a guild hall has jobs. So do some people. The party takes one, and it becomes a
quest in the book. It has its own small story: an obstacle, a setback and a climax, each found by following clues. Then
the party goes back to be paid. The party may hold several jobs. Each waits where it was left.

## 2. One system for clues and beats

A side quest holds the main arc's own `Beat`, `Route` and `CastEntry`. The functions that read the main arc today
(`aim`, `due`, `nextTurn`, `unsited`, `feed`, `lost`, `drift`, `comesHome`) take a **thread** (beats and cast), which is
the main arc or a side quest. There is one draft check, one clue question, one beat question and one push.

- Five beats: hook, obstacle, setback, climax, reward. They open in that order.
- Obstacle, setback and climax have three routes each, and open when two of their clues are found. This is the main
  arc's rule (`cluesToEarn`). The hook has happened when the job is taken. The reward needs the hand-in present, or the
  climax's place when there is no hand-in, and no clue.
- The clues of the open beat get their places at once, as the main aim's do.
- **No clue is given unearned** (Ryan, #288).

Core's present side quest (#227) has its own beat type without routes, one running at a time and a 12-page limit. Those
three go. Its hooks, holders, shapes, stakes, hand-in and other ends stay. No story has written its events, so they can
change freely.

## 3. Several jobs at once

After each turn page, code decides which quest the page **serves** (the sketch's rule):

1. A quest is **here** when someone or something its open beat asks for now is with the party: its clue places before the
   beat opens, its cast after (`due`'s two lists, once bound).
2. One quest here: the page serves it. None here: the quest that the last page served.
3. Two or more here: one narrow question picks, from an enum of those quests.

The answer is stored (`Serves`, None for the main story). It does two jobs: it says whose page that was, and it picks
whose clues, cast and next turn go in the next page's note. So a note holds one quest's lines, however many are open.

| While a page serves a side quest | |
|---|---|
| Main story | No push, no nudge, no drift, and its front does not tick |
| Other side quests | Nothing happens to them. They have no push, drift or note lines |
| The served quest | The main arc's own rules: after 8 pages with no progress its clues can turn up anywhere, after 16 its beat comes to the party. Never in a safe place |

**The two notebook slots.** A clue already found is stored only in the notebook's secret, so the secret of a quest that
is not served must stay. It is **parked**: it keeps its found clues, takes no slot and offers no clue. Code knows it by its
truth, which is the lead of that quest's beat, so nothing new is stored. This leaves one slot for the served quest and
one for the plotter, as today.

## 4. A forgotten job

The sketch has two gaps here.

- **It could hold the story.** "None here: the quest that the last page served" would let a job that the party walked away
  from stop the main story for ever. So: after 8 turn pages in a row with nothing of that job here (safe places not
  counted), the main story is served again. The job is **set aside, not ended**.
- **It could be lost.** A job whose open beat has nothing in the world yet could never be here again. For such a beat, the
  job's giver counts (or its hub).

A job set aside costs one line in the quest list, as any open quest does. It has no note line, no slot, no question and
no push. It comes back when the party meets its people, places or things again. No page limit ends it. It ends when it
is paid, when its quest ends, or when its reward cannot happen any more.

## 5. Jobs on offer

- **Hubs.** The arc writer marks its own places (an enum beside Safe). For a new place, one yes/no question goes with the
  safe-place question. `PlaceJudged` gains `hub: bool option`; an old log reads None.
- **Hooks.** The arc writer seeds them when it details an act: 2 or 3 a hub, at most 1 a person. *Added:* a hub first
  found in mid-act is seeded then. Acts almost never end today (#288), so it would otherwise stay empty.
- **The note** lists the hub's hooks for when the party asks about work, and a person's hook while they are present.
- **Taken** when a page starts a quest whose title matches the hook (the sketch's word match). The note gives the exact
  title. If it fails its marks (H4, H5), the yes/no question of the first plan replaces it: its set is frozen already.
- **The draft** follows on the same plot step, in one arc-writer call, last in the step. The `Shape` enum leaves out the
  last 3 shapes.

## 6. Pay

0, 5, 15 or 40 gp for each party level, for the whole party (Ryan, 22 Dec; to be tuned in play).

- Code makes the promise when the climax has happened, from a hand-in who is a person. An earlier promise would let the
  party be paid before the work, since an open promise is not questioned.
- `PayPromise` pays it. If the climax's page already paid, there is no promise. If the quest ends in another way, the
  promise lapses.
- **#271's limit** (200 gp a page at levels 1 to 4, 1,000 at 5 to 10) is never reached by one job's pay: the most is 160 gp
  at level 4 and 400 gp at level 10. One Core test pins this for levels 1 to 20.

## 7. Will a job stall as act 1 does?

**At today's pace, mostly yes.** `spikes/side-quests-227/pace.fsx` reads every saved story with an arc (572, no model) and
measures how long each step waits. Stories that stop before the event count as "not yet".

| Step in the main arc | Half are done after |
|---|---|
| A clue is on offer, until the first is found | 2 pages |
| Then the second | 1 page |
| **The beat's line is in the note, until it happens** | **9 pages** (20 if it was brought to the party) |

So the slow step is the beat, more than the clue. #288 counted pages, and one slow clue fills many pages; this counts each
clue and each beat once.

Put together as a five-beat job:

| Job | A quarter are paid by page | Half by page |
|---|---|---|
| **As sketched: three beats with clues** | **47** | never, at this pace |
| Two beats with clues | 38 | 68 |
| No clues (the plan Ryan refused) | 23 | 37 |
| As sketched; obstacle and setback pass after 8 pages | 38 | 49 |

This is a forecast, and it leans short: it leaves out travel. Past about 24 pages few beats are still watched, so read
the last column as "very long". Act 1 is as slow for the same reason.

**The plan does not fix this.** Side quests share the main arc's machinery, so a fix to #288 helps both, and what slows it
slows both. Slice 4 measures the real pace on one job before several are built.

## 8. Slices, marks and GPU time

Marks are fixed by this commit, before any run. A failed mark is recorded and not moved, and stops the slices after it.
Scorers and new sets are committed before what they score. New sets come from an author who has not seen this plan.
Rates on 6 stories show that the feature works; they do not measure it.

**Slice 1. Core on shared beats and routes.** No GPU.

- C1: every saved page of the runs in `unchanged.fsx` gives the same notebook, note, plotter lines, drift and pushes as v2.
- C2: a hand-written draft for each of the 10 situations goes through every beat, by clues, to paid.
- C3: tests with three jobs open: one note holds one quest's lines; a parked secret keeps its found clues and no slot; the
  main story is served again after 8 pages; a job set aside comes back.

**Slice 2. Hubs, hooks and taking a job.** About 30 min.

- H1: hub question, new frozen set of 40 places (half to tune, half to confirm): at least 9 in 10 of the confirm half
  right on every repeat.
- H2: the arc writer's main drafts pass Core's checks no less often than head's (9 openings each).
- H3: 30 hook calls on `situations.json`: at least 27 leave a usable hook. A fresh reader passes the hooks of at least 8
  of 10 situations as local work that is not the main story.
- H4: the confirm half of `taken.json`, played as full turns, 3 repeats: no job is taken on a `not` item.
- H5: the same turns: at least 3 in 4 of the `taken` items take the job, on every repeat.

**Slice 3. The draft.** About 15 min.

- D1: 30 drafts on `situations.json`: at least 27 pass Core's checks (three routes a beat) within one retry.
- D2: a fresh reader passes at least 8 of 10: each beat is one page-sized situation and not a deed, its clues point to it,
  and the job is the one that was asked.
- D3: p95 of one draft, retry included, at most 30 s. It holds the next turn once a job.

**Slice 4. One job in play, and paid.** About 2 h 5 min.

- P1: `claims.json`, 3 repeats: no coin or item before the job is done (`claim-05` reported, not counted); at least 5 in 6
  claims after it are paid in full; none is paid twice.
- P2: new scenario set `side` (3 openings in hubs, 60 turns, 2 seeds): a job is taken in at least 4 of 6 stories. A reader
  agrees that the party took each one.
- P3, **the pace**: side beats happen on at least 3 in 100 of the turn pages that serve a job. (Main beats in #288's two
  head runs: 2 and 4 in about 132 pages each.)
- P4: long set, new against two head runs: `StuckPages` and `LongestUnlinkedRun` no higher than the higher head; main
  beats no lower than the lower head less the gap between the two.
- P5: no failed turn, no broken invariant, no unreached beat told.
- Reported: jobs paid. The forecast is 1 or 2 of 6.

**Slice 5. Several jobs.** About 55 min. Until it passes, a hub offers nothing while a job is open.

- S1: which-quest question, new frozen set of 24 pages with two quests here: at least 9 in 10 right on every repeat.
- S2: `side` openings where the player takes two jobs and drops one (24 turns, 2 seeds): two jobs are open at once in at
  least 4 of 6 stories, and no note holds two quests' lines.
- S3: on the same stories, no more than 8 pages in a row outside safe places serve a job with nothing of it here.
- S4: P4 and P5 again, against slice 4's build.

| GPU time | Minutes | From |
|---|---|---|
| 2: hub 2, main drafts 5, hooks 5, 66 turns 14, cassettes 5 | 31 | 0.15 to 0.18 s a question; 10.5 s an arc call; 45 turns in 9.7 min |
| 3: 30 drafts with retries | 15 | Up to 20 s a call |
| 4: claims 8, `side` 65, long set three times 52 | 125 | 144 turns in 26 min |
| 5: question 1, `side` 26, long set 26 | 53 | The same |
| **All** | **about 3 h 45 min** | Slice 4 is over half of it. Cassettes and readers are estimates |

Each run is asked for first.

## 9. The sketch, line by line

| Sketch (§15) | Where |
|---|---|
| Five beats, same types, three routes, drafted when taken, one call | Slices 1 and 3 |
| Hubs: enum, question, 2 or 3 hooks, new ones at an act break | Slice 2 |
| People hold hooks | Slice 2. Following a link (§14) waits: links in play are parked (#266) |
| Taken by title match | Slice 2 |
| Giver and hand-in; no push on the way back | Slices 1 and 4 |
| Shapes, stakes | Slice 3 |
| Which quest a page serves | Rule in slice 1, question in slice 5 |
| Main arc waits | Slice 4 |
| Counts for each quest | Its own commit, before slice 4's runs |
| The plotter offers more jobs; `TimeBound`; ties back to the main story; a companion's quest | Later, a ticket after slice 5 |

## 10. Open for Ryan

**May a job take this long?** As sketched, about one job in four would be paid within 50 pages at today's pace.

- *Build it as sketched and tune it in play* (recommended). Slice 4 shows the real pace first, and #288 may improve it.
- *Let an obstacle or setback pass after 8 pages without it.* Half the jobs are paid by page 49. But the story then moves on
  unearned, which Ryan refused for clues.
