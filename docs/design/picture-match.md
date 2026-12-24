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

Noted before the first run of section 1: Gemma runs in eval mode (24576, parallel 2) beside another text run, one call at a time from here.
A reviewer found my label of `bell-canals` page 6 wrong (it is in the customs house); it was put right before any answer came.

**Result** (`20261223-211103-373-judge-check`, eval mode, 146 pages, 9 minutes): **no question is good enough.**

| Question | Agrees | Faults caught | Marked 2 by a reader, caught | False alarms |
|---|---|---|---|---|
| `act` | 83/116 (72%) | 51/80 | 34/40 | 4/36 |
| `stand` | 60/116 (52%) | 28/80 | 16/40 | 4/36 |
| `place` | 86/130 (66%) | 4/48 | 2/18 | 0/82 |
| `inside` | 88/130 (68%) | 7/48 | 7/18 | 1/82 |
| `light` | 51/89 (57%) | 13/49 | 5/15 | 2/40 |
| `weather` | 57/58, but 31 more had no answer: 57/89 (64%) | 33/34 answered | 14/14 answered | 0/24 |

- `weather` is right when it answers, but on 35 of 96 pages Gemma's first word was none of the four. Past 5% unanswered a question is
  not used (docs/evals.md).
- `inside` passes its own check (1 false alarm in 82), so it is used for M2's "no open sky over a room" and nothing else.
- `act` misses its marks but not by much, and it catches 34 of the 40 worst.
- So two blind readers judge the redraw, as fixed above.

## 2. What changes

`Illustrate.pagePrompt` gets its place from `settingOf`, and `cast` drops a hero.

- **Is it inside? (#374)** The world does not know: a place has a look and no more. So two closed questions are asked with the
  cast question, after the text is on the page: are the people in this shot under the open sky, and does the place's look
  show the open air? The page keeps the answers (`Page.Setting`). When they differ, the look is left out, and a shot inside the
  customs house gets "Indoors, with a roof or rock overhead." and no grey building over a canal. It names no place: the
  shot may be somewhere else than the party.
- **Weather and light (#373)** come from the state: under the open sky the prompt says "Outdoors, at dusk. The weather: cold rain off
  the sea." Never under a roof. The time is left out when the shot speaks of its own light ("at dawn"): the clock is the page's end.
- **Heroes (#375)**: a shot that names a hero shows only the heroes it names, by a word written as in their name. It keeps all of them
  when it names none, or speaks of "the party", "the others", "the heroes", "companions", "travellers". In 378 recent shots, 77 name
  one hero and leave another out; I read 43 of them, and all but one ("from behind the party") are about that one hero.
- No answer, or a page from before: the prompt has the look alone, as before.

**Not mended.** A shot inside one covered place while the party's place is another keeps the wrong look (`bell-canals` 5 and 6: the
customs house gets the chapel's bell). A hero told of only by looks ("a small, soaked halfling") is left out when another is
named: about 6 in 1,700 such shots.

**Marks for the two questions, fixed before any run.** Two sets of saved texts, each labelled by two blind readers; items they differ on are
left out. `texts.json`: 90 shots, 32 looks. It has only 14 covered shots, so `more.json` was added before any run: 115 shots and
60 looks from eight other runs, at places the story made. Together: shots right on at least 90%; looks right on at least 90%; the open
air given to at most 5% of the covered shots (that is rain in a room). Twelve openings that I wrote, half of them indoors: at least 11
right. One change of wording is allowed on the frozen pages (`sky.json`) only, and then the sets count once more, said to be seen.

**Result** (`20261223-220351-373-setting-check`, eval mode): **all four pass**, with the first wording. Shots 180/194 (93%); looks 82/84 (98%);
the open air given to 4 of 86 covered shots (4.7%, just under the mark); openings 12/12. The frozen pages: 98/99.

**But the marks left out a harm.** Ten of the 108 outdoor shots (9%) are called covered. At a place with an outdoor look the picture would be told
"Indoors, with a roof or rock overhead", which is worse than today. Eight of the ten are weak answers. So the rule changes: an answer stands only when
both orders give it, and with no answer the prompt stays as it is today.

**Marks for this rule, fixed before its run.** On fresh shots only (the coordinator's condition: the rule was made from the misses of the
seen sets, and that run did not keep each order's answer, so they cannot be scored again without the model). `fresh.json`: 278 shots from
93 other runs, at most two from a story, labelled by two blind readers; items they differ on are left out. Wrong on at most 5% of the
outdoor and at most 5% of the covered shots; no answer on at most 15%. The hard kinds (doorways, courtyards, cave mouths, tents, ruins,
windows, boats; up to 12 of each) count in the marks and are also reported apart. If a mark fails, the frozen pages are not answered.

**Result** (`20261223-220853-373-setting-fresh`, eval mode): **it fails.** The frozen pages were not answered.

| 260 fresh shots | Wrong | No answer | Mark |
|---|---|---|---|
| 159 outdoor | 12 (7.5%) | 4 | at most 5%: **fails** |
| 101 covered | 3 (3.0%) | 2 | at most 5%: passes |
| of these, 69 of the hard kinds | 4 of 61 outdoor, 0 of 8 covered | 2 | reported |

Seven of the 12 are at the Broken Gate, whose words speak of a stair into the dark; two are people under water at a gondola; three are looks out
of a doorway or a window, or up from the water. The three covered misses are two stair landings and an overhang, where nothing says there is a roof.

With 0.8 asked of both orders the same answers give: outdoor 7 wrong (4.4%), covered 2 wrong (2.0%), no answer 17 of 260 (6.5%). That was
the fallback written down in c6384cc8, before these shots were picked; the text that replaced it said to stop.

**The last try, fixed before its labels and its run (the coordinator's decision).** An answer stands only when both orders give it at least 0.8.
The marks are the same: at most 5% wrong each way, no answer on at most 15%. `last.json`: a new blind set from stories in no earlier set, at
most two shots of a story and two of a place name, so that no one place decides; two blind readers; reported with and without the hard
kinds, and the marks are on all of it. If it passes, the frozen pages are answered. If it fails, #374 stays out, #373 with it unless weather can
stand without this answer, and #375 goes alone. There is no third threshold.

**Result (24 Dec, `20261224-014927-373-setting-last`): passes.** Outdoor shots 107 right, 5 wrong (3.8%), 21 not answered, of 133; covered shots 139 right,
2 wrong (1.3%), 8 not answered, of 149; not answered in all 29 of 282 (10.3%). Shots the readers differed on or called "either" are not counted (14 of 296).
The hard kinds alone: 37, 1, 7 of 45 outdoors; 23, 0, 0 of 23 covered.
Of the 8 shots the readers differ on, 5 are neighbours (112 to 116) where the second reader slipped by one line; Gemma has all 5 right, so with them it would be 5 wrong of 136 and 2 of 151.

## 3. The redraw (marks fixed before any drawing)

**Pages.** The frozen set (`evals/images/dev.jsonl`), each page with its `Setting` and its `Cast` as Gemma answers them once, by the rules of play; the same file for both arms.
Drawn: the pages whose prompt or cast differs between the arms. **Head** is v2 with #34 in it; **new** is the same with this change. Same seeds.

The pages, frozen before any drawing: `evals/images/setting.jsonl` (the answers, 24 Dec, `20261224-014927-373-setting-last`). `prompts.fsx`, with no model, says what each build
would send: the two differ on 79 of 104 pages; 9 lose the place's look, 21 lose a hero (2 both), and no covered page gets an "Outdoors" line. 4 pages have no answer.
`redraw.json`: the 40 pages the readers see, and which arm is picture 1.

**Marks.** After section 1 only `inside` is Gemma's (over all drawn pages); the rest is by two blind readers on at most 40 pages: every page
that loses a hero, every page that loses its look, and others in seed order up to 40. A reader sees both pictures of a page as "1" and "2" in an order
drawn by lot, with the page's words, and gives each the marks of the study's sheet for `light`, `place`, `missing`, `extra`, `moment`, `likeness`, `style`
and `good`.

| | Mark | On |
|---|---|---|
| M1 | Wrong weather or light falls by at least half | outdoor pages |
| M2 | Wrong place falls by at least half; no covered page shows rain or open sky that head does not | pages that lose the look; covered pages |
| M3 | A 2 for missing or extra falls; a hero the page's words need is missing (2 from both) on at most 1 page | pages that lose a hero |
| M4 | The heroes keep their looks: `images judge` Shown on pages, over the people both arms draw, falls by at most 3 points; readers' `likeness` mean rises by at most 0.1 | all; read pages |
| M5 | Style: no 2 that head does not have | read pages |
| M6 | `good` is not lower (mean over readers and pages); `moment` 2s are not more than head's plus 2 | read pages |

A count of wrong weather, light or place is the number of marks of 1 or 2 over both readers (added 23 Dec, after section 1 and before any
drawing).

If M1 to M3 pass and M4 to M6 hold, it goes to v2. If one of the three fails, that part is taken out or tried once more, on other seeds, and that is said.

### Result (24 Dec)

Runs `20261224-021944-373-head-a`, `20261224-022904-373-head-b` (head), `20261224-020902-373-new-a`, `20261224-021823-373-new-b` (new): 90 pages each, no
errors, every page's words read on the GPU, highest reading 26,835 MiB. The portraits of the two arms are the same to the pixel. Marks: `marks.jsonl`, scored by
`score.mjs`; the readers' sheet is `sheet.md`. Gemma's part: `score-judge.mjs`. **Every mark is met.**

| | Head | New | |
|---|---|---|---|
| M1 wrong light or weather, 25 outdoor pages, 50 marks | 39 | 4 | pass |
| M2 wrong place, 9 pages that lose the look, 18 marks | 15 | 7 | pass, just (at most 7) |
| M2 open sky on 25 covered pages, Gemma's `inside` | 7 pages | 0 | pass (the readers, on their covered pages: 8 and 1, that one also in head) |
| M3 a 2 for missing or extra, 21 pages that lose a hero | 7 | 4 | pass |
| M3 a needed hero missing, 2 from both | 2 pages | 0 | pass |
| M4 `images judge` Shown on pages, the 529 details of people both arms draw | 92.8% | 92.6% | pass (0.2 points down, at most 3) |
| M4 `likeness`, mean | 0.30 | 0.14 | pass |
| M5 a 2 for style | 0 | 0 | pass |
| M6 `good`, mean of 5 | 2.86 | 3.63 | pass |
| M6 a 2 for `moment` | 12 | 6 | pass |

Gemma counts more figures than the page should have on 16 of 78 pages, against 13 in head; the readers' marks for `extra` are in the 2s of M3. The two `-b` runs (12 pages
each) say "NOT USABLE" because they ask no control questions; the `-a` runs' controls hold (1 of 84 in each arm).

The runs were drawn before v2 491947e3 was merged in. After the merge the build still gives all 90 drawn pages the same prompt, people and seed (`prompts.fsx` against
`drawn.jsonl`).

What it costs, or does not mend:

- **A 1 for `missing` is more common on the pages that lose a hero** (3 marks before, 18 after): the page's words have the hero, the shot line does not. Before, that
  hero was drawn in some made-up act, or in a stranger's place. The remedy is a shot line that names everyone the moment needs (#371's part).
- bell-trouble 3: the shot leaves out Ysolde, and FLUX draws Fenn twice instead.
- bell-trouble 7: they climb an outside wall by a window. The answer was "covered", so the picture puts them in a room.
- **The 7 wrong-place marks that are left (M2) are on four bell-trouble pages. The next picture ticket can start here.** Five are for the room itself: page 6 (2 and 1) and
  page 8 (1 and 1) look like a canvas tent, page 9 (1 and 0) like a timber room with a rock ceiling; all three should be the stone customs house. The other two are page 7
  (2 and 1), a climb up an outside wall that was answered "covered".
- Pages that did not lose the look have wrong places too: bell-canals 5 (2 and 2: a counter open to the canal, under chapel bells) and 6 (1 and 1: a chapel, not the customs house),
  greyhollow-trouble 10 (1 and 1: the stair goes up), compass-shore 7 (1 and 2: on the beach, not the ledge), and one reader's 1 on compass-trouble 8, bell-canals 9 and compass-shore 11.
- "Indoors, with a roof or rock overhead" can look like a tent or a cave: 3 of the 4 customs-house pages' rooms are not stone. It names no kind of room, because nothing in the
  world says it.
- bell-night 1: the story's clock says day, the page's words say evening. The picture goes by the clock.
