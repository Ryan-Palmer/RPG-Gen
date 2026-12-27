# Somebody who is already there arrives again (#493), and every talk page is built the same way (#497)

25 December 2026. Both were found by #481 (`night-reading.md`), on stories played before the storyteller read the last page (#393) and before a move to the same place told nothing (`c7686f26`).

## #493: is it still so? Written before the run

The two stories of the ticket are played on from their saved page 9, with the player's own lines of pages 10 to 12, 3 seeds each: 18 pages for each build (`evals/scenarios/arrive-493`).
**Old** is v2 `76b83b9a`, without both changes; **new** is v2 `80a0ee99`, with both. Eval mode, about 6 GPU minutes in all.

**The count, by two blind readers.** They get the page before and the page, not the build. A page counts when somebody whom the page before shows as here is told as coming: they step out, come into view, or their steps or light come nearer as something new. It does not count when the page
before has them on their way, when the page says that they had left or stood hidden, or when they only move or act where they already were.

**What it decides.** Cured: new has at most 2 of 18 pages and old at least 6 (the mean of the readers). Old under 6: the run cannot say, and the ticket stays open. New over 2: a design follows.

**Result, 25 December: much better, not cured.** Runs `20261225-030531-493-new` and `20261225-030956-493-old`, about 9 GPU minutes. Both readers marked the same pages.

| Build | Somebody arrives again | Turn pages | Round pages |
|---|---|---|---|
| old `76b83b9a` | 8 of 18 | 7 of 17 | 1 of 1 |
| new `80a0ee99` | **3 of 18** (the bar: 2) | 1 of 16 | 2 of 2 |

- **The split by kind of page was made after the result,** so it is a lead and no proof. The one turn page: the party goes to another place and the watchman's boots come after them, in the beat too.
- **Why a fight's first page:** since #393 a round page does not show the storyteller the last page, because 3 of 32 such pages copied it. So it does not know that the guard already stands there.
- **How often, on saved pages (no GPU):** one blind reader read the first round page of 36 fights that began on the page before (19 to 25 December). Somebody arrives again on 7; without the three pages from the two runs above, on 4 of 33.

**Proposed cure: one condition.** On the first round page of a fight that began on the page before, the storyteller reads the last page again (`Slice.narratorsState` in `Pipeline.fs`). All later rounds stay as they are.
None of the three copied pages was a first round: they were later rounds, 3 of 19. No first round of this kind (a fight begun on the page before) was in those runs, so copying has a mark of its own.

**Marks, before its run.** Those 36 pages are written again by the storyteller alone, twice on each build: 72 pages an arm, about 3 GPU minutes in eval mode. The beat and the dice are the saved ones. Two blind readers; the mean of the two counts.

| Mark | Passes when |
|---|---|
| A1 arrives again | new at most a third of today's; today under 8 of 72: the run cannot say |
| A2 copying | no page of the new arm has 20 words in a row or more from the page before |
| A3 the dice told right | pages that leave out or change what a turn did: new at most 3 more than today |

**Changed before the run, 25 December.** Four of the 36 pages are in a run that this build cannot read (a branch's event), so 32 remain. Each is told three times on each build: 96 pages an arm, about 5 GPU minutes. A1's floor stays 8 pages: today under 8 of 96 cannot say.
The dice of each turn are rebuilt from the page's saved rolls (`spikes/same-images-381/again.fsx`), the same for both arms.

**Result, 25 December: not landed. It cures the fault and fails the copy mark.** Run `20261225-045006-493-rows`, 96 pages an arm; the readers agree on 185 of 192.

| Mark | Today | New | |
|---|---|---|---|
| A1 arrives again (reader one, reader two) | 21, 25 | **4, 7** | passes: 5.5 of 23, a third allowed |
| A2 copying, 20 words or more | 0 | **1** | **fails**: 0 allowed |
| A3 the dice told wrong | 5, 5 | 7, 6 | passes: 1.5 more, 3 allowed |

- The copied page begins with the last sentence of the page before, 21 words. The mark was strict because later rounds copied whole pages, and it stays as it was written.
- The brief did not say whether a foe who is here and "lunges from the mist" arrives. Each reader set a rule of their own, the same for both arms.
- The code is out again. The script needs it: run it at `b2070e70`.

**Proposed next, not run:** say the fact and do not show the page. On such a round page the note says that the fight broke out on the last page and names who already stood there in plain view, from code. There is no page to copy from. It is a changed prompt line on the first rounds only.
The same rows and marks; today's 96 pages are saved and need no second run. About 2 GPU minutes.

## #497: every talk page is built the same way

**Offline, no GPU.** Two blind readers read 66 pairs of talk pages, each pair one after the other in a saved story, and said whether page two is built the same way as page one: the same kind of opening, the same order, the same kind of ending. They agree on 61.

| Pairs | Same shape (mean of the readers) | Page two opens on the surroundings |
|---|---|---|
| without the last page: #481's stories | 16.5 of 44 (38%) | 38% |
| without: `393-d6-head`, `493-old` | 2.5 of 6 | 1.5 of 6 |
| with the last page: #393's play runs, `493-new` | **8.5 of 16 (53%)** | 3% |

- **The last page does not cure it, and may make it worse.** It is no proof: 16 pairs from 10 stories, other scenarios, and pages that stand in two pairs. An earlier count by code said that it may help; that count only saw the openings on weather.
- **What it did cure is the opening on weather and a smell.** The pages now open on the player's question told again instead, and that is the new fixed shape: question, gesture, speech, a look away.
- **Why:** nothing in the request says where the spoken words go (#379's `lineNote` says only that they must be on the page). The middle and the end follow from the page's one speech, so the opening is the part that can change.

**Proposed cure: code picks where the speech stands.** When this page has a reply and the page before does not open with speech but has some, `lineNote` gets one sentence more: "Begin the page with these words." The next talk page is free again.
So a page never follows an ordinary talk page with the same opening. After a page that opens with speech the request says nothing, so that page may open with speech again; only step 2 can show it. No new call, no list of words, no choice for the model.

**Marks, before its run.** Two steps; the second only when the first passes.

1. **Rows, about 3 GPU minutes.** Page two of the 44 pairs of #481, written again by the storyteller alone: today, today once more (the noise), and new. All three read the last page.
2. **Play, about 18 GPU minutes.** `bell-eels`, `compass-market` and `compass-ferry`, one seed, today and new.

| Mark | Passes when |
|---|---|
| S1 same shape, rows | new at most half of the mean of the two today arms, and the two today arms differ by less than that drop |
| S2 the words | the reply stands on the page exactly on as many pages as today, at most one fewer |
| S3 clear | pages where a reader cannot tell who speaks, or what is answered: new at most 2 more than today |
| S4 copying | no page with 20 words in a row or more from the page before |
| S5 same shape, play | new at most half of today's, over all pairs of talk pages |

No page of the `compass` and `skirmish` cassettes meets either cure, so both replay as they are. #400 rebuilds a round page's request and must know of the first.

**Added before the run, 25 December, on the coordinator's word:** in both steps readers also count how often the page tells the player's question or act again, and where. It is reported and is no mark.
On 4 of the 44 rows play adds a note that the script leaves out in every arm (somebody joins, a look that found nothing). They stay in.

**Result, 25 December: not landed. The storyteller did not follow the sentence.** Run `20261225-044707-497-rows`, 44 pages an arm.

| | Today | Today again | New |
|---|---|---|---|
| Page opens with speech | 0 | 0 | 3 |
| of them, with this page's reply | | | **1** |
| Where the speech starts (median share of the page) | 0.52 | 0.52 | 0.49 |
| S2 the reply is there exactly | 44 | 44 | 44 |
| S4 20 words or more copied | 0 | 1 (53 words) | 0 |

- **The sentence stood in all 44 requests.** Two of the three pages that open with speech open with the speech of the *last* page: "these words" was read as the words on that page.
- **S1 and S3 were not read, nor was the question told again counted.** The new arm is built as today's on 41 of 44 pages by its opening, so readers would have measured noise. Step 2 was not played.
- **Today's build copies too:** one of 88 pages took 53 words from the page before. #393 lets the storyteller read the last page on every turn page, so this can happen in play now. No mark covers it.

**Proposed next, not run:** the same rule with the speaker's name, "Begin the page with {Name}'s words." The same rows and marks, today's 88 pages reused, about 1 GPU minute. If fewer than half of the pages open with the reply, wording is not the way, and the ticket goes back to the Backlog.

## The second forms, 25 December: marks before the run

Both pairs of sets have been used twice, so this run is tuning only. What passes then runs once on pages that nobody has used.

- **#493** (`Prompts.begunNote`): on the first round page of a fight that began on the last page, the round's note ends: "The fight broke out on the last page, which left {the foes} in plain view of the party. This page goes on from there." The foes are those standing in the fight's order. The last page is not shown.
  That it is true was read on the 32 pages: each last page ends with the foe in view.
- **#497** (`Prompts.lineNote`): the same rule, now "Begin the page with {Name}'s words."

**Tuning run, about 3 GPU minutes, new arms only:** `arrive` three times (96 pages), `talk` once (44 pages), beside today's saved pages of the first runs. Marks A1 to A3 and S1 to S4 as above, readers blind to the arm.
Before S1 to S4: at least 22 of the 44 new pages open with this page's reply, by code. Fewer, and #497 goes back to the Backlog with no third wording.

**Frozen for #497's one gate run:** `talk-2-rows.json`, 44 pages of other stories, at most two from one scenario, none with a page before that the tuning stories hold; drawn by a hash, read by nobody. Today twice and new once, marks S1 to S4.
**For #493 only 8 such pages are saved** (`arrive-2-rows.json`), too few for A1. If the tuning passes, new fights must be played first.

**Result, 25 December: both fail on the tuning pages. Neither gate was run.** Runs `20261225-064126-493-second` and `20261225-063840-497-second`, beside today's pages of the first runs. Two blind readers a set; the pairs of counts are reader one and reader two.

| Mark | Today | New | |
|---|---|---|---|
| A1 arrives again, of 96 | 25, 24 | **24, 22** | **fails**: a third allowed |
| A2 copying | 0 | 0 | passes |
| A3 the dice told wrong, of 96 | 5, 5 | 4, 4 | passes |
| Opens with this page's reply | 0 of 44 | 44 of 44 | passes: 22 needed |
| S1 same shape, of 44 | 15, 17 and 11, 13 | 0, 0 | passes |
| S2 the reply is there exactly | 44, 44 | 44 | passes |
| S3 unclear, of 44 | 0, 0 and 0, 0 | **6, 6** | **fails**: 2 more allowed |
| S4 copying | 0 and 1 | 0 | passes |

- **#493:** told that the foe stands in plain view, the storyteller still brings them out of the mist. Only the page itself helped, and it was copied.
- **#497:** the wording works, and the pages lose their one shape. S1 is won almost by the rule itself, as the page before never opens with speech.
  But on some pages the reply stands before what it answers or needs: a whistle not yet mended (`greyhollow-guide` 5), Hilde not yet at the cart (`greyhollow-sutler` 2), a talk not yet told (`bell-fishmarket` 12), a crash not yet heard (`compass-market` 10), and "it" or "the path" that nobody has named (`bell-eels` 12, `compass-ferry` 8). Each reader marked six: five the same, then `greyhollow-sutler` 2 by one and `bell-eels` 11 by the other.
- **The question told again:** on 35 and 34 of 44 pages today, nearly always at the opening; on 29 of 44 new pages, nearly always just after the reply. Both readers count the same.
- **A lead for #497, seen after the result:** only when the speaker also spoke on the last page. It would leave out some of these pages and not the others (Hanne Royd on `compass-ferry` 8 had spoken just before), so it would probably still miss S3.
- The code of the second forms is at `e03cb037`. `talk-2-rows.json` (44 pages) and `arrive-2-rows.json` (8) are unspent.

## 27 December

#493 counted on 210 saved pages since #393: 1 of 135 ordinary pages, 3 of 45 first pages of a fight, 0 of 30 later ones. Still parked: `known-already.md`.
