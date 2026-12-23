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

## 2. What changes

`Illustrate.pagePrompt` gets its place from `settingOf`, and `cast` drops a hero.

- **Is it inside? (#374)** The world does not know: a place has a look and no more. So two closed questions are asked with the
  cast question, after the text is on the page: are the people in this shot under the open sky, and does the place's look
  show the open air? The answers are kept on the page (`Page.Setting`). When they differ, the look is left out: a shot inside the
  customs house gets "inside Customs House, with walls and a ceiling around them", and no grey building over a canal.
- **Weather and light (#373)** come from the state: under the open sky the prompt says "Outdoors, at dusk. The weather: cold rain off
  the sea." Never under a roof.
- **Heroes (#375)**: a shot that names a hero shows only the heroes it names. It keeps all of them when it names none, or
  speaks of "the party", "the others", "the heroes", "companions". In 378 recent shots, 77 name one hero and leave another out;
  I read 43 of them, and all but one ("from behind the party") are about that one hero.
- No answer, or a page from before: the prompt has the look alone, as before.

**Marks for the two questions, fixed before any run.** `texts.json`: 90 shots and 32 looks from five runs of 22 and 23 Dec, labelled
by two blind readers; items they differ on are left out. Shots right on at least 90%; looks right on at least 90%; the open air given to
at most 5% of the covered shots (that is rain in a room). One change of wording is allowed on the frozen pages (`sky.json`) only, and then
`texts.json` counts once more, said to be seen.

## 3. The redraw (marks fixed before any drawing)

**Pages.** The frozen set (`evals/images/dev.jsonl`), each page with its `Setting` as Gemma answers it once; the same file for both arms.
Drawn: the pages whose prompt or cast differs between the arms. **Head** is v2 with #34 in it; **new** is the same with this change. Same seeds.

**Marks.** By the judge's questions that pass section 1, over all drawn pages. And by two blind readers on at most 40 pages: every page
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

If M1 to M3 pass and M4 to M6 hold, it goes to v2. If one of the three fails, that part is taken out or tried once more, on other seeds, and that is said.
