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
