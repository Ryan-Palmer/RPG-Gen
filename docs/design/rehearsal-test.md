# The rehearsal as a standing test

Does a build hold together over a whole story better than the build of 25 December did? Six stories or more of the new build are read blind beside the stories of 25 December. The first reading is in `rehearsal.md`.

## The stories, frozen

| Set (`evals/scenarios/`) | World | Player | Turns | Seeds of 25 December |
|---|---|---|---|---|
| `rehearsal-bell/bell-curious` | Bell | curious: explores slowly, asks everybody | 24 | 1, 2 |
| `rehearsal-greyhollow/greyhollow-long` | Greyhollow | cooperative | 24 | 1, 2 |
| `rehearsal-compass/compass-long` | Compass | cooperative | 24 | 1, 2 |

Normal difficulty, eval mode, notebook and chronicle on, no pictures. Do not tune on these stories, and do not change the sets, the two players' prompts or `spikes/rehearsal/reader.md`: then the next reading cannot be compared.
**The old side** is game build `e137a9f7b`: runs `rehearsal-bell`, `rehearsal-greyhollow`, `rehearsal-compass`. More old stories: build commit `af8092658` (the same game, with the curious player) and play from seed 3.

## The steps

1. **Before play,** write down which of the three faults the change should lower, and how many stories.
2. **Build and play,** about 29 GPU minutes for six stories, on the coordinator's yes. Each job is checked at once for a failed story, a dead hero and a repeated page.
   ```
   dotnet build src/RPGGen.Eval -o .run/eval-new
   bash spikes/rehearsal/play.sh <label> .run/eval-new        # seeds 1 and 2; a third argument 3 plays seeds 3 and 4
   ```
3. **Make the readers' files** in a new folder, with a new draw number, and commit `stories/`, `key.json` and `batches.json` before anybody reads:
   ```
   dotnet fsi spikes/rehearsal/sheets.fsx I:/Repos/RPGGen/evals/runs .run/<reading> <draw number> <label>-bell-1,<label>-greyhollow-1,<label>-compass-1 rehearsal-bell,rehearsal-greyhollow,rehearsal-compass
   ```
4. **Two blind readers a story**, one agent (Opus 5.6 on 25 December; use the same) for each folder `readers/A1` to `B6`. About 100,000 tokens and a minute or two each. The prompt, word for word:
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

**FELL** means: the fall is larger than luck would give in 1 of 20 readings for any of the three faults (each tested one-sided at 1.7%, worlds counted the same). The noise is never taken as smaller than that of 25 December.
"Not shown" does not mean "no change". All other codes are to look at only: 24 are compared, so a few move by chance.

## How many stories

Stories for **each** build that show a true fall 8 times in 10 (`score.fsx plan`). The noise comes from only six pairs of stories, so plan with the careful column, where it is 1.4 times as large.

| Fault | True fall | As measured | Careful |
|---|---|---|---|
| 1. A try gives nothing (2.83) | 1.5 | 6 | 6 |
| | 1.0 | 9 | 12 |
| | 0.75 | 9 | 18 |
| 2. The story stops (2.42) | 1.5 | 6 | 6 |
| | 1.0 | 6 | 9 |
| | 0.75 | 9 | 12 |
| 3. A danger that never comes (9.5 pages) | 7 | 12 | 24 |
| | 5 | 24 | 48 |

- **Six and six** is enough for a large fall in faults 1 and 2 (1.5 marks), and for none in fault 3.
- **Twelve and twelve is the size to plan for:** a fall of 1.0 in fault 1 and 0.75 in fault 2. It costs 29 GPU minutes more, once, for six more old stories, then about 57 for each new build, and 24 readers.
- **Fault 3 needs 24 of each** even when three quarters of such pages go. Count it on more stories by code, or on its own set (#383), and take this reading as a sign only.
- New stories alone do not help much: beside six old ones, a fall of 1.0 in fault 1 needs 24 new ones.

## Limits

- Three worlds and two players. Fault 2 stands at 4 of 4 in both Greyhollow stories, where nobody can be talked to, and at 0 and 1 in Compass: look at the sheet's lines by world.
- Player and readers are models, and the marks have not been checked against Ryan's own.
- The two readers of a story differ most on fault 1. A third reader for each story may help there and costs no GPU; not tried.
