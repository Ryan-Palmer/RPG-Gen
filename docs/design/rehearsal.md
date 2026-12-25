# A rehearsal of the whole book

25 December. Does today's game hold together over a whole story, before Ryan plays the full book? Sections 1 and 2 were written before any story was played.

## 1. The plan

- **Build:** v2 at `e137a9f7b`. The branch adds one player to the evals and nothing to the game. Eval mode, `--difficulty normal` (what a new book gets), notebook and chronicle on.
- **Stories:** six of 24 turns, seeds 1 and 2, written by the player-bot, which reads each page and answers it:

| Set | Player |
|---|---|
| `compass-long`, `greyhollow-long` | cooperative, as in #358's long stories |
| `bell-curious` | **new:** explores slowly, looks before leaving, asks everybody and asks further |

- **GPU:** three jobs of about 12 minutes, one for each set, in the normal queue. At most 40 minutes.
- **After each job, at once:** stories that stop or fail, heroes dead or down for good, the same page again, broken invariants (`alarm.fsx`). Anything that would spoil an evening goes to the coordinator then.
- **Reading:** #358's sheet, section 3, word for word. Two blind readers a story, batches drawn apart. **Six older stories lie among them** to show how strict these readers are: `288-head1` of 22 December, the long stories of the same worlds and seeds. No reader is told that there are two builds. Quotes are checked by code.
- **Then** each fault of weight 2 or more is opened on its page and in the log by me, and sorted: how often, which page, a known ticket or not, and whether the reading of 24 December (#481) or 23 December (#358) had it.

## 2. What six stories can say

- A fault in half of the stories, or a large change. Not more: a mark moves by 0.5 to 1 from story to story.
- `bell-curious` against the old `bell-long` changes the player and the build together, so a difference there is not the build's alone. The old stories have no difficulty level.
- **Not played here:** pictures, voices, the map's button and so journeys, the shop's Trade screen, second books, side jobs on offer (none is in play). Player and readers are models.

## 3. Added before any reader started, after four of the six stories were played

- The coordinator asked for two questions more (`spikes/rehearsal/reader.md`): from which page the story no longer gets anywhere and what
  holds it, and each danger that neither comes nor goes. They come after #358's sheet, which is unchanged, and all twelve stories get them.
- **Does the player want to leave more often here?** The heroes' place stayed the same for 24 of 25 pages or more in 4 of the first 4 stories, and
  in 4 of 12 older ones (`stuck.fsx`). The player's lines could be the reason. Two blind labellers mark every line of the six new and the
  twelve older stories (`288-head1`, `393-play-long-new`), shuffled, with no story or build shown: does the line have the whole party go to
  another place, or further on? Counted: the share of such lines, and how many of them moved the party in the log.

## 4. The map's button near by (written before any press was played)

- For a place that no road leads to, "Go there" only sends "We go to X." as an ordinary turn (`Pipeline.journeyOf`). How often does the party get there?
- **The presses:** `spikes/rehearsal/presses.json`, 24, each played once, in 24 places of different names: one for each of the first four stories (the Fish Market in
  `bell-curious` seed 1, the others drawn), and 20 drawn from older stories of 22 to 25 December. Each is one turn from the story's last page, with the button's words
  and `Toward`, and a dice seed from the press's own `Id`, so a mend can be measured on the same ones. No plot step after it.
- **Counted**, from the log and then the page: `there`; `not there, with a reason on the page` (a fight, a lost roll, a way that is shut); `lost`, no reason
  on the page, or the page tells them there and the log does not. One who stands in a third place is listed apart.
- Five GPU minutes beside the 40, agreed with the coordinator.

### The result (25 December, build e137a9f7b)

24 presses, 24 pages, none asked back and none failed. Raw pages: `spikes/rehearsal/results/presses-head.jsonl`; `presses.fsx show` prints them.

| | Presses | Which |
|---|---|---|
| There | 14 | |
| Not there, with a reason on the page | 8 | a lost roll or a fall: Fish Market (Ysolde is pinned under a crate), The Fissure, Dust-Choke Descent (and Hilde cannot act), Mist-Choked Stairs, Dark Cave Mouth, Submerged Crate; a foe in the way: Sheltered Alcove; nobody left standing: The Corpse |
| Lost | 2 | Saint Orla's Chapel Interior and The Fish Market: the page tells them inside, the log leaves them on the steps |
| In a third place | 0 | |

I alone sorted the ten, by reading their pages. Three of the eight could be argued: Mist-Choked Stairs, Sheltered Alcove, The Fissure.

A press often calls for a roll. In 10 of the 24 the going itself was rolled for: the 3 that won got there, the 7 that lost did not. In the 14 with no roll for the going, 11 got there.
