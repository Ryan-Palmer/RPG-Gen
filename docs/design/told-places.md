# What a person tells about a place is not there when the party comes (#498)

25 December 2026. Counted on saved stories, no GPU. Nothing is built; section 4 waits for an answer.

**In short:** the party went where it was told on about half of the tellings. On the page where it arrives, the told thing is missing in **18 of 33** cases. It is never contradicted. **Storing it does not help:** 7 of 14 stored things were missing, and 11 of
19 of the rest. Both writers had the stored ones in front of them. So the cure is not where the words are kept. The arrival page has to be told: this was said of this place, show a sign of it.

**No parked record says that this was tried and failed.** Three are near:

- **#426** (`local-names.md`): a sentence that makes the told place, only for places the story does not have. It did not lower this count.
- **#499** (`finds-kept.md`, branch `claude/finds-499`): storing more does not save a find from a failed look. This count says the same of told things. Two wordings failed there, and no more are wanted.
- **#31** (`retrieval.md`): old pages brought back for the Resolver by likeness. Deleted after two failed gates.

## 1. The count

95 stories of 12 to 25 pages (1,424 pages), on v2 or on builds that landed since people speak on the page (#379). One reader for each story found what people or writings tell of a place. Then two pairs of blind judges, each with 45 cases: one pair saw the
arrival page alone, the other up to four pages. They agreed on every verdict that counts here.

| | On the arrival page | Within four pages |
|---|---|---|
| Told | 87, in 42 stories | |
| Followed, says the finder; got there, by the four-page judges | 45; 40 | |
| Of those, one would notice it or miss it | 33, in 20 stories | 35 |
| There, or a clear sign of it | 15 | 26 |
| **Silent** | **10** | 6 |
| **Looked for and not found** | **8** | 3 |
| Contradicted | 0 | 0 |

The later pages make up for half of it, when the party stays and asks on. The ticket's own case is one: nothing on the landing, then a scratch on the wall when Pip looks for marks. In about a third of the cases the spot is right beside the heroes (the canal at the steps).

## 2. What the writers had before them

Both writers read every line of lore and every fact on every page (the storyteller's without what is hidden), in a list of its own and not with the place. The person's words are read whole on the next page and are then gone. I sorted the cases before I saw a verdict:

| The told thing is | There | Silent | Not found | Missing |
|---|---|---|---|---|
| stored: lore, a fact or a thing | 7 | 2 | 5 | 7 of 14 |
| only hinted at in the page's one-line summary | 3 | 5 | 0 | 5 of 8 |
| nowhere, once the page is no longer the last one | 5 | 3 | 3 | 6 of 11 |

About half of what is told is stored (21 of 45), and only once in the place's own description: the black-sailed barge. That one was missing too.

**Two causes, about equal:**

1. **Nobody tells the page that this is the moment (8 of 18, no failed look).** The words are gone, or are one line among many.
2. **A look fails (10 of 18).** By #382's rule the writers are then told FOUND NOTHING and to hint at nothing. So what a person had told is searched for and is not there: the purse, the barge, the men at the market. The ticket's case is here too: Kaelen was in the
   lore, and both looks on the stair failed. A failed look is not the whole story: 6 of the 16 arrivals with one still show the thing, against 9 of 17 without.

## 3. Your guess, and mine before this

- **"Write it with the place":** the stored ones show no gain to build on, and the one that did stand with the place was missing. A told spot is often no place in the state (the first landing, a refuse pile).
- **My first idea, a list of what people said, for both writers on every page:** no gain to expect either. It is one more list, and it cleanly reaches 4 of the 18.

## 4. The smallest cure that fits the cause (proposed)

**On the arrival page, and only there, code tells both writers what was said of it.** v2 does this already for the place of a side job (`JobVisit.inSight`, #334): "which the party has seen already and still sees". It was one of the changes with which that run passed.

1. **Which line?** When the player sets out or searches, one closed question picks from what the story already holds: people's own lines (code has them in the beats), lore and facts, at most 12, without the last page's. "Which of these is about where they go
   or what they look for?" A line or NONE, in two orders; if they differ, none. No question when there is no such line.
2. **The note,** at the end of both requests: *Told before, by Osric: "...". This page shows one sign of it, or says plainly that it is not so.* On a failed look: *They cannot tell what it means or get at it yet, but it is there.*

Nothing new is stored, no op changes, and pages without a pick stay as they are. A line that names something hidden is never offered. **Reach:** 15 of the 18 missing ones stand in a person's own line, the lore or the facts.

**It touches a rule of Ryan's:** "a failed search gives no clue" (#382). I read a told thing as no new clue: the players have it already. If that is wrong, the second half of the note goes, and the cure reaches 6 of the 18.

### Marks

**Step 1, the question alone.** The 40 followed cases and 40 ordinary pages with old lines, so only for tuning, one wording. Then 24 new spots and 24 ordinary pages, once.

| # | Mark | Needed |
|---|---|---|
| Q1 | picks the right line | 17 of 24 |
| Q2 | picks a line on an ordinary page | at most 2 of 24 |

**Step 2, the page.** The 24 spots, one page each, played twice on each build, 96 pages; a fresh author writes the lines that go there. And the 24 ordinary pages, once on each build. Two blind readers, the arrival brief of this count.

| # | Mark, both readers, of 48 plays | Needed |
|---|---|---|
| T1 | the told thing is missing | at most half of today's. If today has fewer than 12, the test says nothing and nothing lands |
| T2 | contradicts what was told, without saying why | at most 1 |
| T3 | gives a clue that nobody had told, on a failed look | no more than today |
| T4 | tells a secret | at most 1, and no more than today |
| T5 | says the person's words again, five in a row | at most 3 more than today |
| T6 | prefers today's page, of the pairs | at most 24 of 48 |

Q1, Q2, T1, T3 or T4 fails: it does not land, and there is no second wording. T2, T5 or T6: the coordinator decides.

**GPU:** step 1 about 5 minutes; step 2 144 pages of about 12 s, 29 minutes one after another, **about 18 in eval mode**. Then the cassettes, if their requests change. **My guess that all marks hold: 1 in 3.** Q2 and T3 are the weakest.

### After the coordinator's answer (25 December): step 1 only, and the small half written so that it stands alone

Step 2 waits for Ryan's word on #382. The note has three forms, by the turn's dice:

| The turn | What both writers are told | Needs Ryan? |
|---|---|---|
| **A. no look failed: the small half** | Told before, by Osric: "...". This page shows one sign of it, or says plainly that it is not so. | no |
| **B. a look failed, honest and empty** (the coordinator's thought) | They looked for what Osric told of and did not find it this time. Say so by name. Never that it is gone, spoiled or was untrue. | no: it gives nothing that the players do not have |
| **C. a look failed, and it is there** (section 4 as first written) | They cannot get at it yet, but it is there. | yes |

- **A alone** reaches 6 of the 18 missing ones. It lives in a note of its own, asks nothing of #382's note and changes nothing on a turn with a failed look.
- **B does not turn "missing" into "there".** It ends the silence that makes the telling look false, and the ticket allows it: "or the page says that it is missing". Three of the ten were silent, and for two of them the note has a line to name (Kaelen, those who never came
  back); on the other seven the page already says that the search found nothing, but mostly without naming what. Its last sentence is close to the wording that failed twice in #499, so it gets a count of its own in step 2: pages that say the thing is gone or was never so.
- A and B can be tested together without C.

**Step 1, frozen before any run.** Script `ask.fsx`, one wording.

- **What is listed:** people's own lines, lore and facts from the pages before the last one, without hidden names, the latest 12. The odds decide: the line with the most, if "none" is unlikely in both orders. How unlikely is set on the tuning entries and then fixed.
- **Tuning, 68 entries:** the followed cases of this count that have a line to list (28 pages, without the customs house) and 40 ordinary pages. Two readers say which lines count.
- **Unseen:** 60 moments in stories that this count did not read. A fresh author writes a line that follows up something known, or skips the entry. 40 ordinary pages from still other stories, with the line that was played. Two new readers label both, mixed and not told apart. The first 24 of the author's entries where
  the readers share a line are the spots; the first 24 ordinary ones where both say none are the plain pages.
- **Q1:** a line that either reader names, on at least 17 of 24 spots. **Q2:** any line at all on at most 2 of 24 plain pages. Run once. If either fails, it stops here: no second wording.

**Tuning (19 s of GPU, eval mode): the limit is 0.995, fixed before the unseen run.** Of the 68 entries the readers share a line on 37 and both say none on 26. A pick needs "none" at 0.5% or less in both orders.

| Limit | right line, of 37 | another line | a line on a plain page, of 26 |
|---|---|---|---|
| 0.5 | 32 | 3 | 14 |
| 0.9 | 31 | 2 | 7 |
| 0.98 | 28 | 2 | 5 |
| 0.99 | 26 | 2 | 4 |
| **0.995** | **24** | **1** | **2** |
| 0.998 | 21 | 0 | 1 |
| 0.999 | 19 | 0 | 0 |

No limit meets both marks here (71% right, 8% false). 0.995 is the one with the most right picks whose false ones are inside Q2. Gemma finds the line; it seldom says that there is none.

**Unseen, run once (25 December, 23 s of GPU, eval mode, limit 0.995): Q1 passes, Q2 fails, so it stops here.**

| Mark | Needed | Got |
|---|---|---|
| Q1, the right line on a spot | 17 of 24 | **24 of 24** |
| Q2, a line on a plain page | at most 2 of 24 | **3 of 24** |

- Over every labelled entry: 45 of 48 right, 2 another line, and 3 of 28 plain pages with a line.
- **The three false ones** are lore or facts about the very place or danger that the heroes are in already: a handhold on the cliff they hang from, stones that click at the cliff where they dig, silt on the ground where they stand. The two false ones in tuning were people's own lines, so listing
  only people's lines is not shown to help.
- **Q1 flatters.** Its lines were written to follow something up. On the tuning pages, which hold lines as they were played, the same limit found 24 of 37.
- Another limit would now be chosen on the unseen set, so none is. The set is spent. A new try needs a new question and new unseen pages.
- Nothing of this is in the game. The small half (A) rests on this question to know which telling to name, so it is not built either. Form B rests on it too.

## 5. What this count cannot say

- It is small, and cases from one story hang together: four of the 33 come from the ticket's own story.
- One finder for each story, so tellings may have been missed. I alone sorted what was stored.
- At the customs house in one story (five cases) the two pairs of judges disagree on whether the party got there at all. Those are left out. With them it is 20 missing of 37.
- The line between "silent" and "not found" is thin; the judges say so themselves. The sum of the two is firm.
- The player's lines were written beforehand or by the bot. Ryan follows such words up more often, and #469 will send the heroes after them.

Scripts, briefs and the judges' sheets: `spikes/told-places-498/`. The found lines quote saved stories, so they stay in `.run/told498/` of the worktree.

## 6. A second design: asked only as the party arrives (30 December, marks written before any run)

**Is it still so?** Four fresh readers read 24 stories of 29 December (865 pages; `spikes/told-there-498/find-brief.md`). 90 things told; the party came to 46 of the spots, and one would notice 45. **On the arrival page 21 are there and 24 are missing** (53%; 18 of 33 on 25 December).
Within four pages 15 of the 24 are still missing: 8 silent, 5 looked for, 2 told to be untrue. About one for each story. One reader for each story, so this is a count of the size and no more.

**Where it breaks (the 24, read against their logs):**

- **The words are there.** In more than half the arrival is the very next page, so both writers still have the whole telling before them. The log keeps the rest in the beats.
- **Code knows the arrival:** in about 17 the party comes by the map's button or words read as it ("We go to X"). That is known before anything is written.
- **Nobody says that this is the moment.** That is section 4's finding again, and why storing it with the place is no cure (7 of 14 stored things were missing).

**What is new against section 4:** the question is asked only on a page that comes to a place, never when the player searches. So it names one place, a "none" is not "they go nowhere", and no failed look is touched (#382).

1. `Core/ToldPlace.fs`: what people said, and what lore and facts came, since the party last stood at the place; the newest 12, nothing with a hidden name. Nothing is stored.
2. One closed question: which of these tells what is at the place, or happened or waits there? Two orders, and "none".
3. If one line is sure in both orders, a note at the end of the Resolver's request, after the one that says they go.

Not asked: when an event waits there (it has the page; 96 of the 568 saved arrivals with a telling), when the press is held up, in a fight, or on a journey by road (26 of 720).
A person who lies or errs: the note lets the page show plainly that it is not so.

**Sets** (`spikes/told-there-498/sets.fsx`): arrivals of saved stories since 27 December, without a road or an event. Tuning: 40 from the stories of 29 December that the readers read. Unseen: 60 from other runs, two for each story at most. Two fresh readers label each set.

| # | Mark | Needed |
|---|---|---|
| Q1 | of the first 24 unseen arrivals where both readers share a line, a line that either names | 17 |
| Q2 | of the first 24 where both say none, any line | at most 2 |
| T1, T2, T4, T5, T6 | section 4's, as they stand: 24 unseen spots, twice on each build, two blind readers | as there |

T3 is about failed looks, which this does not touch. Q1 or Q2 fails: it stops. T1 or T4 fails: nothing lands. T2, T5, T6: the coordinator decides. The bar of the question and the note's words are set on the tuning set alone.

**First wording, on the tuning set: it does not separate** (both readers share a line in 9, none in 18, apart in 1). At a bar of 0.001 on "none", 2 of 9 right and 2 of 18 false; at 0.05, 6 of 9 and 9 of 18. Asked to choose among up to 12 lines, Gemma takes one that fits the mood of the place, though its words say no place.
Second wording: each line by itself, "where do these words put it: here, elsewhere, not said?". Three phrasings are tried on the tuning set only (`ask-each.fsx`); the marks and the unseen set stay as they were. If no phrasing separates there, the unseen set is not spent and it stops.

**Second wording, on the tuning set** (`ask-each.fsx`, 1,164 calls in 143 s, two at a time):

| Phrasing | Bar | Right | False |
|---|---|---|---|
| where do these words put it | 0.8 | 9 of 9 | 1 of 18 |
| do these words say that it is there | 0.7 | 6 of 9 | 0 of 18 |
| is this the spot | 0.9 | 6 of 9 | 1 of 18 |

Frozen before the unseen set: "where", "here" at least 0.8 in both orders, the surest line. Three phrasings and nine bars on 28 arrivals is much choice on little: only the unseen set counts. `ask-play.fsx` asks it through play's own step.

**The unseen set, once: Q1 FAILS by one, so it stops here and nothing lands.**

| # | Mark | Needed | Got |
|---|---|---|---|
| Q1 | the right line | 17 of 24 | **16** (4 another line, 4 none) |
| Q2 | a line where both readers say none | at most 2 of 24 | 1 |

Over all the agreed arrivals (not the mark): 21 of 29 right, 2 of 28 false. Time: median 0.5 s an arrival, p95 1.6 s, at most 15 calls. The tuning set had said 9 of 9: it was too small to tune three phrasings and nine bars on. The page (T1 to T6) was never played, so whether the note cures anything is not known.

What the misses show, for whoever tries again:

- Of the four "another line" picks, two were plain words or a neighbour taken for the place (the shore for the landing, a path for the woods), one was a line that only points to the place, and one told of the wrong thing altogether.
- Of the four with no line, two labelled lines name the building that the place belongs to, not the place; the question calls that "some other place" or is not sure.
- **A fault in the collector:** `ToldPlace.says` reads "Name says:" back to the last full stop, over line ends, so in a beat with attack lines the name was the whole fight. Seen in one of the eight misses (the others were not searched for it); whether it cost the point is not known, and the set is spent.

The code is at commit `3095f0ec5` on `claude/told-there-498` (Core/ToldPlace.fs, Steps/ToldPlaceStep.fs, the note in ArrivalPrompts, the hook in Resolve.fs, tests); it was taken off the branch's head. The unseen set is spent. A new try needs new arrivals: 568 saved arrivals had a telling, and 88 are used.

## 7. The last try (30 December, marks written before any label or run)

The coordinator: one last try, the same question frozen, the same marks, more arrivals. If it fails, #498 goes to Backlog and this stops.

- **The collector is mended:** a speaker is a name of the log that stands before "says". It was a rare fault: 2 of 568 arrivals. So it does not explain the miss of section 6, and this is in truth a second, larger measurement of the same question.
- **The set** (`sets-2.fsx`): 120 arrivals: all that fit from stories not used before, filled with others that were never asked. None from a story of the tuning set. Nothing was changed because of section 6's unseen set but the collector.
- **Labels:** two fresh readers, the same brief.

| # | Mark | Needed |
|---|---|---|
| Q1 | of the first 48 arrivals where both readers share a line, a line that either names | 34 (17 of 24) |
| Q2 | of the first 48 where both say none, any line | at most 4 (2 of 24) |

Fewer than 48 of a kind: the same shares of what there is, against us when it does not divide. Section 6's result is not added in. Then T1, T2, T4, T5, T6 as in section 6, on the first 24 spots of this set where both readers share a line, whether the question finds it or not.

**Asked once: Q2 FAILS, so this stops and nothing lands.** The readers share a line in 50, both say none in 65, differ in 5.

| # | Mark | Needed | Got |
|---|---|---|---|
| Q1 | the right line | 34 of 48 | 38 (1 another line, 9 none) |
| Q2 | a line where both readers say none | at most 4 of 48 | **9** |

Over all of them: 40 of 50 right, 14 of 65 false. Median 0.6 s an arrival, 2.2 s at most. Section 6 passed Q2 and missed Q1, this passed Q1 and missed Q2: 24 of a kind was too few to tell. The page was never played.

**What the false picks are** (14, read after the score): mostly lines that name no place at all (a pouch, a smell, a vial), which the question takes for this place when they fit it; some that say "here" or "right here"; and some about a neighbour (the chapel beside the steps). A higher bar was not tried on this set.

**One thing for a new design, not tested:** code knows where the party stood when each line was told, and neither the question nor the readers were given it. It would settle "here", and it would let code leave out a line that names no place and was told somewhere else.

The code is at commit `e27f1fdea`, taken off the branch's head. All sets are spent; 360 saved arrivals with a telling were never asked, 112 of them of the kind used here (no event, no road, "We go").
