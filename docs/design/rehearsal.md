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

## 5. The result (25 December, build e137a9f7b)

Six new stories (150 pages with the openings) and six of 22 December, two blind readers each; 1,038 quotes, all found on their pages. Runs `20261225-144023-rehearsal-bell`,
`20261225-152554-rehearsal-greyhollow`, `20261225-160514-rehearsal-compass`; about 29 of the 40 GPU minutes. No crash, no hero dead or down for good, no wrong death of a hero.

**Would you read on, 1 to 5:** new 2.1, old 1.75. Marks run from 0 to 4, the mean over stories and readers; 90% intervals from `score.py`.

| Fault | New | Old | New - old | Stories (both readers) |
|---|---|---|---|---|
| A try leads to nothing | 2.83 | 2.58 | +0.25 (-0.33 to +0.83) | 6 of 6 |
| The same images | 2.58 | 2.75 | -0.17 (-0.58 to +0.25) | 6 of 6 |
| The story goes nowhere | 2.42 | 3.67 | **-1.25 (-2.33 to -0.25)** | 4 of 6 |
| A page contradicts an earlier one | 2.17 | 2.33 | -0.17 (-0.58 to +0.33) | 6 of 6 |
| Something important is dropped | 1.83 | 2.17 | -0.33 (-1.50 to +0.83) | 4 of 6 |
| Against the dice | 1.67 | 0.83 | +0.83 (0.00 to +1.58) | 4 of 6 |
| Pages built the same way | 1.67 | 0.67 | **+1.00 (+0.17 to +1.67)** | 4 of 6 |
| Told again | 1.42 | 0.50 | +0.92 (-0.25 to +2.00) | 2 of 6 |
| Pages end the same way | 0.50 | 2.25 | **-1.75 (-2.50 to -0.92)** | 1 of 6 |
| A person who wants nothing | 0.17 | 1.00 | **-0.83 (-1.50 to -0.17)** | 0 of 6 |
| Unfair | 0.00 | 0.83 | **-0.83 (-1.67 to -0.17)** | 0 of 6 |

24 codes were compared, so one or two intervals clear of 0 are expected by chance. Bell changed its player too. "Goes nowhere" by world, new against old: Compass 0.5 and 3.25,
Bell 2.75 and 3.75, Greyhollow 4 and 4.

### In the log

- **Won rolls that give nothing.** 112 checks were won. In seven I find the page giving the win nothing: `bell-curious/1` p4, `/2` p13, `greyhollow-long/1` p18 and p24, `/2` p19, `compass-long/2` p20 and p21
  (a natural 20). I looked only at pages the readers named, so seven is the least. In all seven the Resolver's beat already says so: the fault is before the Narrator.
- **A page almost word for word the last one:** `bell-curious/2` p22, 62% of its five-word runs are p21's. The beat was a new one. 1 of 144 new pages, 1 of 288 older ones: rare and not new.
- **The wrong one struck:** `greyhollow-long/1` p15. The player shields the Silent Guard and strikes "at the construct's joints", the Iron Scavenger. The Interpreter aims it at the Guard, has the Guard attack
  too, and Pip kills it.
- **Somebody who left is still there:** `bell-curious/2`. Captain Vane rows away on p7, p11 and p12 and is gone on p13; the log never moves him, and the Resolver twice writes `MoveCharacter` to "here" (p11, p17). From p18 he answers again.
- **A wound that no page remembers:** `compass-long/2`. Mira has 1 of 9 HP from p13 to p24. After the fight no page speaks of it. Bram's burn in `/1` is told.
- **Drawing a sword starts the fight:** `compass-long/1` p4 (#520). Silas, the only foe and Elowen's only helper, has 4 HP and dies at once.
- **People speak.** 29 of 144 new pages hold spoken words against 1 of 144; 28 of them are in two stories. Greyhollow has nobody to talk to.

### Where the story stops, and dangers that neither come nor go

`spikes/rehearsal/readers/stuck-answers.txt`. Both readers name a page from which the story gets nowhere in 3 of 6 new stories (Greyhollow 1 from p17, Greyhollow 2 from p4 or p7, Compass 2 from p16), one of two in
`bell-curious/2` (p19), against 5 of 6 old ones. What holds it is a scene without an end and repeated pages; "no move" is named only in Greyhollow.

| Story | A danger that neither comes nor goes | Pages |
|---|---|---|
| `bell-curious/1` | the Gutter-Snakes, hands on their knives | 10 to 24 |
| `bell-curious/2` | the rising tide that will collect | 19 to 24 |
| `greyhollow-long/1` | the Iron Scavenger, pacing | 12 or 14 to 24 |
| `greyhollow-long/2` | the thing that stirs below | 15 to 24 |
| `compass-long/1` | the hungry shadow in the tide | 11 to 24 |

5 of 6 new stories, 6 of 6 old ones (#383).

### Does the player leave more often?

The labellers agree on 427 of 432 lines; all lines below are marked by both.

| | New (6) | Older (12) |
|---|---|---|
| Lines where the party goes somewhere | 21 of 144 (15%) | 27 of 288 (9%) |
| Of those, the log moved the party | 6 (29%) | 7 (26%) |
| Moved without such a line | 1 | 8 |
| Stories in one place for 24 of 25 pages or more | 4 | 4 |

So the player's lines do not explain the standing still: this player leaves more often, and the log follows as seldom as before. Some of the 15 that did not move are a lost roll or a way deeper into the same place.

### What this cannot say

Six stories; the player and the readers are models, and one reader model read all of them. The old build is of 22 December, so "better" covers all work since then and not only that since the last reading.
The last reading (#481) had stories of 12 pages: its marks are not comparable, its list of faults is.
