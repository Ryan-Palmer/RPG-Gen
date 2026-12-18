# Story arc, step 2: the smoke run (#211, 17 Dec)

`run long --seeds 1` (bell, compass, greyhollow, 24 turns each, play mode), not counted. Step 2's list (story-arc.md
§11): an arc written, an opening page from it, a cast entry bound, a beat reached, an act ended, a place judged, no turn
failure. Arc marks from `rescore` (after the metric fix below).

| Run | Arc | Opening | Bound (of due) | Beats reached | Acts ended | Places judged | Turn failures | Revisions |
|---|---|---|---|---|---|---|---|---|
| `20261217-215034-arc-smoke` | 3/3 | 3/3 | 4 of 5 | 0 | 0 | 7 | 0 | 0 (every reply unreadable) |
| `20261217-220609-arc-smoke2` | 3/3 | 3/3 | 3 of 5 | 0 | 0 | 9 | 0 | 5 |
| `20261217-221926-arc-smoke3` | 3/3 | 3/3 | 2 of 4 | **1** | **0** | 10 | 0 | 5 (2 front filled, 3 drift) |

Faults fixed, each in its own commit, between runs:
- Metric: the arc marks and safe-place stalls folded only a page's own events, so they never saw the plot step's
  (`Page.Arced`): 0 places judged and 0 bound in run 1.
- The reviser's schema left out the lists a trigger may not use, so no reply could be read; they now hold no items.
- The aim's secret was earned on its one clue on offer (others unbound); it now waits for two clues on offer.
- A need that can never be bound by name (a guild, "the smugglers") held the next turn back for ever; an unbound need
  is now offered on the same page instead.
- The push did nothing for an already opened beat, and every opened beat waited at a place the party never went:
  `BeatPushed` (the push brings the aim to the party; its line no longer waits for its cast), and the plotter is told
  where an opened beat waits.
- The push, the drift resite and the drift revision could fall on a safe page (drift skips safe pages but kept its
  count): all three now need the party outside a safe place (be517a2, after run 3; run 3 had no push and no revision
  on a safe page).

**Result:** everything on the list but an act ended. In run 3 one beat was reached (compass a2, page 10); no story
reached two node beats and its turning point within 24 turn pages. Opened beats still wait on the party reaching a
needed place (greyhollow: 13 pages with the Echoing Staircase bound and the party elsewhere); no push fired (drift
was reset by binds, clues and openings before reaching 16). Bind rate: 0 near misses in run 3 (2 in runs 1 and 2,
both a group name and a place named after it). 27 turn pages across runs 2 and 3 carried a "next turn" line (step 3's
source, about 60 wanted).

## Run 4, after the proactive node (coordinator, 17 Dec)

Diagnosis of runs 1 to 3 (offline, drift per page): drift did reach 16 in runs 1 and 2, but on beats already opened,
where the push did nothing (fixed by `BeatPushed`); in run 3 it peaked at 12, 10 and 10, reset by binds, clues and
openings and paused by fights. The cause underneath was opened beats waiting at a place the party never went. Fix
(335d917): an opened beat whose cast is away comes to the party after `openWait` (4) turn pages outside safe places
(`StoryArc.comesHome`), never on a safe page. `Pushes` now counts `BeatPushed` (1913c60).

`20261217-223309-arc-smoke4`: arcs 3/3, beats reached 2 (bell p19, greyhollow p9), opened 3, lost 1, cast bound 5 of
8 due, pushes 1, revisions 5 (front filled 3, drift 1, beat lost 1), places judged 8, 0 turn failures, no safe pages,
**acts ended 0**. Stopped by the coordinator's rule.

Where it stalls now: after the first node beat, the next aim's secret waits until two of its routes are on offer, and
its route sites (a hall, a sentry, a person) are not yet made. In compass and greyhollow it entered the notebook 6 to 8
pages after the first beat and had 0 or 1 of 3 clues found by page 24. Ending act 1 needs two node beats and the
turning point, each earned through two clues found with a page's rest between (the notebook's pace: 3 to 10 pages a
secret, dm-notebook.md), so 24 turn pages hold about two beats. This points at the beat and clue design (pace, or how a
node beat's routes are sited), not a bug. Step 3's source: 16 next-turn pages in runs 3 and 4 (about 60 wanted).

## Run 5, clues sited at once (Ryan, 17 Dec)

`20261217-225249-arc-smoke5` crashed scoring compass: the party entered a place the plot step had sited, which the
eval's worlds (a page's own events only) did not hold. Fixed (cc77c96: eval worlds fold `Evolve.pageEvents`; test).

`20261217-230319-arc-smoke5b`: arcs 3/3, 72 turn pages, 0 turn failures, beats reached 2, opened 3, pushes 2,
revisions 4 (front filled 2, drift 2), places judged 13 (3 safe), 21 turn pages in safe places, no push or revision
on a safe page, **acts ended 0**. Stopped (no act ended in the run).

How far each act got (act 1 needs two node beats, then its turning point):

| Story | First node beat | Second node | Notes |
|---|---|---|---|
| bell | opened p8, reached p13 | its secret 1 of 3 clues by p24 | |
| compass | opened p22 | none | the party stayed 20 pages in a place judged safe (no pressure there, by Ryan's rule) |
| greyhollow | opened p10, reached p16 | 0 of 3 clues by p24 | |

Siting works: every aim's secret enters the notebook with all three clues at once. The pace is now set by clue finds:
a clue on offer is found on few pages (compass: on offer pages 11 to 22, found on 22; bell's second secret: on offer
pages 15 to 24, found on 24), and clues sited on a new place are on offer only once the party goes there. Each beat
took 10 to 13 turn pages, so act 1 would take about 35. Ryan has said the act length is a placeholder until he play
tests (DECISIONS). Step 3's source: 20 next-turn pages over runs 3 to 5.

## Step 3's labelled set (frozen 18 Dec)

`evals/labelled/beats.json`: every turn page whose Resolver note held a "next turn" line (`spikes/phase7/beat_set.fsx
harvest`) in runs `arc-smoke3`, `arc-smoke4`, `arc-smoke5b`, `arc-smoke6-45` (34 pages; readers A and B agreed on all)
and `20261218-092032-arc-smoke7-45` (seed 2, 45 turns; 24 pages, readers C and D agreed on 21, the 3 they split on are
left out). 55 pages, 9 reached. Halves alternate in harvest order (tune, confirm). Frozen before any odds were read.
Seed 2 run: 0 turn failures, beats reached 5, pushes 4, no act ended in 45 pages.

## Step 3: the beat question on the frozen set (18 Dec)

`spikes/phase7/beat_set.fsx ask` (the play question, `ArcPrompts.beatQuestion`, both orders), odds in
`spikes/phase7/beat_odds_20261218.json`. Accepted = YES in both orders at the threshold.

| Threshold | Tune: reached accepted | Tune: NO accepted | Confirm: reached | Confirm: NO accepted |
|---|---|---|---|---|
| 0.5 | 5 of 6 | 5 of 22 | 3 of 3 | 7 of 24 |
| 0.7 | 5 of 6 | 4 of 22 | 3 of 3 | 5 of 24 |
| 0.8 | 4 of 6 | 4 of 22 | 3 of 3 | 5 of 24 |
| 0.9 | 4 of 6 | 2 of 22 | 3 of 3 | 2 of 24 |
| 0.95 | 3 of 6 | 2 of 22 | 2 of 3 | 0 of 24 |
| 0.99 | 3 of 6 | 1 of 22 | 2 of 3 | 0 of 24 |

The notebook's rule (0.8 unless a NO is accepted; then no threshold that accepts one) cannot be met on the tune half:
at 0.99 one NO is still accepted and half the reached pages are lost. Stopped for a decision (wording on the tune half
and a check on the confirm half, or 0.95 with its error rate). Nothing changed in the code (play still uses 0.8).

### The wording round (coordinator's decision (a), one round only, 18 Dec)

The tune half's accepted NO pages all showed part of the event, or something like it (a crate but not what was in it;
the right thing in the wrong place). New wording (`ArcPrompts.beatRule`, `beatQuestion`): an event has happened only
when the page shows all of it as written, the same thing in the same place; part of it, something like it or a sign of
it is not enough. Tune half (`beat_odds_20261218_w2_tune.json`): at 0.5 and 0.7, 4 of 6 reached and 1 of 22 NO; **at
0.8, 3 of 6 reached and 0 of 22 NO**; at 0.95, 2 of 6 and 0. Threshold 0.8 by the notebook's rule (the play threshold,
`Notebook.yes`). Confirm half, checked once (`beat_odds_20261218_w2_confirm.json`): **2 of 3 reached, 0 of 24 NO**.
The decision rule written beforehand (0 NO and at least 2 of 3) is met: the new wording is taken. The confirm half has
now been used once for selection. Recall is low and its n is small (5 of 9 over both halves): a beat the question
misses waits for a later page, or for the push.
