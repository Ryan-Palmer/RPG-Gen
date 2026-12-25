# #511: the figures behind `docs/design/slow-exploring.md`

No model was run in play. The readers are models. Order: `gather.fsx` (rows), `sample.fsx` (sheets), the readers, then `dice.fsx`, `loose.fsx` and `tally.fsx`.

- **Kept here:** the scripts, the readers' sheets (`reader-*.md`), their answers and the key (`readers/`). **Not committed:** the pages the readers read and the rows (`evals/runs/511-slow/` of this worktree). `gather.fsx` and `sample.fsx` make them again. A later run of
  `gather.fsx` gave the same 6,579 rows and four more, from a run that was still being written.
- **Pages:** turn pages outside fights, 23 December to 25 December 07:00, stories of six pages or more. The cheating hunts, the fights and the stand-offs with a foe (`foe-*`) are left out. A page that is the same in two runs counts once: 3,432 pages, 486 stories, 1,690 different lines.
- **Difficulty:** nearly all runs have no level, which rolls as Normal does.

## The dice (`dice.fsx`)

| DC | Look rolls | Won | The roller's passive score reaches it |
|---|---|---|---|
| 10 | 1,158 | 66% | 97% |
| 15 | 1,334 | 40% | 24% |
| 20 | 71 | 17% | 0 |
| All | 2,565 | 51% | with the floor 72% are won |

Nothing won on 721 of 2,123 pages with a look. Turned by the floor: the best hero's score, both skills 394; the roller's own 318; the roller's own, Perception only 154. Of the 394, 274 had a clue on offer. By different line: 164, 122 and 63 of 378.

**"Roughly 145 more finds":** a page with every look won and a clue on offer found one on 326 of 619 (53%); 53% of 274 is 145. Today's 560 are the clues found on all pages with a look (326 won, 131 mixed, 106 lost). Many of these pages were played before #382 went in on 24 December, so a lost look now finds fewer.

**At Gentle:** the same dice against a DC 5 lower would leave 337 lost pages, and the floor would turn 293 of them.

## The readers (`tally.fsx`)

225 lines, drawn by group (won 50, mixed 30, lost 50, looks with no look rolled 50, new places 25, going on 20). The first two agree on the act in 211 and on what the page gave in 199. Both call 123 exploring; most of the rest wait, talk or fight.

| Group | Exploring | Definite | Vague | Nothing | Differ |
|---|---|---|---|---|---|
| Look won | 35 | 31 | 3 | 0 | 1 |
| Look mixed | 15 | 10 | 0 | 3 | 2 |
| Look lost | 33 | 7 | 5 | 17 | 4 |
| Look, no roll / another roll | 14 | 7 | 3 | 2 | 2 |
| New place | 17 | 11 | 3 | 2 | 1 |
| Goes on | 9 | 4 | 1 | 2 | 2 |

The table of the page weights each group back to its number of different lines. "Every roll failed" is every roll of the page, not only looks.

**What came of the finds.** 54 definite finds had four or five pages after them. 48 ought to lead on, by both readers.

| | Something new came | Not |
|---|---|---|
| The player went back to it (both readers) | 23 | 5 |
| The player did not | 7 | 13 |
| A clue of the notebook was found on the page | 22 | 6 |
| No clue | 8 | 12 |

"19 of 100" is 18 of the 48, on the 54 of the 58% definite finds. Its range is chance alone. After five pages nobody looked.

**The cure that was dropped:** a secret for a loose find (a won look that makes a thing and finds no clue; 296 of the 452 that make a thing, `loose.fsx`). Loose and not gone back to: 2 of 12 led on, against 5 of 8 with a clue. That is few cases, and it is a link and not a cause.

## Limits

- Players are bots and set lines, which seldom go back to a find. A person who explores slowly may do so more often.
- "Something was written down" is the readers' judgement from the state and the clues on offer, without seeing the outcome.

## The test of the passive score (25 December)

- **Set:** `draw.fsx`. Of 3,594 saved pages with a look, 1,459 have today's dice (the others were played from another seed). Nothing was won on 433 of those; the rule turns 276. 74 different lines nobody had read; 40 drawn (`set.jsonl`). Before any run the Resolver's request was built by both builds for all 3,594 pages, no model: the dice lines differ on 1,012 and the request is the same on the 2,582 others.
- **Run:** `replay.fsx`, head 4.6 and new 5.4 minutes, eval mode. The saved reading of the line is used, so only the Resolver on is new. No plot step runs, so "a clue given" is the readers' judgement.
- **Readers** (`readers/test/`): they agree on 77 of 80 on definite or not. The three definite pages of head are all among the Perception looks.
- **How hard:** `hard.fsx`. They agree on 48 of 52. DC 10: 10 ordinary, 12 something hinders, 1 hard. DC 15: 1, 19, 4. DC 20: one look, hard.

One Engine test failed once in ten runs of the suite and I could not name it; the nine others show only the 6 that need the new recording.

Limits: 40 pages, one by one. What it does to a whole story is not measured. The two wrong-hero pages are at the limit of the mark, and with 7 cases of another hero noticing, 1 in 7 may as well be 1 in 3.

## The whole stories (25 December)

- **Marks and set** committed before the run (`ff650c06`). Seed 511, `--difficulty normal`, eval mode; both arms ran at the same time for most of the 17 minutes.
- **Sheets, readers, score:** `stories.fsx`, `reader-stories.md` (word for word what the readers got), `stories-score.fsx`; `pace.fsx` for the clues. Six readers, two a story, from a folder that names no build. A mark counts only when one of its quotes stands on its page.
- **Not fully blind:** the dice of the new build say "notices what the roll missed", so a reader could guess that the stories differ. All six stories of the new build have such a line.
- **What both builds share, by all six readers:** one rhythmic sound on every page that never arrives, finds that are never used, and nobody who speaks a word.
- **Limits:** six pairs, one seed, 12 pages, set lines. The readers are one model family.

## The second set (25 December)

- **Plan and end** committed before the run (`81ba0050`), the scorer that pools before anybody read (`9ebff861`). Seed 512, the same builds, scripts, brief and settings; six new readers; other story codes (`stories.fsx ... 512`).
- **Notes:** two readers wrote their `shared` note into the file as a fifth line; those two lines are in `shared.txt`, nothing else was touched. 538 page marks, every quote on its page.
- **The twelve are six scripts played twice,** so the interval counts pairs that are not fully independent and is a little too narrow.
- **`finds.fsx`:** new things that lie somewhere at the end of their page: 60 in the four runs, 9 stored in another place than the heroes'. For 5 the heroes had moved on that page, and the page shows the thing in the new place. The other 4 I did not judge.
