# Story arc, Step 0: how stories wander today

Offline baseline for `docs/design/story-arc.md` §11 step 0 (17 Dec). The arc must beat these figures; they are not a
gate. Metrics are defined in `docs/evals.md` "Threads" (`ThreadsOpened`, `ThreadsClosed`, `Callbacks`,
`LongestUnlinkedRun`); scored with `rescore`, no model, saved scorecards untouched. Each run is 3 long stories.
Callbacks are turn pages of the run's total; the longest run is the maximum over the 3 stories.

| Run | Notebook | Turn pages | Opened | Closed | Callbacks | Longest unlinked run |
|---|---|---|---|---|---|---|
| `20261212-184303-nb-long-new` | on | 88 | 29 | 11 | 6 (6.8%) | 13 |
| `20261212-182756-nb-long-head` (its pair) | off | 90 | 0 | 0 | 8 (8.9%) | 20 |
| `20261212-203346-rc-long-head` | off | 126 | 0 | 0 | 10 (7.9%) | 24 |
| `20261212-205009-rc-long-new` | off | 112 | 1 | 0 | 8 (7.1%) | 24 |
| `20261213-105811-rc2-long-head` | off | 108 | 0 | 0 | 6 (5.6%) | 24 |
| `20261213-111436-rc2-long-new` | off | 129 | 0 | 0 | 8 (6.2%) | 24 |

**Safe places.** `LongestUnlinkedRun` can skip pages by a predicate (default none), for the arc's safe-place
pages. No saved run has safe-place data, so every page counts in the figures above; they are an upper bound.

**Which arm is which.** Only `nb-long-new` ran with the notebook on (89 plot steps). Both `rc` and `rc2` pairs were
played with it off (0 plot steps in head and new); they differ in retrieval, not in the notebook, so their threads are
quests only (one quest opened, in `rc-long-new`). Their figures are the notebook-off baseline.

**Reading.**
- With the notebook on, the story opens about 10 threads per story and closes about 4 of 10: 12 of 12 secrets
  written, 6 earned; 4 scenes answered; no clock filled or stopped.
- Without it, almost nothing opens, and the longest stretch with no old thread moving is 20 to 24 turn pages, in
  stories of 25 to 48 pages. (With no threads open, that figure is the whole stretch after the first quest note.)
- The notebook cut the longest run from 20 to 13 on its own pair (head 20, new 13), the one clean A/B here.
- Callbacks are rare everywhere: 6 to 9% of turn pages, notebook on or off. The notebook did not raise them.
- No soak run exists, so the long-window figures wait for step 4.
