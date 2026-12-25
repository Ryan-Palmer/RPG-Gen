# Why every page sounds the same (#381, with #387, #388 and #393)

23 December 2026. The cause, a proposal and its marks, all written before any run. Counts are over the 65 stories of #358 (1,091 turn
pages), by `spikes/same-images-381/trace.fsx` and `shape.fsx`. No model was used.

**Result for #381 (24 December): no change met its marks.** Two runs and eleven wordings do not make this model's words less stock: G2 fails, and so does G1's "3 points under cut". The marks were not moved.
The words are Gemma's own voice; another model or a trained one may change that. #388 (length) and #393 (the last page) go on from here as their own changes.

**Result for #388 (24 December): the shorter page fails** two of its marks: the place is lost on the shortened pages, and too few of the new pages are preferred (section 5, "Run 1c").

**Result for #393 (24 December): the gate passes** all six marks (section 5, "The gate of #393"). Shown the whole last page, both writers contradict it on 6.5 of 102 fresh rows, against 45 today. Run again on the code merged with #379 and #382 it passes all seven marks, with 18.5 against 46.

**Ready to land (25 December):** in play every mark passes, D6 too. Round pages go without the last page, because 3 of 32 were it written out again (section 5, "In play"). Both cassettes are recorded with it.

## 1. In short

- **"Heavy" is the model's own voice.** It is on 95% of opening pages, 94% of pages 1 to 3 and 92% after page 25, and on 85% of the pages where nothing in the
  Narrator's request holds it. Our own three worlds (533 words) never use it.
- **The rhythmic thud builds up.** In the 18 stories of about 20 pages or more, "rhythm" goes from 65% of pages (1 to 8) to 78% (9 and later), and thuds and scrapes from
  52% to 69% (means over stories, `build-up.fsx`). The first version of this line said 50% to 78% and 38% to 71%. That was five stories only, with a sixth left out that
  falls, so it was too strong. The stories differ widely: the rise is 13 points give or take 6 for "rhythm", and 17 give or take 8 for thuds. The plan, the state and the beat carry these on. So there are two faults, and one cure may not reach both.
- **Every page is the same length.** The beat has 63 words and the page 144, whether nothing happened or four things did. The added 80 words are more of the
  same prose as the beat, no more scenic than the beat itself.
- **Proposal:** two changes of wording, a length set by code, and the last page's beat shown to both writers (#393). What follows about *why* is a guess
  until run 1, which changes one thing at a time.

A reviewer read the first version of this note (8b0f6975) and found that it claimed too much: that nothing builds up, that scenery on top of the beat was
the fault, and that the ending line does most of the dark endings. The counts did not show these. This version is corrected, and the marks are changed.
No run had been made.

## 2. The counts

**Uses in 1,000 words of each text**

| Text | Words each | heavy | rhythm | weather, air, smell |
|---|---|---|---|---|
| Our own three worlds (533 words in all) | - | 0 | 0 | - |
| Plan (the notebook) | 238 | 5.2 | 4.6 | 12.6 |
| Summary, one sentence | 18 | 2.7 | 3.0 | 14.3 |
| Shot, one line for the picture | 29 | 1.5 | 0.2 | 17.7 |
| **Beat** | 63 | **9.5** | **6.3** | **30.7** |
| **Opening page** | 151 | **10.1** | **4.9** | **31.2** |
| **Turn page** | 144 | **10.9** | **5.9** | **31.4** |
| **Round page in a fight** (no plan is shown) | 150 | **11.2** | **3.5** | **35.8** |

The beat is already asked for in "plain sentences", with no word about the senses, and it is as heavy as the page. So the Narrator's sense line may do little,
and asking for plain words may do little too. The one-line texts use the word a quarter as often.

**What each source carries to the page.** "Nothing" means that the word is in no part of the Narrator's request.

| Word | On the page | If the beat has it | If only the state has it | If only the story so far has it | If nothing has it |
|---|---|---|---|---|---|
| heavy | 93% | 98% of 571 | 90% of 325 | 87% of 202 | **85% of 137** |
| rhythmic | 75% | 94% of 420 | 69% of 289 | 67% of 224 | **61% of 302** |
| shadow | 51% | 81% of 310 | 44% of 240 | 50% of 181 | 35% of 437 |
| thud, scrape | 61% | 94% of 409 | 54% of 331 | 53% of 267 | 30% of 275 |
| salt, brine | 53% | 91% of 182 | 67% of 440 | 60% of 156 | 22% of 395 |

("Only" means not in the beat; it may be in another source too.) These are saved pages, so they show what goes together, not what causes what.

- **The beat** has "heavy" on 42% of pages when neither the state nor the DM note has it, 51% when only the state does and 61% when the note does. For
  "rhythmic": 24%, 43% and 54%. Part of that is the same story telling of the same thud.
- **The worn-phrase note goes with fewer repeats** of some words. Of pages with the word on one of the last eight pages, "rhythm" is on 66% if the note holds it and
  79% if not; "silence" 22% and 45%; "heavy" 92% and 95%; "shadow" and thuds hardly differ. #381 asks to name single words there. That was ruled out for this
  ticket (Gemma then uses them more, `holly-lessons.md`), and these counts do not overturn it: the note picks words that have just
  peaked, so part of the fall would come by itself. The coordinator kept the rule for this round (section 5, G11).

**Endings (#387).** 56% of last sentences are dark, against 30% of all other sentences, so about 26 points are special to the ending. The beats, which have no line about
endings, show 45% against 33%. If the beat ends dark the page does 66% of the time, and if not 48%. Beats end dark 49% of the time when the DM note holds such a word
and 25% when it does not; a pushed complication makes no difference (45% and 45%).

**Length (#388).** No event that moves the story on: 62 words of beat, 145 of page. Four or more: 64 and 145. The middle 80% of pages have 135 to 154 words.

## 3. The measure

`RPGGen.Eval sameness <run>` ([evals.md](../evals.md), "Sameness"), committed before any change. The ten house words are chosen from the run itself, so a new
favourite counts against the change. **It can be fooled**, and the review showed how, on the 120 pages chosen then (the new gate pages: 47, 46 and 52 as saved, 26, 44 and 28 when cut):

| The saved pages, edited by a script | HouseShare | HouseRate | DarkEndings |
|---|---|---|---|
| as saved | 48 | 48 | 55 |
| cut to the asked length | 32 | 45 | 32 |
| ten words swapped for others with the same sense | 30 | 30 | 39 |

So a shorter page alone lowers the share, and other words for the same image lower everything. Only a reader can see the second. Two marks below are for that.

## 4. The proposal

1. **The Narrator** (one prompt, and one line that code writes):
   - follow the people (what they do, say, want and feel), with one detail of the place at most, in place of "add sight, sound, smell and
     feeling";
   - end when the beat is told, on what a person did, said or learned, in place of "invites the next deed";
   - a length from code: 50 to 80 words when nothing moved the story on, 80 to 110 for one such event, 110 to 150 for more.
     Openings and fights keep today's length.
2. **The Resolver's beat** (one line): who does what, who answers and how it turns out, with no scenery. It is tested whatever change 1 does, because the beat
   is as heavy as the page and a shorter page is mostly beat.
3. **The last page's beat** shown to both (section 7).

No words are listed or forbidden, and no call is added.

## 5. The runs and their marks

**Run 1, which part of the Narrator's request does what** (`narrate.fsx play tune`; approved, in the queue). 72 saved turns told again by the Narrator alone, with the same beat and
facts. Arms: head twice (noise); the sense line taken out; the new people line in its place; the new ending line; 50 to 80 words; no worn note; temperature 1.3; and
change 1 whole. It has no pass mark: it picks the wording. **Guesses, written first:** `nosense` moves `HouseRate` by less than 5; `short` moves the share and not the
rate; `ending` lowers `DarkEndings` by 10 points or more.

**What run 1 said** (`20261224-005637-381-tune1`, 72 pages; the counts by `carried.fsx`). **Change 1 alone would fail the gate.** Head is the mean of two heads.

| Mark | Needed | `all` | |
|---|---|---|---|
| G1 `HouseShare` | at most 31.7, and 3 under cut (27.9) | 30.4 | fails: a head page that is only cut does better |
| G2 `HouseRate` | at most 38.7 (head 48.4) | 45.9 | fails |
| G4 `DarkEndings` | at most 38% (head 57%) | 49% | fails |

- **It makes pages shorter, and hardly any less stock in what is left.** With the house words frozen from head, `all` changes the rate by -2.7 (95% of draws of stories: -6.6 to 1.0). `people` gives -4.0
  (-6.1 to -1.9) and `nosense` -3.8 (-6.0 to -1.4): small and real. `short` raises it by 7.2 (1.8 to 12.6).
- **The rest comes from the beat.** What `all` does by itself has fallen: where the beat has no "rhythm", 21% of its pages have it (head 59% and 67%); thuds 11% (35% and 48%); "shadow" 17%
  (48% and 38%). Where the beat has the word, 71 to 100% of the pages still do. The dark ending follows the beat's last sentence too: 76% if that is dark and 30% if not.
- **`all` is close to the beat put into the past tense:** 19% of its four-word phrases are the beat's (head 3%). A page that is only shorter and plainer is no win, and no mark guards against it. To be
  proposed to the coordinator before the gate.
- **The guesses.** `nosense` under 5: right. `short` moves the share and not the rate: wrong, the rate rises. `ending` lowers dark endings by 10 or more: not shown (-6, from -25 to 10).
- **Nothing shown** for `ending`, `noworn` and `hot`. The ending line and "plain" leave change 1. What stays (the people line and the length) is the arm `lean`.
- **The 11 quiet pages with a refusal or a failed roll:** read beside head by the author, none lost its failure or its reason. The length rule stays as it is. These requests have no note of #392's yet.

**Run 1b, the Resolver's side** (its own request): the Resolver and then the Narrator, for change 2's line and for section 7. At most two rounds of tuning in all.

**Run 1b, written before it runs** (`beats.fsx play tune`). The Resolver step is the app's own, with its notes, repair and side questions, on the saved dice (all 72 pages roll the same again). Beats: today's
line twice (noise); `deeds` ("who does what, who answers and how it turns out, with no scenery"); `notes` (the beat as notes for the storyteller, who adds the place, the sounds and the weather).
Each beat is told by `head` and by `lean`. **A beat line is taken** if with `lean` it lowers `HouseRate` by more than chance (the 95% range is under 0), and if ops for each page and first
rejections stay within twice the gap of the two heads. **Guess:** `notes` beats `deeds`, with `HouseRate` 8 to 12 under head.

**What run 1b said** (`20261224-015359-381-beats1`, 72 pages, 576 tellings). **Neither beat line is taken, and the guess was wrong.** Changes are from the mean of the two `today` beats with the same teller.

| Told by `lean` | `HouseRate`, house words frozen | Change, 95% of draws of stories | Dark endings | Beat, words | Ops, first rejections |
|---|---|---|---|---|---|
| `today`, twice | 49.7, 48.2 | - | 35%, 46% | 63, 64 | 1.90, 0.04; 2.04, 0.01 |
| `deeds` | 47.6 | -1.4 (-4.4 to 2.6) | 53% | 51 | 2.11, 0.06 |
| `notes` | 48.8 | -0.2 (-4.1 to 4.4) | 40% | 59 | 1.96, 0.03 |

- **Gemma writes its stock images into the beat even when it is asked for no scenery.** `deeds` makes the beat 12 words shorter, but "heavy" stays on 42 of 72 beats (today 45 and 44);
  "rhythm" falls from 29 and 31 to 19, but the page puts some of it back (26% of the pages whose beat lacks it).
- **So the rate of stock images does not move with wording on either side.** Over two runs, no arm lowers it by more than 6 in 1,000 words, against 10 for the mark. Temperature and the worn note
  do nothing that shows. The images are the model's own voice (section 2). What wording can do is have less of the page made of them: `lean` lowers the share by 20 to 22 points on
  the frozen words, and nearly all of that is length.
- **Change 2 is dropped.** Change 1 is `lean`. G2 (the rate) cannot be met by it, and G1's "3 points under cut" is not met either (27.9 and 31.3 against 27.9).

**One blind reader on tuning pages** (Opus, one reading, so a pointer and no gate; `readers.fsx`). `lean` beside `head`, told from the same beats: 30 pairs, and 6 pairs of sets of six pages from six stories.

| | `lean` | `head` |
|---|---|---|
| Better page (30) | 19 | 11 |
| Could picture the place | 24 | 29 |
| Left out something that matters | 1 | 2 |
| Added an event | 3 | 9 |
| The set that repeats itself more (6) | 0 | 6 |
| The better set (6) | 6 | 0 |

- **The shorter page is the better one over many pages,** though each of its words is as stock as before. "Heavy", "rhythmic", bones that vibrate and white knuckles still tired the reader.
- **It costs the place:** 80% against 97%, where G9 allows 5 points. Pages of up to 90 words are only level with head (8 to 7); those of 91 to 120 words win 9 to 2. So 50 to 80 words is too short.
- **Proposal for the last round:** no page is asked for less than 80 words: 80 to 110 with one event or none, 110 to 150 with more. This is chosen from 30 pairs, so only the fresh gate pages can confirm it.

**What the coordinator settled** (24 December, before run 1c). #388 takes the length over, with the marks below but without G1 and G2, and one new mark:

| Mark | Passes when |
|---|---|
| G12 not a copy | at most 15% of a page's four-word phrases are its own beat's (head 3%, `lean` 11 and 12%) |

Ryan explores slowly and loves detail in a world, so the place matters most. G9 is also counted apart on the pages where the party arrives. If #388 passes, it still does not land by itself: six pairs of
pages, old and new from the same beat, unlabelled and from made-up stories, go to Ryan.

**The length rule that keeps the place** (arm `place`). Code knows both cases:

| Page | Asked of the storyteller | Of 1,091 pages |
|---|---|---|
| The party comes to a place, or a look or a search comes off | let the listener see it, from what is written of it; 110 to 150 words | 21% |
| Any other page | the listener knows the place: one detail at most, one that matters to a deed or has just changed; 80 to 110 words, or 110 to 150 when two or more events moved the story on | 79% |

A new tag on the place is no arrival: 21% of the pages have one, and many are moods ("tension-rising"). There "has just changed" is what lets it in.

**Run 1c, the last tuning round, written before it runs.**

- **#388:** `narrate.fsx play tune` and `play arrive` (the 15 other pages of the tuning stories where the party moves), `head` beside `place`. One blind reader. The rule goes on to the gate if the place can be pictured at most 5 points less often than with head over all pages
  and no less often on the pages with room for the place, if the reader prefers it in 60% or more, and if G12 holds. No other version will be tried on these pages.
- **#393:** `beats.fsx play known`, today's words and the last beat, the last paragraph or the last page in both requests, told by `place`, 3 times each. The rows are the 28 of #368 whose saved dice come out again
  (`last-page-known.json`). **The smallest text is taken** that at most halves the contradictions with the last page, with `HouseShare` and `HouseRate` at most 2.5 above today's and at most 2 points more four-word phrases shared
  with the last page. **Guess:** the beat takes a third to a half of them away, and the page little more.

**What run 1c says about #388: it fails** (`20261224-034328-388-place1`, `20261224-034748-388-arrive1`). One blind reader, all 87 pairs (`places-read.fsx`); 35 of them have room for the place.

| Rule | `place` | `head` | |
|---|---|---|---|
| The place can be pictured, all 87 | 62 (71%) | 75 (86%) | **fails**: 15 points less, 5 allowed |
| The same, 35 pages with room for the place | 33 | 33 | passes |
| Preferred in 60% or more, all 87 | 50 (57%) | 37 | **fails** |
| G12, tuning pages | 8.2% | 3.5% | passes |

- **The whole loss is on the 52 pages without room for the place:** pictured on 29, against 42 with head, and preferred 25 to 27. Quiet pages went from 147 to 94 words. A floor of 80 words does not save the place, and the reader does not like the shorter page better.
  The reader of run 1b preferred the shorter page 19 to 11. That was 30 pairs and another wording, so the two do not contradict each other by more than luck can.
- On the pages with room for the place the new page was preferred 25 to 10, at about head's length, and left out something that matters on 2 pages against 8. This split was planned for the place and not for the preference,
  so it is a lead and no result. It is not about length, so it is not #388.
- `HouseShare` with head's words frozen falls 15.6 points (11.3 to 19.7), again mostly by length; `HouseRate` 4.0 (a fall of 8.2 to a rise of 0.4), inside chance.

**What run 1c says about #393** (`20261224-034835-393-last1`). 26 rows, 3 times each. Two blind readers, arms hidden (`known-read.fsx`); they agree on 295 of 312 pages.

| Shown of the last page | Pages against it, reader 1 and 2, of 78 | Left, of today's (95% of draws of rows) | Of weight 2 or 3 | `HouseShare`, `HouseRate` | Four-word phrases shared with the last page |
|---|---|---|---|---|---|
| today: the summary line | 37, 38 | - | 23, 23 | 43.3, 45.8 | 0.8% |
| the beat | 20, 22 | 56% (37 to 78) | 10, 12 | 42.4, 45.8 | 1.0% |
| the last paragraph | 17, 19 | 48% (26 to 69) | 7, 6 | 41.3, 44.7 | 0.9% |
| the whole page | 13, 15 | 37% (14 to 62) | 5, 5 | 38.3, 42.2 | 0.4% |

- **By the rule the last paragraph is taken:** it is the smallest text that at most halves them. The beat leaves 56%. All three keep the limits for the voice and for copying.
- **It passes with nothing to spare,** and D1 asks for the same half on fresh rows, so the gate would be about a coin toss. The whole page leaves the least in this run, does not copy more and costs about 80 tokens more.
  The ranges overlap, so the order of the three is not shown.
- **The guess was half wrong.** The beat took 44% away, as guessed. The page took 63%, which is more than "little more".
- What the page still leaves is on 7 rows for each reader. An empty map case that holds something and a mace blow that nobody remembers come out wrong in every arm.
- The rows were chosen because they went wrong, and 9 of 26 came right with today's text for each reader. Only the gate, with head beside it, counts.
- **These pages were told by `place`,** which now falls away. The gate tells them with today's storyteller, so the voice (D3) is not yet measured for the wording that would land.

**The gate of #393, written on 24 December before it runs.** The text is **the whole last page**. That is not what the rule above gives. The rule was a guess about cost and copying: 80 tokens more is little, and
the page was copied least of all. The coordinator changed it after the tuning run and before any gate page was written. That is fair because the gate is on fresh rows.

- **Arms:** head twice and new. Head is the commit before the change and new the commit with it, each built in its own folder, so both send what play sends: the Resolver's step, today's storyteller, and the hidden-name check. Eval mode, wording frozen, once.
  `beats.fsx play gate|fresh today head`: the 120 random pages once and the 35 fresh rows 3 times, on their saved dice (all 155 come out again).
- **Readers:** two, arms hidden (`last-page-read.fsx`). They judge every page against the page before it by #368's rule, and say if it tells again, as if it happened now, what the last page told already. Below, a count is the mean of the two readers, and head is the mean of its two arms.

| Mark | Passes when |
|---|---|
| D1 fewer contradictions | fresh rows: at most half as many pages against the last page as with head |
| D2 none made | random pages: at most 3 more of the 120 against the last page than with head |
| D3 the voice | random pages: `HouseShare` and `HouseRate`, with the ten words frozen from the two heads, each at most 2.5 above head |
| D4 no copying | on the random pages and on the fresh rows, each by itself: four-word phrases shared with the last page at most 2 points above head |
| D4b no long copy | random pages: at most 3 more of the 120 with 8 words in a row from the last page than with head |
| D4c not told again | random pages: at most 3 more of the 120 that tell the last page again than with head |

D4b and D4c are new: the coordinator asks to watch copying above all, and four-word phrases miss a retelling in other words. All six must pass. The first head beside the second is reported for each, as the noise.
**After a review, still before the run:** two pages leave the gate. `rrkwk` 20 follows the fall of the whole party, where play sends another request; `hqjrg` 1 was also a tuning row. That leaves 34 fresh rows and 119 random pages.
32 of the random pages are other pages of the tuning rows' stories. The scripts leave out what a ruling, an asked person or a death save would add, in all arms alike. The review names D2's and D4c's 3 pages as perhaps within chance: the marks stay, and head
beside head says how much chance there is.

**Result, 24 December: all six marks pass.** Runs `20261224-092056-393-gate-head-fresh`, `20261224-112120-393-gate-new-fresh`, `20261224-174300-393-gate-head2-fresh`, `20261224-185740-393-gate-head-gate`,
`20261224-193953-393-gate-new-gate` and `20261224-204133-393-gate-head2-gate`; head is `e11d055d`'s `src`, new is `704a5a53`.

| Mark | head | head again | new | allowed | |
|---|---|---|---|---|---|
| D1 against the last page, 102 fresh | 43.5 | 46.5 | 6.5 | 22.5 | passes |
| D2 the same, 119 random | 9 | 8.5 | 4 | 11.75 | passes |
| D3 `HouseShare`, random | 61.5 | 60.6 | 55.7 | 63.6 | passes |
| D3 `HouseRate`, random | 52.7 | 51.2 | 46.0 | 54.5 | passes |
| D4 four-word phrases of the last page, fresh | 0.7% | 0.8% | 0.3% | 2.8% | passes |
| D4 the same, random | 0.7% | 0.7% | 0.5% | 2.7% | passes |
| D4b 8 words in a row, random | 1 | 4 | 1 | 5.5 | passes |
| D4c told again, random | 28.5 | 24 | 18 | 29.25 | passes |

- **The two readers agree** on 643 of 663 pages (against) and 631 (told again). On the fresh rows new goes wrong on 6 and 5 of the 34 rows, head on 20 or 21.
- **Shown the page, the writers repeat it less.** On the fresh rows 12.5 pages tell it again, against 31. This was not a mark there.
- **The house words fall a little:** `HouseShare` by 5.3 points (2.3 to 8.3) and `HouseRate` by 6.0 (3.8 to 8.4). That is more than the heads differ, but far from what #381 asked for.
- **The Resolver's orders hardly change:** 2.18 a page against 2.24 on the fresh rows and 2.02 against 2.07 on the random pages; 0.09 rejected against 0.06, and 0.00 against 0.025. Its beats are about 7 words longer.
- **The hidden-name check** kept the last page from the storyteller on 1 of the 221 new pages: the turn had just moved somebody the arc made to a place the players do not know, and the page named them.
- **How blind it was:** each reader had only the pages and the rule, but their start-up text shows this branch's commit titles, which name #393. Nothing they saw ties a page to an arm. Two readers shared a scratch folder and one wrote over the other's helper script; every file of answers has all its lines and matches the reader's own list of quotes.
- **What it does not show:** the fresh rows were chosen because they went wrong, so 45 of 102 is not how often play does. The random pages are nearer to that: 8.75 of 119 today, 4 with the change. Whether the gain holds over a long story is for play to show (D5).

**The gate again, written on 24 December before it runs.** #379 (a person answers in their own words) and #382 (a look that found nothing) are in v2 now, and both add to the requests that #393 changes. Whoever lands second runs its gate again.

- Head is v2 at `76b83b9a` (with #440 and #441), new is this branch with that v2 merged. The same rows, arms, readers' rule and marks, once. No wording has changed since the first gate.
- `beats.fsx` now adds the reply and the look's note as play does. The question "did the party deal with somebody?" (#449) is left out in all arms alike.
- **One mark more, D4d:** the writers now see the spoken lines of the last page. On each set, at most 3 more pages than head may have five spoken words in a row that the last page has in speech too (`last-page-read.fsx copied`). In the first gate no page of any arm had them.
- All seven must pass. If one fails, #393 does not land as it is, whatever the first gate said.

**Result of the second gate, 24 December: all seven marks pass, D1 by less than before.** Runs `20261224-220855-393-gate2-head-fresh`, `20261224-221909-393-gate2-new-fresh`, `20261224-222929-393-gate2-head2-fresh`,
`20261224-223900-393-gate2-head-gate`, `20261224-225345-393-gate2-new-gate` and `20261224-230713-393-gate2-head2-gate`; head is `76b83b9a`, new is `1a646702`. Four new blind readers, two for each set.

| Mark | head | head again | new | allowed | |
|---|---|---|---|---|---|
| D1 against the last page, 102 fresh | 49.5 | 42.5 | 18.5 | 23 | passes |
| D2 the same, 119 random | 10.5 | 9 | 4.5 | 12.75 | passes |
| D3 `HouseShare`, random | 60.6 | 60.9 | 55.0 | 63.25 | passes |
| D3 `HouseRate`, random | 50.3 | 51.0 | 46.3 | 53.15 | passes |
| D4 four-word phrases of the last page, fresh | 0.7% | 0.8% | 0.4% | 2.75% | passes |
| D4 the same, random | 0.8% | 0.8% | 1.1% | 2.8% | passes |
| D4b 8 words in a row, random | 3 | 2 | 2 | 5.5 | passes |
| D4c told again, random | 13.5 | 15 | 6.5 | 17.25 | passes |
| D4d five spoken words in a row, fresh and random | 0, 0 | 0, 0 | 0, 0 | 3, 3 | passes |

- **D1's gain is smaller:** 18.5 against 6.5 in the first gate, with the same rows and rule and other readers. The misses sit on 9 or 10 of the 34 rows, so a few rows move the figure by a lot. Whether chance, the readers or the merge of #379 and #382 did it, this run cannot say. The first gate's 6.5 should not be quoted alone.
- **Some misses are a clash that was there before:** in the rows K5, K18 and K26 all or nearly all tellings of every arm go wrong. The last page left the party in one place and the beat plays in another (in K5 a wood and a beach). The last page in the request does not settle that.
- **One page was written out again:** on one of the 221 new pages 95 words in a row are the last page's, almost the whole page. The most in either head is 14. The player had tried the same failed act again. D4b counts the page once, like one with 8 words, so the mark does not show how bad it is. P3 in play counts such pages; the longest run is reported beside it.
- **The readers agree** on 642 of 663 pages (against) and 637 (told again). Their start-up text names #393, as before, but nothing about the pages.

**In play, written on 24 December before any play run of #393.** It runs only if the gate passes again. Eval mode, at most 60 minutes: the long set, 2 seeds, new (144 pages); `combat-clear`, 1 seed, head and new;
four scenarios of the dev set, 1 seed, new. Figures by `spikes/same-images-381/loop.fsx` and the scorecards.

| Mark | Passes when |
|---|---|
| D5 no loop | long set: `HouseShare` of pages 9 and later at most 5 points above pages 1 to 8, each story counting the same |
| P1 nothing breaks | all runs: no failed turn, no broken invariant, no stuck fight |
| P2 the orders | long and dev together: at most 4.7% of first orders rejected, the worst of the 17 dev runs saved on 24 December (0 to 4.7%) |
| P3 no copying | long set: at most 5% of pages with 8 words in a row from the page before (three saved long runs of 22 December: 5, 3 and 5 of 144) |
| D6 speed | first words at most 0.2 s later at the median. Only play mode can show it, so it waits for the slot of the cassettes |

**Added before any of these runs started, on the coordinator's word: pages copied almost whole.** A page counts when 40 words in a row or more are the last page's (the second gate had one page with 95; the most in its heads is 14).
All pages of the new arm's three runs count together. If more than 1 in 200 are such copies, #393 needs a rule in code that finds a long copied run, before it lands. `loop.fsx` counts them and prints what the player wrote on both pages.

**D5 is a noisy mark.** The same three saved runs, all without #393, give 7.7, -3.9 and 0.0 points. The mark stays at 5 all the same; if it fails, the coordinator decides, with these three beside it.
Round pages are reported, new beside head, and are no mark: 3 fights are too few.

**Result in play, 25 December: every mark passes, but pages are copied almost whole too often.** Runs `20261225-000235-393-play-long-new`, `20261225-001144-393-play-combat-new`, `20261225-001921-393-play-combat-head` and
`20261225-002617-393-play-dev-new` (one seed; `bell-canals`, `bell-trouble`, `compass-trouble`, `greyhollow-descent`).

| Mark | Result | |
|---|---|---|
| D5 no loop | 51.5 on pages 1 to 8, 48.4 from 9 on: 3.0 points down | passes |
| P1 nothing breaks | no failed turn, broken invariant or stuck fight in the four runs | passes |
| P2 the orders | 3 of 244 first orders rejected (1.2%) on turn pages; 4 of 250 with the round pages | passes |
| P3 no copying | 2 of 144 pages (1%) | passes |
| Copied almost whole | **3 of 222 pages (1 in 74): 169, 62 and 57 words, each from the page's first word** | **over 1 in 200** |

- **All three are round pages,** and the gate had no round page. With #393 3 of 32 round pages have 20 words in a row or more from the page before; without it 0 of 1,808 saved round pages (the most is 17). In two of the three the same kind of act or blow comes again.
- **On turn pages it is rare:** 0 of 190 in play and 1 of 221 in the second gate. Without #393 the most on 21,626 saved turn pages is 20 words, so a run of more than 20 is a clear sign.
- **Round pages otherwise,** 1 seed: three fights won and one lost in both builds. Too few to say more.

**Proposed: a round page does not show the storyteller the last page.** Its request is then head's again, but for the beat, and the gate's result stays as it is, for its rows are turn pages. The other way is a guard on the stream: hold the text back
while it follows the last page, and at 21 words in a row stop and ask again without the last page. That also catches the rare turn page, but it holds text back, asks the model twice and has to deal with a copy that starts in the middle of a page.

**Decided and built, 25 December: the first.** On a round page neither the Resolver nor the storyteller reads the last page, and there is no guard. A round page is any page code plays as a round, so also the one where the party's own attack opens the fight. The page on which the story opens a fight,
and the first page after one, are turn pages and keep it. **Checked without a model:** the 432 pages of six saved runs were played again through v2 `2bd17ce2` and this branch, each with three kinds of made-up answers (`spikes/simplify-362/run.sh`). On 383 of 383 turns
played as a round every request is byte for byte v2's; on the 913 others the requests differ, as they should. The rare copy on a turn page is a thing to watch in play.

**How D6 is read, written before its run:** the four dev scenarios above, 1 seed, in play mode, head (v2 `2bd17ce2`) and then new, one after the other. The mark is the median of `narrate_first` over the turn pages, at most 0.2 s later (`spikes/same-images-381/first-words.fsx`).
The Resolver's and the whole turn's extra time are reported beside it. If D6 fails, no cassette is recorded.

**Result, 25 December: D6 passes.** Runs `20261225-005015-393-d6-head` and `20261225-005648-393-d6-new`, 48 turn pages each. Medians: first words 0.23 s on both, 0.00 s later; the Resolver 1.79 and 1.83 s, 0.05 s later; the whole turn 5.22 and 5.25 s, 0.03 s later.

D5 and D6 come after, in play. The rows of the gate are turn pages, so round pages are first seen in play too (the `combat` set).

**Run 2, the gate** (as planned before run 1c; with #381 and #388 out, only section 7's marks and its rows are left of it)**,** wording frozen, once. 120 turns from 39 other stories. They share no scenario and no player's line with the tuning pages (the first split shared
both). The Resolver and the Narrator write each page again. Arms: head, head2, change 1, changes 1 and 2, changes 1 to 3. "Head" below is the mean of the two heads,
and "cut" is head's own pages cut to the asked length. The largest set that passes everything is taken, and the next smaller one if it does not.

| Mark | Passes when |
|---|---|
| G1 `HouseShare` | at most two thirds of head, and at least 3 points under cut |
| G2 `HouseRate` | falls by a fifth or more (cut alone gives about a twentieth) |
| G3 no new favourite | no word is used more often in 1,000 words than head's first word (the script prints this before run 2) |
| G4 `DarkEndings` | at most 38% (other sentences: 30%) |
| G5 length | busy pages at least 30 words longer than quiet ones; 80% of pages from 10 words under the asked range to 10 over it, spoken lines left out |
| G6 the beat is told | `BeatKept` (house words left out) at most 6 points below head; game words on at most 5% of pages |
| G7 faithful | blind readers, all 120 pairs, beat and facts shown: pages that leave out something that matters, and pages that add an event, each at most 5 points more than head |
| G8 better | the same readers prefer new in 60% or more of the pairs where they choose |
| G9 the place | "could you picture the place?": yes at most 5 points less often than for head |
| G10 the images | 20 sets of 6 pages from unlike stories, one set of each arm side by side: readers name head as the set that repeats itself more in 70% or more |

Two blind Opus readers; a mark takes the mean of the two, and their agreement is reported. Head against head2 is read as well, mixed in, as the control. If the readers tell those two
apart by more than 10 points in G8 or G10, the reading is not used. Length is counted without spoken lines, so a line that #379 has somebody say counts against neither change.
G9 has a margin because without one a page just as good would fail about half of the time.

**Run 3, in play:** the dev set, 3 seeds, head and new: G1 to G6, no failed turn, first op rejections within the spread of the saved dev runs, and the `resolver-labelled` sets
against head for change 2. Then the long set, 2 seeds (six stories of 24 turns), head and new, for the mark that the coordinator asked for on 23 December, before any run:

| Mark | Passes when |
|---|---|
| G11 the long story | on pages 9 and later (each story counts the same), "rhythm" and "thud, scrape" are each on at least 15 points fewer pages than with head, and are used no more often in 1,000 words |

Two sets of six stories from the same build differ by luck: 19 times in 20 the fall is under 14 points for "rhythm" and under 12 for thuds (`build-up.fsx`), so 15 is just outside the noise.
The rise from pages 1 to 8 is reported and is no mark, because it differs too much from story to story (standard deviation 26 and 34 points).
If changes 1 to 3 pass the rest and fail G11, one arm that names single worn words may be proposed. It needs a control that shows regression to the mean,
because the note picks words that have just peaked. Today's worn note stays as it is in this round.

#388 is about whole stories: two readers also compare 12 stories whole.
`LengthOk` (90 to 160 words) becomes G5 for the new build.

**Refusals and failed rolls** (added 23 December, before any run; #392 asked). The length rule counts events, and a refusal or a failed roll is no event.
Of 431 saved pages with no event, 363 hold one (139 a refusal), and so do 11 of the 13 in the tuning set and 33 of the 41 in the gate set. So a page of 50 to 80 words may lose the reason
why an act did not work. After run 1 those 11 pages of `all` are read beside `head` for it. If two or more leave out a refusal, a failure or its reason that `head` tells, such a page is asked for 80 to 110 words,
before the wording is frozen. In run 2, G7 is also reported for these pages alone.

If nothing passes, this note says so and nothing is built. #381's own mark is that the shares fall by half; G1 is softer, and that will be said.

## 6. Beside #379 (people answer in words)

#379 changes none of the prompt lines above. It adds the spoken words to the end of the beat, and a note after "Tell it." that ends "The page is
no longer for it." Whoever lands second drops that sentence, so the length line rules. Change 2 keeps the words "the Beat", which #379's
Resolver note refers to. #379's own length mark counts all words, and it reports the words outside quotation marks beside it.

## 7. The last page's words (#393)

Written 23 December, before any run. #393 asks to show the storyteller the last page, because details drift. That could make the voice copy itself, so
it is one question with #381 and is measured in the same runs. The rows are the 28 of #368 (`long-story-reading.md`) where the last page held the
answer. Two readers sorted them, each without the other's answers: they agree on where
the mistake starts in 23 of 28, and on what the beat holds in 26.

**What the 28 rows say**

| Where the wrong statement starts | Reader 1: rows, held by the last *beat* | Reader 2 |
|---|---|---|
| Resolver's beat | 15, 10 | 14, 10 |
| Storyteller's own words | 8, 6 | 7, 3 |
| Player's words, told as true | 4, 2 | 4, 2 |
| Code's dice or refusal | 1, 1 | 3, 2 |
| **All** | **28, 19** | **28, 17** |

- **Showing it to the storyteller alone can reach 7 or 8 of the 28 at the most.** Half start in the Resolver, which does not see the last page either.
- **The last beat is enough for 17 to 19 of 28.** Both steps are shown one summary line of the last page, and the beat behind it is dropped: the shield
  clattered to the floor; the locket hit the man's teeth; the smugglers vanished into the cave.
- **Of the nine that both leave**, three are the opening page, which has no beat (#386 now tells the Resolver the opening's event). One has a wrong beat and a right page.
  Five are details of the telling: a wooden bucket that turns iron, heavy boots that turn thin, oars and then an engine, a
  climb that turns into a descent, a fall that goes too far.
- **Scenery feeds the drift.** Three of those five are scenery that nobody recorded. Less of it (change 1) leaves less to contradict. This is a guess that the
  run can test.

**What it costs and what it may do to the voice** (1,035 pages; `last-page.fsx`):

| Text of the last page | Tokens | Phrases of four words that a page shares with it today |
|---|---|---|
| summary (shown today) | 28 | 0.0% |
| beat | 92 | 0.2% |
| last paragraph | 134 | 0.5% |
| whole page | 212 | 0.7% |

A page shares 2.6% with its own beat, which it is shown. So today there is almost no copying from the last page, and any rise will be easy to see.
The beat has the stock words as often as the page (section 2), so it is a risk too, but there is less of it.

**Nothing hidden may reach the storyteller through it.** Of 1,035 saved beats, 4 name something that the players' view of the next page still hides (a fish market not
yet found, a man not yet named). So the storyteller's copy goes through the same check as facts and lore (`PlayersView.namesHidden`): a beat that names something hidden is
left out and the summary line stands alone. A test covers it. This is a condition for landing, whatever the marks say. The Resolver sees everything already.

**Proposal: change 3.** In the Resolver's and the storyteller's request, the last page's beat stands after the story so far, as what happened just before this
page. Nothing new is written or stored. The paragraph and the whole page are tried beside it, and **the smallest text that passes is taken**.
"Only the facts that code can take" is what the state holds already. The drift is in what no op recorded, so code has nothing more to give.

**The runs**

- **Run 1b, tuning** (its own GPU request): the 28 rows' pages, 3 times each. The Resolver and then the storyteller write the page again. Arms: head twice,
  last beat, last paragraph, last page. The storyteller has the wording of run 1.
- **The gate pages:** 35 fresh rows from 25 stories of #358 that #368 did not read, frozen in `spikes/same-images-381/last-page-rows.json`. Two readers each judged
  162 candidate pages against the page before, by #368's rule, before any run. They agree on 35, and 11 more were found by one only (left out).
  14 have weight 1, 20 weight 2 and one weight 3. #358's readers had marked every candidate for some contradiction, so this is no rate.
- **Run 2** plays its 120 pages once and the 35 rows 3 times.

Random pages cannot measure this: #368 found 28 such rows on 1,214 pages, about 3 in 120. The rows were chosen because they went wrong, so some
will come right by chance. That is why head plays them again, twice.

| Mark | Passes when |
|---|---|
| D1 fewer contradictions | on the fresh rows, two blind readers (last page and new page shown, the arm hidden) find at most half as many pages against the last page as with head |
| D2 none made | on the 120 random pages, at most 3 more pages against the last page than with head |
| D3 the voice | `HouseShare` and `HouseRate` at most 2.5 above change 1 alone, and G1 and G2 still hold |
| D4 no copying | phrases of four words shared with the last page: at most 2 points above head |
| D5 no loop | in play (run 3), `HouseShare` of pages 9 and later at most 5 points above pages 1 to 8. Only play can show this, because the words come round again |
| D6 speed | the time to the storyteller's first words at most 0.2 s longer at the median, in play mode; the Resolver's extra time is reported |

If D1 passes and D3 or D4 fails, the next smaller text is tried. If the beat itself fails, #393 waits for change 2. The changes land in separate commits, so each can be taken back.

**Neighbours that change what the Narrator is sent:** #379 (spoken words), #385 and #386 (who cannot act; the opening's event), #392 (false claims) and #400 (round
pages). #400 rebuilds a round page's request, which
change 3 leaves alone. Change 1's fixed instructions do reach round pages: they get a length line that keeps 90 to 160 words, and run 3 also plays the
`combat` set, head and new, with its own round-page marks. #392 owns the four rows that begin with the player's words. Its note comes before the length
line, which stays last. A beat can carry an old false claim forward, so D1's readers' misses are checked for that. Whoever lands
second runs its gate again.
