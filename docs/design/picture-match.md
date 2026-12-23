# The picture matches the page (#373, #374, #375)

23 Dec 2026. Follows `picture-reading.md` (#369), causes C, D and E.

## 1. Can Gemma judge it? (written before the run)

The old judge asks only about people. New questions, each in both option orders, on the study's 146 drawn pages whose
readers' marks are in the repo (`spikes/picture-match-373/judge.fsx`, wording there; scored by `agree.fsx`):

| Readers' mark | First choice | Spare |
|---|---|---|
| `moment` | `act`: does somebody do what the page tells? | `stand`: is somebody in an act, or do they only stand? |
| `place` | `place`: are the surroundings the page's? | `inside`: inside or outside, against my label of the page |
| `light` (outdoor pages only) | `light`: this weather, this time of day? | `weather`: rain, fog, snow or clear, against the world's weather |

`sky.json` says for each frozen page whether its people are under the open sky (O), under a roof or rock (C) or either (E),
from the words alone. E pages are left out.

**Marks, fixed now.** A fault is a mark of 1 or 2 from both readers; sound is 0 from both; other pages are left out.

- A first choice is used if it agrees on at least 80% and catches at least two in three faults.
- If it fails, its spare is used at 85% and two in three (it is a second try on the same pages).
- If both fail, two blind readers judge that mark, on at most 40 pages.
- `inside` is a check of its own as well: it is used for "no open sky over a room" if it raises a false alarm on at most 10%
  of the pages whose place both readers call sound.
