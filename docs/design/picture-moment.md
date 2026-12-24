# The picture shows the page's act (#371, #372, #376, #377, #378)

24 Dec 2026. **Nothing of this is in the app. The shot line (#371) failed its gate, so it ended there** ("The gate: fail", below). The code, with the `shots` command, stays on
branch `claude/shot-line-371`. Take nothing from this page as how the app works. The faults and their numbers are in `picture-reading.md`.

## 1. The changes, in order of gain

**A. One act, written from the finished page (#371, #372).** Today the Resolver writes the shot line before the page exists,
and code writes the opening's. I propose one short Gemma call after the text, for every page, the opening too. It reads the page's own
words, the place's name and the names of the people the players can see. It gives typed fields, and code joins them into the line:

| Field | What it is |
|---|---|
| `Act` | The one act the page turns on. `Who`: a choice among the people offered. `Does`: the rest of the sentence after their name |
| `Others` | Up to three more. `Does`: what the page says they do; empty when it does not say |
| `Distance` | A choice: close on hands or a face, waist up, whole bodies, far and small. Code leaves out the last page's |

No weather, no light, no camera angle: #373 gives the first two, and readers seldom saw an angle that was asked for.

- *Why not only a better Resolver line?* It cannot serve the opening, and it cannot be tested on the frozen set. The new call can: those pages have their text.
- *Then `Illustration` leaves the Resolver.* The speed study puts that at about .25 s sooner to the first words. The plate comes about .5 s later
  (my estimate). This breaks the cassettes: one shared recording. The empty plate has no caption while the text is being written.
- *If the call fails:* the page's summary is the line; the opening keeps today's.
- The line is stored in `Page.Shot` as now, so the cast question, the caption and old stories do not change.

**B. Whole weapons in portraits (#376).** `portraitPrompt` gains: weapons whole, sheathed or hung at the belt or back; both hands empty and open.
Then Gemma is asked one closed question on a new portrait: are both hands empty? On a NO it is drawn once more with another seed, and the second is kept.
The question goes in only if it passes mark 3.

**C. Grown small people (#377).** `lead` says "a grown woman, a halfling" for a halfling or gnome who is not a child (`Portraits.isChild`). In #112
the lead alone did not change Hilde, so three wordings are tried on Mira: that one; "an adult woman of about thirty, a halfling, with a grown woman's
face and proportions"; and the second with "short" in place of "halfling". The simplest that passes is kept.

**D. The portraits change places (#378).** On every second page the references, and the people described with them, go in the
opposite order. `Illustrate.cast` still picks who; only its result is turned.

Portraits already drawn stay as they are.

## 2. Who edits what

Agreed with #373's session (23 Dec; its branch `claude/upbeat-bhaskara-edc4fd`). It has `pagePrompt` (weather, time, inside or outside) and who
`cast` picks. I have the shot line, `shotOf`, `portraitPrompt`, `lead` and the order, turned after `cast`. I land after it and after #34, and head is v2
with both in. What its code asks of the new line:

- `cast` will leave out a hero whom the line does not name, so code writes the name of everyone in `Act` and `Others` into the line.
- Its two questions on inside or outside read the line, the opening's too, so the new call runs before them.

## 3. Marks, frozen before any run

**Pages.** Wording is tuned only on 40 pages that code picks from recent saved dev runs, 10 of them fight rounds. The gate is 48 pages of
`evals/images/dev.jsonl`: of each of the 8 stories the opening and pages 2, 4, 6, 9 and 11. Its new lines are written once, with the wording frozen.
Readers are two Claude subagents for each pack, blind to the arm, using the sheet of #369. Both arms are read afresh.

| # | Mark | Needs |
|---|---|---|
| 1 | Lines, no drawing: both readers say the line shows one act that the page tells | at least 43 of 48 |
| 2 | Lines: people only look, stand or watch / something the page does not tell | at most 5 of 48 / at most 2 of 48 |
| 3 | Hands question, on the saved portraits, against labels made first by two readers | agrees on 80%, finds 2 in 3 of the full hands |
| 4 | Portraits, 6 heroes, 4 seeds, head and new: `held` marked 1 or 2 by either reader | at most half of head's |
| 5 | The same portraits: things in the look that are not drawn | no more than 2 above head |
| 6 | Mira, 8 seeds: both readers say a grown woman | at least 6 of 8 |
| 7 | Blind, once: a gnome woman and a halfling man, 4 seeds each: grown | at least 6 of 8 |
| 8 | **Pages, 48 pairs, same seeds: which picture shows the page's act better?** Pairs where both readers choose the same side | new wins at least two in three, and a one-sided sign test is under 5% |
| 9 | `moment` marked 2, both readers' marks added | falls by at least a third |
| 10 | The 8 openings, within mark 8 | new wins more than it loses |
| 11 | Whole bodies at one distance (`framing` = `full`) | at most 65% (82% in the study) |
| 12 | Pages in the opposite order that show two heroes: they stand the other way round from head | at least half |
| 13 | Every other fault class of the sheet, page by page, new against head | not worse (sign test, 5%) |

- **If 1 or 2 fails,** nothing is drawn. The wording goes back to the tuning pages, and a second try needs new gate pages.
- **If 3 fails,** B goes in without the second drawing. **If 11 fails,** `Distance` comes out. **If 12 fails,** D comes out. Each removal is
  redrawn on its pages before the change lands.
- **On 13:** eleven classes at 5% give a false alarm often. A class that fails is drawn again in both arms with other seeds, and it fails for good only
  if it is worse there too.
- Marks 8 and 9 test A to D together. If they pass and 13 fails, the parts are taken out one at a time to find the cause.
- The readers are the same model as each other, so they show a repeatable reading, not Ryan's taste. The 48 pairs go on one local sheet for Ryan.

### The readers' sheet for marks 1 and 2 (24 Dec, written before any reader ran)

Each reader gets the page's words and the line, one page at a time, and answers three questions for each:

- **act:** Y when the line shows one act that the page tells, and a reader of the page would know it again. N when it shows no act, several that
  cannot be one instant, or one the page does not tell.
- **passive:** Y when everybody in the line only stands, sits, lies, waits, looks or watches.
- **untold:** Y when the line has a person, a thing, a pose or a doing that the page does not tell, or tells otherwise; the words are quoted. What
  must follow from the page's words is not untold (who bends over a map is near it).

Mark 1 counts the pages where both readers say Y. The table does not say how the two readers are joined on mark 2: a third reader, who has not seen their
answers, settles each page on which they differ. The openings are also read on their own.

### The place questions on the new lines (24 Dec, written before any answer)

#373's two questions (under the open sky? does the place's look fit?) were measured on the Resolver's shots. The new lines tell an act and say less about
where it is, so the questions are asked again: `shots` now asks them, and the cast question, about each new line, as play does.

- **Mark 14**, on the 104 pages of the gate run, against `spikes/picture-match-373/sky.json` (labels from before this ticket; "either" pages left out), with #373's own
  limits: wrong on at most 5% of the outdoor and at most 5% of the covered pages, no answer on at most 15%.
- The tuning pages come first, as a look only: one blind reader says for each page whether its people are under the open sky.
- If mark 14 fails, no pages are drawn before the coordinator has seen it.

### Tuning rounds of the shot line

Read blind, two readers, runs 1 and 3 mixed. The gate asks 90%, at most 10% and at most 4%.

| Round (40 tuning pages) | Shows a told act, both readers | Only stand, lie or look | Not told (both; split) |
|---|---|---|---|
| 1 `20261224-010000-371-tune1` | 36 | 6 | 23 |
| 2 `20261224-025327-371-tune2` | not read blind | | |
| 3 `20261224-063313-371-tune3` | 33 | 7 | 2; 1 |

Round 3 would fail the gate. It takes the page's last moment and not its act (Pip lies on the stairs, and the page tells of the fall), and once it gives Mira's fall to
Bram. The place questions on these lines: none wrong on the 35 pages with one answer (one blind label), 3 of them not answered.

**Round 4, planned before it runs** (one more than the three planned). Two arms: A, a new wording (the act's own moment; moving and handling before standing and
looking); B, the same with the act written before whose it is. Both run on the 40 seen pages and on 40 more that no wording was tuned on (`--set tune2`).
Two blind readers read only the new pages, both arms mixed. The better arm on act minus not told is frozen if it has at least 36 of 40 acts, at most 4 that only stand, lie or
look, and at most 1 not told (two readers, a third for the split ones). If neither has that, there is no fifth wording
(the coordinator, 24 Dec: four rounds on one goal is already hill climbing on a small set). The failed lines go to the coordinator, grouped by cause, to choose between another
design (code picks the act from the page's events and Gemma only words it) and leaving it.

**Round 4: neither arm passes, so no wording is frozen** (24 Dec; the 40 new pages; marks in `spikes/shots-371/round4.jsonl`).

| Arm | Run | Told act (36 needed) | Only stand, lie, look (4 allowed) | Not told, both; split (1 allowed) |
|---|---|---|---|---|
| A | `20261224-093139-371-4a-new` | 36 | 4 | **3**; 1 |
| B | `20261224-093518-371-4b-new` | **34** | **5** | **4** |

B also puts a wrong name before a finished sentence ("Fenn the crossbowman levels his weapon"): the act written first already has its doer in it.

**A look for the decision, written before it is read; it cannot turn the result.** Two fresh readers judge the Resolver's lines of today and arm A's on the same 40 pages, mixed, with the same sheet.

| Lines on the same 40 pages (`spikes/shots-371/today.jsonl`) | Told act | Only stand, lie, look | Not told, both; split | Clean to both readers |
|---|---|---|---|---|
| Today | 21 | 12 | 29; 2 | 8 |
| Arm A | 35 | 2; 2 split | 2; 2 | 31 |

The two kinds of line look different, so the readers could tell them apart, though not which was which. This is about lines; no picture has been drawn from them.

**Arm A's eight failed lines by cause** (the first two readers):

- *True in the game, not on the page (2):* "Hilde lies unconscious", "Pip lies there". Our own request tells Gemma who is unconscious.
- *A name for what the page leaves dark (1):* the page has "a dark, unmoving shape", the line "Saltmarsh Smugglers". Our list gave the name, and play does the same:
  the gang is the arc's secret and no page had named it, but `PlayersView.named` takes any one word of a name, and the page says "the Saltmarsh guild".
- *The wrong person (1):* Pip staggers; on the page the goblin does.
- *The page tells hardly any act (2):* two people stand at a stair, or look at a wreck.
- *An act passed over (2):* a wolf looms, after the bite; a crew freezes, while Pip draws the stairs.

Play and `shots` build the list with the same code (`ShotStep.people`, `words`), except that play also counts the names in the page's summary.

So arm A chooses the act well enough (36, and 35 with the second pair of readers, so it is at the edge), and three of its four lines with something untold come from what code gives the call.
The tip of this branch is arm B, the worse one, with #376 and #377 still in it: nothing here can be merged as it stands.

If the shot line does not land, the rest can: #373's place questions are in v2 already and read the Resolver's shot there. The portraits (#376, #377) and the changed
places (#378) failed their own marks (`docs/design/portraits.md` on branch `claude/change-places-378`).

### The clean branch (24 Dec, `claude/shot-line-371`)

Wording A, unchanged, on v2 with #432. Out: wording B, the hands question and the portrait wordings (#376, #377), the change of places (#378). The two inputs that caused three of A's four untold lines are mended:

- **A secret name:** #432 closes it. "The Saltmarsh guild" no longer puts the Saltmarsh Smugglers on the list.
- **"Unconscious" and "dead"** no longer stand after a name in the request. They made "Hilde lies unconscious" and "Pip lies there" on pages that do not say so.
- With them goes a third, small thing: someone down whom the page passes over is not on the list (`ShotStep.people`), so the picture does not stand them up beside the others.

Checked without a model on the 80 tuning pages (`spikes/shots-371/people.fsx`): the Smugglers are off the list of the page that had them, and one page loses a hero it passes over (Ysolde, bell-bandits seed 1, page 9). No other list loses anyone who is down; 65 lists could be set beside the request that round 4 sent, and but for one more, which the first version of this rule changed and the last does not, they are the same.

The rule that no two pages running have the same distance (it began with #378) is in arm A as it was marked, so it stays.

**Who waits for the call.** Its input is the finished page, so it cannot start sooner. But the reader needs none of its answer: the line, the cast question and the place question are read only by the picture.
Today the last two run before `PageReady`, which opens the quill: .61 s in the middle, 1.54 s at p95 (332 saved pages). All three can run after `PageReady`, at the start of the drawing:

- the quill opens about .6 s sooner than today, whatever the call takes;
- the picture, and the voice, which waits for the picture, come later by the call, less what the Resolver saves by writing no line;
- a next turn sent before the picture is done waits as much longer.

The answers would be kept with the picture (`pictures.jsonl`) and not with the page, and with pictures off the calls are not made at all. This is not built: it is worth it only if the lines pass the gate.

**The timing, planned before it runs** (play mode, about 2 minutes): `shots --set tune2 --label 371-play`, the 40 pages of round 4. The seconds decide. The lines are looked at for one thing only, whether the untold words that our request
caused are gone (Hilde, Pip, the Smugglers); that is a check of the repair, not a mark. The limit is 1 s, on the middle call. At 1 s or less the call may stay where
it is. Over it, the call may land only after `PageReady`: the picture and the voice may then start later by about the call, but the words and the quill never wait (the coordinator, 24 Dec; Ryan has not been asked yet).
**Over 2 s at p95 is a no**, and the ticket ends with the gate pages unread. The delay to the first voice is counted as the whole call, p50 and p95. What the Resolver saves by writing no line is not taken off: this run does not measure it.
After the timing, the gate waits for the coordinator's word.

**The timing, run** (24 Dec, run 20261224-111931-371-play, play mode, 40 pages, none failed). The whole call: **1.015 s in the middle, 1.27 s at p95**, 1.57 s the longest; 22 of 40 are over 1 s.
The middle is over the limit, if only by .015 s, so the call may land only after `PageReady`, and that is built only if the gate passes. The p95 is under 2 s, so the ticket goes on.
The first voice would come later by about 1.0 s in the middle and 1.3 s at p95.
The untold words are gone: everyone whom a line calls fallen or still is so on their page, and no line has the Smugglers. These are the tuning pages; they say nothing about the gate.

**The gate, queued on the coordinator's word** (24 Dec; `shots --set gate --label 371-gate`, once, eval mode, with v2 46263eee merged in). `spikes/shots-371/gate.cjs` makes the pack of 48 pages and counts marks 1, 2 and 14; it was committed before the run.
Two blind readers read one after the other, a third only the split pages. A failed mark ends #371: no fifth wording and no second gate.

**After a gate that passes: the drawing check.** A better line is worth nothing if the picture is not better. Marks 8 to 10 above, drawn once on the gate's 48 pages, old line against new, same seeds, both with v2's portraits; two blind readers.
Their limits stand. The hint from #378 (the first portrait is the person the line names first) is not in it: it needs its own mark and pages no one has seen.

### The gate: fail (24 Dec, run `20261224-172635-371-gate`, eval mode, once)

104 lines written, no call failed. Two blind readers read the 48 pages one after the other (`spikes/shots-371/gate.jsonl`, counted by `gate.cjs`).

| Mark | Needed | Result | |
|---|---|---|---|
| 1. Shows one act that the page tells, both readers | 43 of 48 | **35** | fail |
| 2. People only stand, sit, lie, wait or look | at most 5 | **11** | fail |
| 2. Something the page does not tell | at most 2 | **5**, and 3 pages split | fail |
| 14. Outdoor pages taken for covered; covered for outdoor | at most 5% each | 2 of 66; 0 of 33 | pass |
| 14. No answer on the place | at most 15% | 10 of 99 | pass |

No third reader was asked: the three split pages could only add to a count that is over already. 31 of the 48 lines are clean to both readers.

**Why the lines fail:**

- *A pose or a look in place of an act (11).* "Mira leans back against the rough bark", "Bram stares out at the churning sea". On the tuning pages it was 4 of 40. Nobody has counted how many of these pages tell an act that the line could have shown.
- *A deed changed or added (4).* Pip "reaches for" shards he only sees; he "fanned out into the darkness" where the page says the mountain would not allow it; Mira scrapes "with a heavy tool" where the page has her fingers; Pip strikes a flint that the page gives to nobody.
- *A hero stood up where the page has nobody (1).* "Ysolde stands by the marble stairs".
- *The call's reasoning in the line (1).* "Fenn is not mentioned in the text. Ysolde." FLUX would have been given that sentence.

The wording had 36 of 40 on pages near those it was tuned on (90%), and 35 of 48 here (73%). The mended inputs did what they were for: no line says "unconscious", and none names a secret.

**So #371 ends** (the coordinator's rule, before the run): no other wording, no second gate, no pictures drawn, and the call behind `PageReady` is not built. The Resolver writes the shot line as before.

**What it leaves:**

- The openings, 8 of the 48, did better: an act on 7, a pose on 1, nothing untold. That was seen after the fact and on 8 pages, so it is no result. #372 (the first picture is always the party walking in) is a ticket of its own;
  the same call for the opening alone would need its own mark and new pages.
- Any later try starts from other pages: the frozen image set has now been read for this.
- Today's lines have not been read on the gate pages. On 40 other pages they showed a told act on 21, and arm A on 35. So the new lines may well be better than today's and still not good enough; the marks asked for good, not for better.

### Results

**Mark 3, the hands question: pass** (24 Dec, one run, eval mode; `spikes/hands-371`, labels committed in aa68744e before it). Two readers labelled 60 saved
portraits and agreed on 58. Gemma agrees with them on 50 of the 58 (86%; 80 needed) and finds all 42 full hands. It is wrong in one direction
only: it calls 8 of the 16 empty hands full. Always answering "full" would have scored 72%. The two orders differ on one portrait. The two that the
readers split on (24, 35) it calls full. A look takes .72 s. So the second drawing is in, and about half of the good portraits will be drawn twice for nothing;
how many that is with the new portrait wording is to be counted when they are drawn.

## 4. Cost

Estimates, from 11 s a portrait and 15 s a page (less with #34).

| Run | Which | Minutes |
|---|---|---|
| Lines: tuning (up to 3 rounds), then the gate once | Gemma | 10 |
| Hands question on the saved portraits | Gemma | 3 |
| Portraits: 3 wordings, weapons, the blind two | ComfyUI | 15 |
| 48 pages in both arms, with their portraits | ComfyUI | 30 |
| Held back: a second drawing for mark 13 | ComfyUI | 25 |

The first Gemma run needs no drawing and does not wait for #373. No fight has ever been illustrated, so fights are read as lines only.
