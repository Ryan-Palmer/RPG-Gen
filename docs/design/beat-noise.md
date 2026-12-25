# Beats that end on an unseen noise (#472)

**Result, 24 December: step 1 failed, so this is not built. Section 4 has the figures.** Sections 1 to 3 are as they were written before the run.

24 December 2026. Written before any run. The counts, with their tables: `spikes/beat-noise-472/findings.md`.

## 1. What was found (no GPU)

Saved beats since 22 December, outside fights: 5,801, from 548 stories. Two blind readers judged 300 of them.

- **One beat in four (26%) ends on an unseen noise, smell or shadow.** Another 28% end on mood only. "Empty" below means either: 53% by both readers.
- **After which lines?** Signs are more common on later pages (30% against 22%), after a beat that ended on a noise (33% against 21%) and when the plan holds noises (35% against 20%). The dice hardly matter.
- **Is the sign tied to anything?** To the plan, mostly: 62 of 77 signs are in the DM's note (45 in the scene question and its like, 17 in a clue). 3 were made up. But in 26 of the 77 the noise was in an earlier
  beat before it was in the plan, so the two feed each other.
- **Few signs lead anywhere soon.** Of 69 with later pages, about 20 are met within three pages. The rest are heard again or dropped.
- **What asks for it?** Half of the plotter's clues are noises ("what the party would see, **hear**, find or be told"), and so are many scene questions. "MEANWHILE… its signs" makes no difference.
- **A quiet plan does not cure it.** Where the plan is quiet, signs fall to 20% and mood rises to 36%, so 56% still end empty. The noise is what fills the last sentence, not why there is one to fill.
- **The last sentence is often filler.** We ask for "two to four"; 265 of 300 beats have exactly three. Without the last one, 91% still say how the action came out, and 11% to 14% end on a sign. It adds something that matters in only a third.
  With no clue on offer, when there is less to tell, 66% end empty.
- **Against this:** the 21 saved beats that have two sentences end on a noise word as often as the others. That is too few to tell. Step 1 of the run is the test.

## 2. The design

One line of the Resolver's prompt, on turn pages outside fights (a round keeps today's prompt):

> Write the Beat first: ~~two to four plain sentences~~ **one or two plain sentences** saying what happens, including how people react.

- **It takes space away and adds no rule.** A sign that is the page's one event may stay. The reply (#379), lines that code adds, the ops and the plotter do not change.
- **Why not a rule?** #381 tried "with no scenery" and "stop when the action is settled": noise words at the end fell from 61% and 64% only to 53% and 57%. #387's list of endings did not stop them either.
- **Why not the plotter?** By the counts it would trade noise for mood. A clue that is only a thud also teaches nothing, which may deserve its own ticket.
- **Risks:** what mattered in the third sentence is lost; a line with several acts loses one more often (#436); the Narrator, told less, fills the page itself. In #387, 53% of pages ended empty although their beat did not.

## 3. The run: 78 GPU minutes at most, in three requests

| Step | What | GPU |
|---|---|---|
| 1. Tuning | 60 unread pages, the Resolver only, head twice and new twice | 16 min |
| 2. No harm | `resolver-labelled --repeats 3` (42 items), head twice and new twice | 16 min |
| 3. Gate | 120 unread pages, the Resolver and then the Narrator, head twice and new twice | 46 min |

- **The pages** are one from each of 180 stories that no reader has seen (`tune-pages.json`, `gate-pages.json`). The word counts did include them, and a few of their clue lines may have been printed.
- **Readers** are new for each step and blind to the build; two judge each text. Step 1: `step1.fsx` and `reader-step1.md`, committed before it. Step 3 gets its own before it runs.
- **Step 1 stops the work** if signs fall by less than 5 points, or empty endings by less than 10, or if beats still average more than 2.3 sentences. The error of the first is about 4 to 5 points,
  so a real fall of 9 would be stopped about one time in six. There is no second wording.

| Mark (steps 2 and 3) | Passes when |
|---|---|
| B1 beats that end on a sign | at least 9 points fewer, and at least twice the standard error |
| B2 beats that end empty | at least 10 points fewer, and at least twice the standard error |
| B3 beats with an unseen sign anywhere | fewer, by at least twice the standard error, so the noise has not just moved into a clause |
| H1 labelled set | no item right in both head runs is wrong in both new runs; the total is no lower than head's lower run |
| H2 each act the player wrote is told with its outcome | no worse; pages with two or more acts are shown apart |
| H3 the beat gives something the story can go on from | no worse |
| H4 a clue on offer is given (about 70 pages) | no worse |
| H5 ops for each page; pages with a repair | no worse |
| P1 pages that end on a sign; pages that end empty | neither is worse |
| P2 the page presses / adds / leaves out / shows the place | each no worse |
| T1 time, Resolver and Narrator, paired p50 | no slower |

- **"No worse"** is #387's limit: the larger of the gap between head's two runs and twice the standard error from their disagreement, with a cap of 8 points (0.3 for ops). Above the cap is "not measured", which does not pass. H4 may end so.
- **The labelled set has no DM's notes,** so it guards the ops only. H3 and H4 guard the use of the plan.
- **For you to decide:** the gate can pass with no gain on the page (P1 is only "no worse"), because I expect a fall there of about 5 points, too small to measure on 120 pages. The page's change is reported. Is better beats alone enough?
- **Not shown:** stories played on, where fewer noises in beats should mean fewer in the plan. If all marks pass I ask for play runs before it lands.
- **If a mark fails,** the ticket goes back to the Backlog with the record. No rule is added to save it.
- **Guess, written first:** signs to about 15%, empty endings to about 35%. H2 and H3 are the risk, then the place, as in #387.

## 4. Result: step 1 failed (24 December, 12 GPU minutes)

Run `20261224-233856-472-step1`: 60 pages, 240 beats, two blind readers (the same kind on 224). Steps 2 and 3 were not run.

| Stops the work unless | Head, twice | New, twice | Fall | |
|---|---|---|---|---|
| beats that end on a sign: 5 points fewer | 34, 27% | 38, 23% | 0.0 (error 5.0) | **fails** |
| beats that end empty: 10 points fewer | 53, 40% | 53, 41% | -0.8 (error 6.0) | **fails** |
| 2.3 sentences or fewer | 3.1, 3.0 | 1.9, 2.0 | 1.1 | passes |

- **The model did as it was told, and the noise stayed.** Beats lost a third of their words, but the last sentence that was left ended on a noise as often. So a shorter beat did not move the noise by anything we could measure, and the third sentence does not look like the cause. Section 1's cut beats
  showed only where the noise stands in a beat of three. The 21 saved beats with two sentences, which I counted as too few to tell, were right.
- **The two passes differ, the builds do not.** Head's two runs are 7 points apart on signs and 13 on empty endings; the new build's are 14 and 13, the same way. Within each pass the builds are about 3 points apart or less.
  The dice were the same and the order took turns, so I know no cause; each gap is one to two standard errors.
- **Nothing was clearly lost either:** every act told 95% and 95%, something to go on from 65% and 61% (error 4), ops the same. A noise anywhere fell from 43% to 38% (error 5): not shown.
- **What it cannot rule out:** a true fall of up to about 10 points in signs. That is about the least that would have been worth a gate.
- **The readers' answers and key** are in `spikes/beat-noise-472/readers/step1-*`; to score again, put the answers in the run's `readers/` as `step1-g.jsonl` and `step1-h.jsonl` and the key beside the four arms as `key.json`.
- **No second wording,** as agreed. `gate-pages.json` (120 pages) is unread and can serve another design; `tune-pages.json` is spent.

**A mark on the page itself, for any later design.** The coordinator settled section 3's question on 24 December, before the run: better beats alone are not enough, because the page is what the player reads. No mark is set now, as there is no step 3.
What one could show, from #387's run `20261224-155452-387-tune1` (72 pages, the Resolver and the Narrator run twice; `page-mark.fsx`):

- A page ends on a sign in 72% when its beat does, and in 28% when it does not. So a fall of 10 points in beats gives about 4 on the page.
- With 120 pages, each build run twice, the standard error is 3.7 points for signs and 3.5 for empty endings. The least that a mark of twice the error can show is about 7.
- **So 120 pages cannot measure a page gain from better beats alone,** unless signs in beats fall by about 17 points, which is more than half of them. 240 pages can show about 5.
- A later design should act on the page's own ending as well, and be marked there.
