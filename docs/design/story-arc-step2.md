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
