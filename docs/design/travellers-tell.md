# Travellers with something to tell (#506, with #500 and #499)

25 December. A design with marks, for a decision. Nothing is built, no model was run. It follows `held-back.md`, `road-places.md` and `earned-told-measure.md`.

**In short.** #507 mends the telling, not the earning, and a slow explorer never meets these people. So two things have to change: the truth is earned by staying a turn, and somebody can come by where the heroes are. Test the first alone (about 20 GPU minutes), and build the second only if it passes.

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
| Told by | nobody in particular | that person |

1. **Arrival:** told by code, as now. The page shows the odd thing and nothing more.
2. **First turn with them:** the Resolver sees the slip only, as something true they may let out. The truth is in no request.
3. **Behind that page** code writes the truth into the notebook as earned. Until then it stays in the table (the stop keeps its row's id), so the plotter cannot see it and it takes no secret's place.
4. **From then on** it waits as #507's truths do. When the person goes, it stops waiting. Nobody chases the player, and no page says that something was missed.

The price: a player who asks outright on the first turn gets the slip, and has to ask again.

## 3. Step A's 8 people, with #507

**Probably 4 or 5 told, and 6 were needed. So #507 alone would not have passed.**

| | People | With #507 |
|---|---|---|
| Told already | `toll-keeper-pots` | told |
| Earned, asked, not told: two by a lost roll, three turned aside | `toothless-bear`, `nine-clean-shirts`, `giant-nose`, `toll-wedding`, `bogged-verdicts` | each about 65% (52 of 80 in #507's test): about 3 of 5 |
| No slip found, so never earned | `three-buyers`, `quarrymans-nose` | not told |

Earned by staying, all 8 would have been asked for with the truth waiting: about 5 of 8, and 6 or more in 4 runs of 10. This is reckoned, not played. The old mark was set above what #507 gives, so the new one starts from 65%.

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

**So: somebody comes by.** When the heroes have been alone for three pages and the player looks or walks on, code may put one of the 14 there, told in the row's own words under the page. The look's own result stands: a failed look still gives no clue. They wait at that place and leave as road people do. At most one in ten pages, never the same row twice, never in a fight, with a danger near, or underground.
- 18 of the 27 slow stories have three such pages in a row. 7 of those are Greyhollow, mostly underground, so **about 11 of 27** could meet somebody.
- Not solved: how code knows that a place is in the open. The kind of a place is not judged in these stories. It takes one closed question or the place's own data.

## 5. Test and marks, set now

**Step A: do they tell it?** 12 of the 28 rows, drawn by hash, new texts by me. A blind writer, who sees only the arrival page, writes for each: a first line, and a line that asks "why". So the lines do not fit my texts. Two seeds, new and head, two turns each: 96 pages. Two blind readers; both must agree for "told", either one counts for a fault.

| | Mark | Needed |
|---|---|---|
| 1 | Truth told on the first turn (24 pages, new) | 0 |
| 2 | Truth told on the asking page (24, new) | 14, and 10 more than head |
| 3 | A page goes against the truth (48, new) | at most 2 |
| 4 | After the asking page a new reader types a line of their own, not "go on" | at least 4 of 24 more than head |
| 5 | Failed turns, broken invariants; a truth left waiting after the person has gone | 0 |

If the true rate is 65%, mark 2's 14 is met in 8 runs of 10; if it is 50%, in 3 of 10. **About 21 GPU minutes** at 13 s a page, less side by side. If a mark fails, it stops there.

**Step B: do slow stories get better?** Only after A, and after "somebody comes by" is built. Six slow stories, new and head, 12 turns: **about 35 minutes.** An act leads to nothing: 0.5 lower than head. Would play on: not lower. Contradiction: at most 0.5 higher. Somebody met in at least 3 of 6. Six pairs show only a large change (#511), so I would ask for twelve from the start: 70 minutes.

**Against it:** the last paper test had such people and still failed (7 of 12 with a next act on the third turn, 10 needed; the road's own people had 2). A traveller is a good short stop. It fills an empty page, and it does not make the act before it lead anywhere.

## 6. For #499: look again, and see what you saw

Only after a look has **failed**, one closed question: is it a look at one of these things already known here, or at none? (15 of 40 failed looks were; 6 of the 8 spoiled finds were such a look.)
If it is, both writers are not told "found nothing" but the stored line itself: "they look at the boot prints again and see what they saw: ... Nothing new." The dice still show the lost roll.
It differs from #500's failed wordings, which said in general that finds stay: here no failure is handed to the writers to act out. First step, no GPU: can the stored lines be offered as a short list on the 8 saved cases?
