# The rehearsal as a standing test

**Use it to find faults and to look at a big step, never as a gate for a single fix** (25 December, after reading 2): stories of one build differ so much that whole-story scores cannot judge one. Twelve and twelve finds a fall of about 1.3 of 4 in "the story stops".

Does a build hold together over a whole story better than the build of 25 December did? Twelve stories of the new build are read blind beside the stories of 25 December. The first reading is in `rehearsal.md`.

## The stories, frozen

| Set (`evals/scenarios/`) | World | Player | Turns | Seeds of 25 December |
|---|---|---|---|---|
| `rehearsal-bell/bell-curious` | Bell | curious: explores slowly, asks everybody | 24 | 1 to 4 |
| `rehearsal-greyhollow/greyhollow-long` | Greyhollow | cooperative | 24 | 1 to 4 |
| `rehearsal-compass/compass-long` | Compass | cooperative | 24 | 1 to 4 |

Normal difficulty, eval mode, notebook and chronicle on, no pictures. Do not tune on these stories, and do not change the sets, the two players' prompts or `spikes/rehearsal/reader.md`: then the next reading cannot be compared.
**The old side** is game build `e137a9f7b`: runs `rehearsal-bell`, `rehearsal-greyhollow`, `rehearsal-compass`. Six more, seeds 3 and 4, were played the same day with the same program and **nobody has read them**: runs `rehearsal-bell-3`,
`rehearsal-greyhollow-3`, `rehearsal-compass-3` (28 GPU minutes; no failed story, no hero dead, no page twice). For more: build commit `af8092658` (the same game, with the curious player) and play from seed 5.

## The steps

1. **Before play,** write down which of the three faults the change should lower, and how many stories.
2. **Build and play,** about 29 GPU minutes for six stories, on the coordinator's yes. Each job is checked at once for a failed story, a dead hero and a repeated page.
   ```
   dotnet build src/RPGGen.Eval -o .run/eval-new
   bash spikes/rehearsal/play.sh <label> .run/eval-new        # seeds 1 and 2; a third argument 3 plays seeds 3 and 4
   ```
   In step 3 name the runs of all four seeds on both sides, so also `<label>-bell-3` and `rehearsal-bell-3`, and so on.
3. **Make the readers' files** in a new folder, with a new draw number, and commit `stories/`, `key.json` and `batches.json` before anybody reads:
   ```
   dotnet fsi spikes/rehearsal/sheets.fsx I:/Repos/RPGGen/evals/runs .run/<reading> <draw number> <label>-bell-1,<label>-greyhollow-1,<label>-compass-1 rehearsal-bell,rehearsal-greyhollow,rehearsal-compass ABC
   ```
4. **Blind readers**, two a story, or three for fault 1 (`ABC`), one agent (Opus 5.6 on 25 December; use the same) for each folder in `readers/`. About 100,000 tokens and a minute or two each. The prompt, word for word:
   > Work only in the folder `<folder>`. Read `reader.md` there and do exactly what it says for the two stories `<first>.md` and `<second>.md`, in that order, reading each story completely, page by page. Write your answer, one JSON line per story, to `answers.txt` in that same folder (UTF-8, no other text in it), and check that each line parses as JSON. Copy quotes word for word. Do not open, list or search any other file or folder of this repository, do not run git, and do not try to find out where the stories come from. Do not start other agents. Reply only with one line: done, or what went wrong, plus what the two stories had in common that a reader would tire of (the `shared` sentence).
5. **Score:** `dotnet fsi spikes/rehearsal/score.fsx .run/<reading>`. It checks every quote, then prints the sheet: the three faults with a verdict, all codes, and each story with its quotes. Commit the answers.
6. **Open each fault of weight 2 or more** on its page and in the log. The sheet finds changes in how much; only this finds new faults (a wrong death is one page in 144).

**The old stories are read again each time**, by the same readers as the new ones. Marks from two readings are never compared: another day's readers may be stricter.

## The score sheet

| Fault | Measured by | 25 December |
|---|---|---|
| 1. A try gives nothing | `dead-end`, mark 0 to 4 | 2.83 |
| 2. The story stops | `goes-nowhere`, mark 0 to 4 | 2.42 |
| 3. A danger that never comes | `Standoffs`: pages of 24 with one | 9.5 |

**FELL** means: the fall is larger than luck would give in 1 of 20 readings for any of the three faults (each tested one-sided at 1.7%, worlds counted the same). The noise is never taken as smaller than that of 25 December (0.75, 0.38 and 5.3 pages).
"Not shown" does not mean "no change". All other codes are to look at only: 24 are compared, so a few move by chance.

## How many stories

Stories for **each** build that show a true fall 8 times in 10 (`score.fsx plan`). The noise comes from only six pairs of stories, so plan with the careful column, where it is 1.4 times as large.

| Fault | True fall | As measured | Careful |
|---|---|---|---|
| 1. A try gives nothing (2.83) | 1.5 | 9 | 12 |
| | 1.0 | 12 | 24 |
| | 0.75 | 24 | 36 |
| the same, three readers a story | 1.5 | 6 | 9 |
| | 1.0 | 9 | 18 |
| | 0.75 | 18 | 30 |
| 2. The story stops (2.42) | 1.5 | 6 | 6 |
| | 1.0 | 6 | 9 |
| | 0.75 | 9 | 12 |
| 3. A danger that never comes (9.5 pages) | 7 | 12 | 24 |
| | 5 | 24 | 48 |

- **Six and six** is enough for one thing: a fall of 1.5 in fault 2. A fall of 1.5 in fault 1 it finds 75 times in 100 at best, and one of 9 pages in fault 3 59 times.
- **Twelve and twelve is the size to plan for:** a fall of 0.75 in fault 2 and of 1.5 in fault 1. The twelve old ones are played. A new build costs about 57 GPU minutes and 24 readers, 36 with three a story.
- **Fault 3 needs 24 of each** even when three quarters of such pages go. Count it on more stories by code, or on its own set (#383), and take this reading as a sign only.
- **Fault 1 is mostly the readers' noise:** the two readers of a story differ by so much (1.06) that more readers help more cheaply than more stories. A third costs no GPU: give `sheets.fsx` a last argument `ABC`. Worked out, not tried.
- **Mended after reading 2 (12 and 12, three readers): the table is too bright for fault 2.** Stories of one build differ more than the six pairs showed. The table above scaled to the noise that reading 2 shows (its "more than luck from" for twelve and twelve; not the careful column), about this many of each show a true fall 8 times in 10: fault 2, a fall of 1.5: 9, 1.0: 20, 0.75: 34; fault 3, 7 pages: 19, 5 pages: 38; fault 1, 1.0: 8, 0.75: 14. So twelve and twelve finds a fall of about 1.3 in fault 2, not 0.75.
- New stories alone do not help much: beside six old ones, a fall of 1.0 in fault 1 needs 48 new ones or more.

## Limits

- Three worlds and two players. Fault 2 stands at 4 of 4 in both Greyhollow stories, where nobody can be talked to, and at 0 and 1 in Compass: look at the sheet's lines by world.
- Player and readers are models, and the marks have not been checked against Ryan's own.
- Other runs on the GPU make pages slow (up to 44 s on 25 December), but not other words: use no times from these runs.
- In one place for 24 of 25 pages or more: 4 of the first 6 old stories, 1 of the 6 played later. So 5 of 12: six stories were too few for that count too.
- Read on the first reading's own stories, the sheet says FELL for fault 2 against 22 December. That came from Compass, and Bell had changed its player; the log's count of standing still did not fall (`rehearsal.md`).

## Readings

### 2. #435's typed moves (written before any story of it was played)

- **It should lower fault 2, "the story stops".** Faults 1 and 3 it does not touch: a change there is noise or v2's other fixes since `e137a9f7b`. The verdict on fault 2 is for the whole build, not for #435 alone.
- **Twelve stories** of the new build, seeds 1 to 4 in each world, beside the twelve of 25 December; three readers a story, blind to the build. The sheet needs a fall of 0.36 or more in fault 2.
- By world it is to be seen in Greyhollow (4 of 4 in both stories read so far); Compass has little room (0 and 1).
- #435's own marks are in `where-the-line-goes.md`. Beside them I count, from the readers' answers, how many stories they call stuck by `no-move`, in both builds.
- **State on 25 December, evening:** the first typed build (`398f58b2e`) missed its mark 3, and that result stands. #435 gets one more go, with a mended hole and new marks frozen before play; these twelve stories are their test, and if they fail the question goes for good.

**Result (25 December, build `f8068d41`; runs `435-last-bell-1`, `-greyhollow-1`, `-compass-1`, `-bell-3`, `-greyhollow-3`, `-compass-3`; draw 4351; 36 readers, 3,057 quotes, all found).** Files: `spikes/rehearsal/readers/reading-2`.

| Fault | New | Old | Fall | More than luck from | Verdict |
|---|---|---|---|---|---|
| 1. A try gives nothing | 2.58 | 2.61 | 0.03 | 0.58 | not shown |
| 2. The story stops | 2.47 | 2.81 | 0.33 | 0.90 | **not shown** |
| 3. A danger that never comes, pages of 24 | 9.3 | 12.0 | 2.7 | 6.3 | not shown |

- **#435's mark e is met as it is written, and the prediction above is not confirmed.** Fault 2 has the lower mean, and no other code is worse by 0.75 (the worst is `other`, 0.44 against 0). But a lower mean alone is luck half the time, and the sheet does not say FELL. The fall of 0.33 is also below the 0.36 written before play.
- By world, fault 2 (new, old): Greyhollow 2.75 and 3.67, Bell 2.83 and 3.00, Compass 1.83 and 1.75. The most of the fall is in Greyhollow, where it was looked for; four stories a side are too few to say so.
- Beside the sheet, to look at only: most readers call 6 of 12 new stories stuck, and 8 of 12 old. `no-move` is named in 1 new story and 3 old ones; the new one is Greyhollow 1, the very story that #435's mend came from. From the log: 2.8 places a story against 2.1; the heroes stay in one place all story in 1 of 12 against 3 of 12.
- **The need of 0.36 was wrong.** It came from the noise of six pairs. These twelve differ far more from story to story: 0 to 4 on the same build. The section "How many stories" is mended below.

**What came of it:** #435 missed its own marks a (52 in 100 against 30: 22 points more, 25 needed) and c (10 wrong moves against 5, all the Resolver's own), so the question goes for good. Record: `where-the-line-goes.md` section 14, on `claude/typed-lines-435-result`.

**The heavy faults on their pages** (new build; no hero dead, nobody killed against the player's words):

1. **Greyhollow 1, the way down leads up.** Page 14: "follow them deeper into the darkness", from the bottom of the stairs, goes to The Stair Down, which is the way back up; page 17 the same. The question had answered "a place not named here" (1.00 and 0.86 to 0.90), and the Resolver's own move to the known place was kept. Page 18 makes The Damp Staircase, enters it and goes back on the same page. The mend for that (`withoutReturn`) did not run: it is used only when the question sends the party to a new place. Here it answered with a known and right one, The Bottom of the Stairs (0.91 and 0.95), and that was not acted on: for Hilde alone it said "goes" (1.00) in one order and "stays" (0.75) in the other.
2. **Greyhollow 1, a dead foe is back.** The Iron Sentry falls on page 12 and rises on page 21, where an op makes a second one (#537, `dead-foe.md`; this first said "in the text only"). On page 24 Hilde's blow is refused ("there is no iron here to attack") and the page lets the Sentry fall apart.
3. **Compass 2, a disarmed foe keeps his weapon.** Bram takes the scimitar on page 20 (the log has it with Bram). The leader attacks with it on pages 21 to 24 and fells Mira with it. On that same page he gives up and the fight is won.
4. **Compass 2, a second foe cannot be reached.** The player sends a hero to the scout on five pages; each act falls on the leader.
5. **Bell 3, one hero goes and both are moved.** Page 13: Fenn walks to the North Pier "while Ysolde lingers". The question said "only one of them goes" (0.96 in one order), and the Resolver's own move took both to the Fish Market. The page still tells Ysolde alone on the steps.
6. **Things that the text loses and the log does not.** Greyhollow 3: the pit is on the bottom landing, and from page 18 the text has it in the Scrap Heap, where the party has been since page 13. Compass 4: the Ferryman vanishes on page 6 in the text, and no move of his is in that page's log. Bell 4: the quest of page 22 is about a stolen bell that no page told of. Bell 3: Luka goes to the Fish Market in the log on page 9, and has a new crate there on page 14.
7. **An empty world.** In Bell 2, Compass 3 and Greyhollow 3 nobody speaks to the heroes in 24 pages.
8. **The one alarm:** in Bell 2, page 1 tells most of page 0 again (likeness 0.45) before its own news. No later page repeats one, and the old twelve have none.

In the log, points 2, 3 and 4 hold no move of the party. The old build had its own of this kind: Vane rows off and is back, Pip's sword is gone, Silas and the Silent Guard die.

**Limits:** the verdict is for the whole build, with all that v2 got since `e137a9f7b`. Two readers shared a check script by accident; the quotes were checked again by the sheet.
