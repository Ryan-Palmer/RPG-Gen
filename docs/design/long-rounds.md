# Round pages run long with four heroes (#521)

## 1. The comparison (written 25 December, before any run)

The five four-hero fights of `evals/scenarios/rounds-4`, seeds 1 to 3, in eval mode, side by side:

- **before:** v2 `7420d773`, the last commit before #400. Its runner cannot stop when a fight ends, so that one eval-only change is patched in. The game's code is untouched.
- **now:** v2 `e137a9f7b`. Besides #400 it holds #507 (secrets) and #524 (a dead foe's name), which add nothing to a round page's request that I can see. If the two differ, #400 is the likely cause and not a proved one.

Each arm plays one seed after another, and starts no seed after 10 minutes. If a seed is missing in one arm, it is left out of both.

**What the saved pages say of chance** (19 four-hero pages of `20261225-112135-400-check4`): one page differs from the next by about 10 words (SD), one fight's average from another's by about 7. So with 15 fights an arm, chance alone moves the difference of the averages by about 2 to 3 words.

**The unit is the fight, not the page:** pages of one fight are alike. Words are averaged for each fight played, and the arms are compared inside the same scenario by shuffling the labels (`length.fsx`, fixed seed).

| I call it | When |
|---|---|
| **a real difference in length** | now is at least 6 words longer on average, and chance gives that in fewer than 1 shuffle in 20 |
| **#400 is the cause of the fault** | a real difference, and before has at least 80% of its pages in 90 to 160 words, and at least 20 points more than now |
| **#400 is a part of it** | a real difference, but before is under 80% too |
| **not #400** | the difference is under 6 words |
| **not settled** | 6 words or more, but chance could give it |

