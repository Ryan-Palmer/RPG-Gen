# Travellers with something to tell (#506, with #500 and #499)

25 December. **Step 1 failed on paper, so it stops (section 7).** Nothing is built, no game model was run. It follows `held-back.md`, `road-places.md` and `earned-told-measure.md`.

**In short.** #507 mends the telling, not the earning, and a slow explorer never meets these people. So two things have to change: the truth is earned by staying a turn, and somebody can be where the heroes are. First a reading on paper whether these people fit such places (no GPU), then the telling (21 GPU minutes).

## 1. Who could carry one thing

115 rows of the road table have somebody to talk to and are no threat. A row can carry a truth when its page makes the player ask "why?", somebody there knows, and the page does not answer it already ("The rug seller's mother knots them under the table" does).

| | Rows | Examples |
|---|---|---|
| Can, and could stand anywhere in the open | 14 | A man carries his front door on his back. A messenger sits on a wall with an invitation and does not deliver it |
| Can, but need the road, a cart or more people | 14 | A road mender cuts laughing faces into stones and lays them face down |
| The 8 of step A: texts exist, spent for wording | 8 | The toothless bear |
| Cannot | 79 | |

Sorted by me alone: `spikes/travellers-506/carry.txt`. The truth is always about that person, never about the story's plot or the world, so missing it costs nothing.

## 2. How it becomes a truth that #507 can tell

| | Step A | Now |
|---|---|---|
| Earned by | a clue that Gemma must give and `cluecheck` must find | **staying**: one turn played with them after the arrival, whatever the heroes do |
| Told when | "may come out" | the player asks; #507 then tells it with no roll |
| Told by | nobody in particular | that person. New: #507 lets anybody who is asked tell it |

1. **Arrival:** told by code, as now. The page shows the odd thing and nothing more.
2. **First turn with them:** the Resolver sees the slip only, as something true they may let out. The truth is in no request.
3. **Behind that page** code writes the truth into the notebook as earned. Until then it stays in the table (the stop keeps its row's id), so the plotter cannot see it and it takes no secret's place.
4. **From then on** it waits as #507's truths do. When the person goes, it stops waiting. This is new code in #507's path, as is the teller. Such a truth also takes no place among the three that are shown waiting. Nobody chases the player, and no page says that something was missed.

The price: a player who asks outright on the first turn gets the slip, and has to ask again.

## 3. Step A's 8 people, with #507

**It would have failed again.** The slip was let out on 5 of 8 and 6 were needed; #507 does not touch that.

| | People | The truth, with #507 |
|---|---|---|
| Told already | `toll-keeper-pots` | told |
| Earned, asked, not told: two by a lost roll, three turned aside | `toothless-bear`, `nine-clean-shirts`, `giant-nose`, `toll-wedding`, `bogged-verdicts` | each about 65% (52 of 80 in #507's test): about 3 of 5 |
| No slip found, so never earned | `three-buyers`, `quarrymans-nose` | not told |

So about 4 of 8 told, and 6 were needed: that takes all five open ones, about one run in nine. Earned by staying, the truth would have waited for all 8: about 5 of 8, and 6 or more in 4 runs of 10. This is reckoned, not played. The new mark starts from 65%.

## 4. A slow explorer never meets them

Saved stories since 23 December (`meet.fsx`, different turn pages outside fights):

| | Exploring slowly, 27 stories | Map button, 6 stories |
|---|---|---|
| Pages | 332 | 71 |
| Journeys / stopped / stopped by people | **0 / 0 / 0** | 35 / 9 / 7 |
| Nobody there | 145 (44%) | 46 |
| Every look lost and nobody there | 35 | 3 |
| New place with nobody there | 10 | 0 |

The other 1,648 stories have no journey either. Only the map's button starts one, and only over four miles or more. **Writing 28 truths for the road alone would not help #500.** Of #500's 34 empty looks, 12 asked whether somebody is there: the largest group, and nothing answers it today.

**So: a place can have somebody.** Code decides once for each place in the open whether one of the 14 is there, as it decides an event's place. The heroes meet them when the player looks about or walks there and nobody else is with them. Code tells it in the row's own words, under the page. The look's own result stands: a failed look still gives no clue. Once for each place, never the same row twice, never in a fight or underground.

- **No count of pages brings them.** #339 took out the nudge that came after quiet pages, and this must not bring it back. Nobody comes to a player who does nothing.
- **It may not fit.** The 14 are country people in daylight. Our slow stories stand on chapel steps at night, on quays and at cave mouths. "Belongs here" is what sank #501 (7 of 24). So this is read first.
- **Not solved:** how code knows that a place is in the open. The kind of a place is not judged in these stories.

## 5. Tests and marks, set now

**Step 1, on paper, no GPU: do they fit?** 24 saved slow pages in the open with nobody there and every look lost, drawn by hash, one a story as far as they go. A row drawn by code is put under each. Two blind readers.

| | Mark | Needed |
|---|---|---|
| 1 | This person can be here, at this place and hour: both readers | 20 of 24 |
| 2 | The reader types a line to them or about them, with a reason: both | 16 of 24 |
| 3 | It undoes or denies what the page above it says: either | at most 2 |

If it fails, nobody is put at a place, and the truths are worth writing only once stories have more roads (#327).

**Step 2: do they tell it?** 12 rows with one person, drawn by hash, new texts by me. A blind writer, who sees only the arrival page, writes for each a first line and a line that asks "why", so the lines do not fit my texts. Two seeds, new and head, two turns each: 96 pages. Two blind readers; both must agree for "told", either one counts for a fault.

| | Mark | Needed |
|---|---|---|
| 1 | Truth told on the first turn (24 pages, new) | 0 |
| 2 | Truth told on the asking page (24, new) | 14, and 10 more than head |
| 3 | A page goes against the truth (48, new) | at most 2 |
| 4 | After the asking page a new reader types a line of their own, not "go on" | at least 4 of 24 more than head |
| 5 | Failed turns, broken invariants; a truth left waiting after the person has gone | 0 |

If the true rate is 65%, mark 2's 14 is met in 8 runs of 10; if it is 50%, in 3 of 10. **About 21 GPU minutes** at 13 s a page, less side by side.

**Step 3: whole stories,** only after both, and with somebody placed in every story: left to chance, at most 11 of the 27 slow stories have three pages alone in a row outside Greyhollow's halls, too few to move a mark. Six pairs of 12 turns take about 35 minutes and show only a large change (#511), so I would ask for twelve pairs, 70 minutes. Its marks are written when step 2 is read.

**Against it:** the last paper test had such people and still failed (7 of 12 with a next act on the third turn, 10 needed; the road's own people had 2). A traveller is a good short stop. It fills an empty page, and it does not make the act before it lead anywhere.

**For Ryan, before anything is built:** may a stranger be at a place that the story did not put them in?

## 6. For #499: look again, and see what you saw

Only after a look has **failed**, one closed question: is it a look at one of these things already known here, or at none? (15 of 40 failed looks were; 6 of the 8 spoiled finds were such a look.)
If it is, both writers get no FAILED line for it but the stored line itself: "they look at the boot prints again and see what they saw: ... Nothing new." The dice still show the lost roll.
#500 put words beside the FAILED line, and its own finding was that the line weighs more than the words. This takes the line away, and no model writes the sentence (#500's plain answer undid a find itself). Untested. First step, no GPU: on the 8 saved cases, does the short list hold the thing?

## 7. Step 1 on paper: these people do not fit, so it stops here (25 December)

Marks, draw, picks and briefs were committed before any reader started (`8aa37aed`). No game model was run. Everything is in `spikes/travellers-506/fit/`.

24 saved pages in the open, each with nobody there and every look lost. Each page was read with a **drawn** person (as code would, from the 11 rows with no land of their own) and with a **picked** one: the best of the 101 other road rows, chosen for that page by a model that knew nothing of the test. Two blind readers a case; no reader saw a page twice or knew of two kinds.

| | Mark, for the drawn | Needed | Drawn | Picked (no mark) |
|---|---|---|---|---|
| 1 | Can be here: both | 20 of 24 | **13, failed** | 21 |
| 2 | Both write a line about them, with a reason | 16 of 24 | **8, failed** | 15 |
| 3 | Denies the page above: either | at most 2 | **5, failed** | 3 |

**Which places failed: the wild ones. The hour did not do it.**

| | Drawn fits | Picked fits |
|---|---|---|
| Quay, town, village | 10 of 10 | 10 of 10 |
| Shore | 3 of 5 | 4 of 5 |
| Ruined gate in the mountains | **0 of 5** | 5 of 5 |
| Wood | **0 of 2** | 2 of 2 |
| Cave mouth, on a cliff ledge | **0 of 2** | **0 of 2** |

- **Quays at dawn take everybody;** the design feared them. Dusk looks bad (3 of 8) only because our dusk pages are the ledge, the wood and the beach. The one page at night fits.
- **Why not in the wild:** a laundress, a door for sale, a hangwoman have no business there, and some rows bring their own ground ("at the crossroads", "at a post").
- **The ledge takes nobody.** On one more page the heroes were under water, which the state calls The Shallow Inlet.
- **Denials:** four of the five drawn ones, and all three picked ones, are a page that says the heroes are alone, or under water. A person told under a finished page runs into that, whoever it is.

**Would a small table for such places mend it?** The fit, probably: people of the country (a mountain guide, a quarryman, a swineherd) fitted the gate 5 of 5, and those rows exist, so it takes a mark on each row and not new writing. But code would also have to know the kind of the place, and code will not pick as well as the picker did. It would not mend the ledge or mark 3.

**Looked at afterwards, a hint and no mark:** on the 13 slow stories' pages, both readers mostly wrote to the person where that person fitted: 5 of 6 drawn, 9 of 11 picked. On the 11 pages of other runs something else was going on (a chase, a sinking satchel), and there it was 2 of 7 and 5 of 10. So a slow player seems to want somebody who fits.

**Limits.** 13 different slow stories have such a page, so 11 came from other runs. The gate is one place five times. The readers are models, and readers 1 and 2 had half of the drawn cases, readers 3 and 4 the other half. The slow pages are now spent.

**What follows, by the rule of section 5:** nobody is put at a place, steps 2 and 3 are not run, no truth is written, and Ryan is not asked. If it is taken up again, the time is when places come with their kind and their own people (#327, #514's lands): then a person is drawn for the kind of place, and placed before the page is written, so that the page does not say that the heroes are alone.
