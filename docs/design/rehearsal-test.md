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

**Steps 2 and 3 in one command** (27 December), in the background, on the coordinator's yes for the GPU:

```
bash spikes/rehearsal/go.sh <commit> <label> 6        # about 35 GPU minutes; 12 takes about 70
```

It builds the commit in a worktree of its own, stops if the frozen sets or the players' prompts have changed, if one of the scripts does not run on this build, or if Gemma is not in eval mode (the switch is the coordinator's), plays, checks each job, counts the acts that end (`acts.fsx`) in the new and the old stories, and draws the readers' files. With `CHECK=1` in front it stops before the first story.

1. **Before play,** write down which of the three faults the change should lower, and how many stories.
2. **Build and play,** about 35 GPU minutes for six stories (29 on 25 December), on the coordinator's yes. Each job is checked at once for a failed story, a dead hero and a repeated page.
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

**FELL** means: the fall is larger than luck would give in 1 of 20 readings for any of the three faults (each tested one-sided at 1.7%, worlds counted the same). The noise is never taken as smaller than the larger of the two readings: 1.06 over the root of the number of readers, 0.96 and 6.7 pages (since 27 December; before, 0.75, 0.38 and 5.3).
"Not shown" does not mean "no change". All other codes are to look at only: 24 are compared, so a few move by chance.

## How many stories

From the noise of reading 2 (`score.fsx plan`; mended 27 December, the first table was too bright). Beside the twelve old stories, three readers a story:

| Fault (old mean) | New stories | FELL from | A true fall, and how often it is found |
|---|---|---|---|
| 1. A try gives nothing (2.6) | 6 | 0.73 | 1.0: 79%; 1.5: 99% |
| | 12 | 0.57 | 0.75: 75%; 1.0: 95% |
| 2. The story stops (2.8) | 6 | 1.15 | 1.0: 40%; 1.5: 75%; 2.0: 95% |
| | 9 | 0.99 | 1.0: 52%; 1.5: 87% |
| | 12 | 0.90 | 1.0: 61%; 1.5: 93% |
| 3. A danger that never comes (12 pages) | 6 | 8.1 | 7: 41%; 11: 79% |
| | 12 | 6.3 | 7: 61%; 9: 82% |

- **The smallest run that tells a real fall is six new stories beside the twelve old ones:** two a world, which is the least the sheet can count. It shows only a big step: fault 1 down by 1, fault 2 down by 1.5 to 2 (from "weakened the whole story" to "I noticed it"), fault 3 all but gone. A "not shown" from six says little.
- **Twelve new ones** cost 35 GPU minutes more and find a fall of 1.5 in fault 2 on 93 of 100 readings, not 75.
- Readers: 27 for six new stories, 36 for twelve.

**Acts that end** (`acts.fsx`, code only): 0 of the 12 old stories, 0 of the 12 of reading 2. Beside 0 of 12, more than luck is 3 of 6 or 4 of 12. 24 pages are few for an act, and these two players do not follow leads: of 15 stories of 36 pages of 27 December (the event sets), 2 ended act 1. So the count here is a sign; those sets are the measure.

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

### 3. The build that Ryan will play (written 27 December, before any story)

- **When:** after #552 and #288 have landed, before 28 December in the afternoon, on the coordinator's word. The commit is named then.
- **It should lower fault 2, "the story stops":** #552 has the party arrive where the page takes it, and #469 with #288 tells it why to go on. Fault 1 and fault 3 have no fix that I know to be big enough to show.
- **It is a look at a big step, not a gate:** nothing waits for it. What it must bring is the list of heavy faults, opened on their pages.
- **Acts that end:** 0 of 12 before. 3 of 6 would be more than luck.
- **The build, named before play: `a90a31aad`** (v2 of 27 December, 23:08; label `play-28`). #552 and #288 did not land, so the prediction above falls: I expect no fault to fall by enough to show, and 0 acts ended in the six.
- **Beside the six, six stories of 36 pages** (Bell and Compass, seeds 1 to 3, the player who follows leads), as on 27 December: there 2 of 15 ended act 1. They are for the acts that end; they have no old side of the readers' marks.
- **The question of this reading:** is it ready for a full playthrough, and what would annoy a player most? The answer comes from the heavy faults and where the readers were stuck, opened on their pages, not from the three verdicts.

**Result (28 December, build `a90a31aad`; runs `play-28-bell-1`, `-greyhollow-1`, `-compass-1`, and `play-28-event-bell-1` to `-3`, `-event-compass-1` to `-3`; draw 7635; 27 readers, 2,275 quotes, all found).** Files: `spikes/rehearsal/readers/reading-3`.

**Is it ready for a full playthrough? No.** The program is sound, but no act of a story ended in 24 to 36 pages with a model as the player, and no fault of the three is shown to be better than on 25 December.

- **Sound:** 12 stories, 360 pages, no failed turn, no broken state, no page told twice, no hero dead.
- **Not ready:** 0 of 12 stories ended an act (0 of 6 short, 0 of 6 with 36 pages; on 27 December 2 of 15 of the long kind did; 0 of 6 is no fall from that). No reader of the six would play on gladly: 11 of 18 marks are 2 of 5, the rest 3.

What would annoy a player most (six stories of 24 pages, three readers each; a page counts when two readers name it, so the page counts are the least it can be: a reader names eight pages at most for a fault):

1. **The story stands still before a danger that never comes.** All six stories. Two measures: a threat neither comes nor goes on 11.6 of 24 pages (`Standoffs`, mean of the readers), and 16 of 18 readings say that scenes where nothing changes (`goes-nowhere`) weakened the whole story. By the log, the party never left its first place in 3 of the 6. Greyhollow 1: one Sentinel looms on the same stair from page 10 to 24 and hurts nobody. Bell 1: three hooded figures stare and draw a blade, pages 14 to 24.
2. **A lost roll gives nothing: no cost, no news, no other way.** All six stories, 27 of 144 pages. It is the lost roll that does it: 19 of the 27 are among the 38 turns where every check failed, 8 among the 51 with one won and one lost, none among the 40 where every check succeeded. Rarer and worse: a win told as nothing, 5 pages in three stories by two readers (Compass 2, page 18: a natural 20 to find a voice finds nobody). One reader adds Bell 1, page 12: a natural 20 to search a gondola, and its inside is never told.
3. **The same prose.** All six stories, on 18.8 of 24 pages by the readers' own counts; 11 of 18 readings say that it weakened the whole story. "Rhythmic" is on 78 of 144 pages.

Close behind: something that mattered is dropped (11 pages in four of six stories; in Bell 1 the crate with a bell ringing inside, which opens the story, is gone after page 2), and the page contradicts an earlier one (27 pages, all six stories; mostly weight 2).

| Fault | New | Old | Fall | More than luck from | Verdict |
|---|---|---|---|---|---|
| 1. A try gives nothing | 2.56 | 2.56 | 0.00 | 0.74 | not shown |
| 2. The story stops | 2.89 | 2.89 | 0.00 | 1.15 | not shown |
| 3. A danger that never comes, pages of 24 | 11.6 | 13.1 | 1.5 | 8.1 | not shown |

- **The means of faults 1 and 2 are equal by chance:** 46 of 18 readings and 92 of 36; 52 and 104. The two sides are different stories.
- **The prediction holds:** no fault fell by enough to show, and no act ended in the six.
- **Seen, not tested** (nobody named these before play): 8 of 18 readings call the story stuck, 21 of 36 of the old; nobody gave weight 4 to "goes nowhere", ten did in the old; would read on 2.39 against 2.03 (90%: -0.01 to 0.73). The worst stories may be rarer. Pages with a line of speech, by the quote marks: 19 of 144 against 75 of 288.
- **The 36-page stories** (one reader each, so softer): the same three. Same prose 6 of 6, a try gives nothing 6 of 6, goes nowhere 5 of 6. In Compass 2 and 3 Elowen, the woman in distress of the opening, is simply gone. One heavy fault of another kind, Bell 1: a hero who climbs out of a shallow canal rolls a natural 1 on page 34 and goes under, and the last two pages only search for them in vain; the log has them in the party, alive. (In `event/key.json` "New" is Bell and "Old" is Compass; both are this build.)

**Limits:** the player is a model that follows leads and rarely forces a scene; a person who does so may get out sooner. No pictures, voice or music were on, and nobody pressed a button: this says nothing about the app around the story. The readers see the dice, so a lost roll may look emptier to them.

### 4. The same rehearsal on `e2a874ad1` (written 28 December, 04:54, before any story)

- **New:** `e2a874ad1`, label `play-28b`. **Old:** the 12 stories of `a90a31aad` (reading 3). The same sets, seeds, players, brief and three readers; all 24 stories are read afresh, mixed, by readers who know nothing of reading 3.
- **The sheet** now takes the 36-page stories too: Bell and Compass of 36 pages are rows of their own, and a danger's pages are scaled to 24. On reading 3 it prints what it printed before.

**What was used since for tuning, so that a gain on it proves less:**

| Stories | Used since |
|---|---|
| Six of 36 pages (`event-469-bell`, `-compass`, seeds 1 to 3) | **Yes, much.** #288, #551 and #560 counted, played and judged on just these sets and seeds, and #288 saw act 1 end in 4 of 6 on almost this build. An act that ends here is a repeat, no proof |
| Six of 24 pages (`rehearsal-*`, seeds 1 and 2) | Lightly. #568 played their 21 lost-look pages and dropped its idea, so nothing of it is in the build. No change was tuned on them that I can find. But the night's work was aimed at the faults that reading 3 named |
| All of `play-28b-*`, after reading 4 | **Yes.** #383 read and counted them for a design (`hung-threats.md`), and counted the long stories since 26 December by code. No proof for #383 |
| #570's 24 stand-offs | Not of these sets; one page of `play-28-event-compass-1` is in its count of old endings |

- **So six more, for the acts only: `play-28b-unseen-*`**, the same two worlds of 36 pages, seeds 5 to 7. No run has used these seeds (seed 4 was a pilot). The opening is the same, so they are unseen stories of a seen world. One reader each, no old side.

**"Ready for a full playthrough" needs all five:**

| | Mark | Why this number |
|---|---|---|
| 1 | Act 1 ends in at least **3 of the 6 unseen** stories, and in at least 3 of the 6 known ones | `a90a31aad`: 0 of 6 |
| 2 | "A danger that never comes" **FELL** on the sheet, and neither of the other two faults ROSE | FELL needs about 6.6 pages of 24. A true fall of 9 is found 8 times in 10, one of 6.6 only half the time: a miss is "not shown", not "no better" |
| 3 | No failed turn, no broken state, no page told twice, in all 18 stories; no hero dies without a fight or a warning on the page | as reading 3 |
| 4 | Nothing new is worse: no other code higher by 0.75 or more with its 90% interval clear of 0; no hero dead or out of the story in more than 1 of 18 | 20 codes are looked at, so one or two may pass 90% by luck; hence the size too |
| 5 | Two of three readers give "would read on" 3 or more in at least **8 of the 12** stories | a story can lose its faults and still be dull. `a90a31aad`: 3 of the 6 that three people read |

- One missed mark makes the answer "no", and the answer names it. If only mark 2 misses, by a fall too small for this test, the answer is "not shown".
- Even with all five, this says that stories move and act 1 ends. A book has three acts: how many books close in 36 pages is told beside it, with no mark.
- **I expect** marks 1 and 3 to pass, mark 2 to fall short (fights are likelier, but most hung threats are in the text only and no change reaches those), and nothing on lost rolls or the prose, as no change was made to them.

**Result (28 December): not ready. Marks 1, 2 and 5 are missed; 3 and 4 are met.** Answers, key and sheet: `spikes/rehearsal/readers/reading-4/`.

| | Mark | Found | |
|---|---|---|---|
| 1 | Act 1 ends | unseen **4 of 6**, known **2 of 6** (needed 3 and 3). `a90a31aad`: 0 of the 6 known. No book closes in 36 pages; one story ends act 2 | missed |
| 2 | A danger that never comes | 12.48 pages of 24, old 13.15: a fall of 0.67, needed 6.61: **not shown**. Neither of the other two ROSE | missed |
| 3 | Nothing breaks | 18 stories: no failed turn, no broken state, no page twice, no hero dead | met |
| 4 | Nothing new worse | no other code higher by 0.75. Two rose by less, clear of 0: `ignored` 0.19 to 0.72 (0.05 to 1.02) and `puppet` 0.04 to 0.44 (0.01 to 0.79). No reader names a hero dead or lost | met |
| 5 | Would read on, 3 or more from two of three | **3 of 12** (needed 8); the old side, read by the same people: 3 of 12 | missed |

The other two faults: a try gives nothing 2.27, old 2.60; the story stops 2.70, old 2.84: both not shown. Would read on: 2.36, old 2.31.

Counted on pages (two of three readers; 360 turn pages a side):

| | New | Old |
|---|---|---|
| Pages with a danger that hangs | 187, in 10 of 12 stories | 209, in 12 of 12 |
| Turns with every check lost where the page gives nothing | 40 of 92 | 48 of 89 |
| All pages where a try gives nothing | 59 | 67 |
| Pages that repeat the same pictures and sounds | 91 | 86 |
| Pages with the word "rhythmic" | 217 | 204 |
| Stories that readers call stuck for good | 5 | 3 |

- **What got better is the plot under the page:** more events arrive and act 1 ends in 6 of 12 long stories. **The readers do not feel it:** in the six where it ended, would read on is 2 and 2 (the middle of three readers) and 2, 3, 3, 2 (one reader each).
- **What hangs** is mostly a sound, a shape or a light: thumping in a cave (36 of 36 pages), a pale shape in the surf (21 of 24), lanterns that come nearer for 12 pages. Whether each is on the sheet or in the text only was not counted.
- **To watch: the page does not do what the player wrote** (`ignored` and `puppet`): named by two readers 12 times in the new stories, 2 in the old. The unseen six have neither code from their one reader, so it may be luck.
  - Most of `ignored` is **a walk that does not happen**, with no word why: down or up the stairs (greyhollow-long 1, pages 5, 21, 22), to the cave (compass-36 3, page 16). The place in the log did not change either, and the log shows no refusal. On compass-36 1, page 20, they ask for Cliff Foot and the sheet sends them to Old Ferry Landing. A lead and no finding: changes since `a90a31aad` touch how places are made and entered (#560).
  - `puppet` is a bribe taken for silence (bell-curious 1, page 2) and panic that nobody wrote (bell-36 2, pages 24 and 32).
- **Worse beside the marks, not proved:** 16 readings of 36 call the story stuck for good (old 10), and 8 give "the story stops" its top mark (old 1).
- **Better at the other end:** two new stories have no page with a hung danger (old: none), and two score 1.0 and 0.7 on "the story stops" (the best old one: 2.0). The new build is more spread, not better all over.
- **Mark 1 is missed by one story,** and #288's own run got 4 of 6 on these same seeds the same night. The "no" does not rest on it: mark 5 is missed by far.
- **A slip of the machine:** a creature with no voice says aloud "It says nothing, for it has no voice to speak." (compass-36 3, pages 10 and 12).
- **Limits:** the three readers are one model and often give the same page numbers, so three readings are less than three opinions. The unseen six had one reader each. The known six were tuned on and still missed their mark; the unseen six did better, so 2 against 4 is within luck.
- **My guess before play** was wrong on mark 1 and right on marks 2 and 3.

### 5. The same rehearsal on v2 of 29 December (`14f4940e5`; written 29 December, before any story)

**An act that ends is no longer a mark.** Ryan decided on 29 December that no act has a target of pages, so an open act is no fault by itself. Mark 1 of reading 4 goes, and nothing takes its place. The acts that end are told as a plain figure. Reading 4 stands as it was judged; without mark 1 it would still be "no", by marks 2 and 5.

- **New:** `14f4940e5` (the game of `e9072ad3f`), label `play-29`. **Old:** `play-28b` (`e2a874ad1`). The same 18 stories: six short ones, the event stories of seeds 1 to 3, and those of seeds 5 to 7. Event seeds 8 to 10 are left alone, for #288.
- **New since then in the game:** a told way once more (#288), #573, the sound filter (#383), #569, #575, #576, #577.
- **No story here is unseen any more.** #383 was designed from the hung pages of `play-28b`, and #288's records count its long stories. So a fall in hung danger on these seeds proves less than one on new seeds.
- **The readers wait** until the coordinator says so. Script figures come first, and no script figure decides a mark below that asks for readers.

**"Ready for a full playthrough" needs all four.** The numbers of the marks are those of reading 4, and their words have not changed:

| | Mark |
|---|---|
| 2 | "A danger that never comes" **FELL** on the sheet, and neither of the other two faults ROSE |
| 3 | No failed turn, no broken state, no page told twice, in all 18 stories; no hero dies without a fight or a warning on the page |
| 4 | No other code higher by 0.75 or more with its 90% interval clear of 0; no hero dead or out of the story in more than 1 of 18 |
| 5 | Two of three readers give "would read on" 3 or more in at least 8 of the 12 stories |

One missed mark makes the answer "no", and the answer names it. If only mark 2 misses, by a fall too small for this test, the answer is "not shown".

**The count by code (`spikes/rehearsal/hung.fsx`), frozen before any new story was opened.** The 187 hung pages of reading 4 are the readers' own judgement, and no script can count that again. The script counts pages whose words hold a sign (a sound, a shape, armed people) that at least 4 of the 6 pages round them hold too, outside fights. Its setting comes from the 24 stories of reading 2.

| Against the readers of reading 4 (360 pages a side) | Code | Readers | Both | Agreement beyond chance (kappa) |
|---|---|---|---|---|
| `play-28b` | 176 | 187 | 133 | 0.46 |
| `play-28` | 106 | 209 | 72 | 0.11 |

**It cannot decide mark 2.** Between those two builds it rose by 70 pages where the readers' count fell by 22. It is told as a first look only.

**First look by code (29 December; no reader yet, so no verdict).** Played 11:09 to 12:32; the readers' files are drawn (`spikes/rehearsal/readers/reading-5/`) and wait.

| | `play-29` | `play-28b` |
|---|---|---|
| Hung pages by `hung.fsx`, the 12 stories that readers get | **121 of 360** | 176 of 360 |
| - of these, nobody but the party at the place | 54 | 104 |
| - of these, no living enemy anywhere in the log | 93 | 121 |
| Hung pages, all 18 stories | 182 of 570 | 254 of 576 |
| New signs a story | 5.4 | 5.3 |
| - of these, sounds | 1.7 | 1.7 |
| Pages with a look lost and none won; the log gains nothing | 86 of 123 | 70 of 109 |
| Pages with a look won; the log gains nothing | 34 of 190 | 49 of 205 |
| Pages with a fight | 48 | 14 |
| Failed turns, broken states, pages told twice | 0 | 0 |
| Heroes dead | 2, in one story | 0 |
| Acts ended, a plain figure | 9, in 6 of 12 long stories | 7, in 6 of 12 |

- **The fall in hung pages may be real and is not shown.** The script failed as a judge between the last two builds. Some of the fall is fights: a fight page is never counted as hung, and there are 34 more. Off fights it is 182 of 522 pages (35%) against 254 of 562 (45%).
- **The sound filter does not show in the number of new signs.** The script counts words, not what they stand for.
- **Marks 3 and 4 so far:** both heroes die in compass-36 6, the only story of 18 where a hero dies; mark 4 allows one. Both deaths are warned of on the page, so mark 3 stands. The readers may still find more.

**The two deaths, opened** (compass-36 6, played to page 30 of 36, as nobody was left):
1. **Mira, page 20:** by the rules, but against a foe far too strong: a captain of 52 hit points against heroes of 9 and 12. She falls to the bandit captain in a fight that lasts from page 13 to 22, and is struck while she lies there.
2. **Bram, pages 29 and 30: struck down by an enemy with no fight and no attack roll.** The fight ended when both were down, and he woke at 6 hit points beside the same captain. From page 23 the log has no fight. On page 29 he loses a check to reach a weapon, and the Resolver takes 10 hit points for "Leader's scimitar strike". On page 30 five death saves are rolled at once and he dies.

**A hero down with no fight:** greyhollow-long 1, page 20. Hilde loses a check of Strength against the falling stone, it takes her last 3 hit points, and the log has her down to the end; on page 24 the text has her eyes open.

**Changed on 30 December:** reading 5 is not read for scores. Ryan judges quality by play, so nothing here is a gate. The same 18 stories were read once each for bugs: `rehearsal-bugs.md`.
