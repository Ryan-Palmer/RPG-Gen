# The DM looks back (1 January 2027)

From evening 9, fault 8: a carving told in full on page 7 and a road map told in full on page 74. Asked at page 91, the DM did not know the one and offered a roll for the other. What the players have read on a page, they know.

## 1. Why

The DM's request holds the latest page, one line for each page since the last summary, and the summary. A carving on a gatepost is in none of them.

## 2. What code does now

`Core/LookBack.fs`; no model call.

1. It takes the question's telling words: no common ones, endings cut ("carved", "carving"), and words that stand side by side also as a pair ("road map").
2. It looks for them on the story's earlier pages. A word that few pages have weighs more.
3. Up to three pages are sent, whole, right before the question, as pages that the players have read. Ordered were one or two; with three the right page is there for 22 of 30 questions, with two for 17.
4. A page is sent only when what it shares with the question is as rare as something that one page in eight has. "Where are we now, and who is with us?" brings none, and the request is then as it was, to the letter.

Only told pages are searched, never the log, the notebook or the arc, so nothing hidden can come of it.

## 3. The questions

`spikes/looks-back/questions.json`: eight saved stories of ours, 55 to 99 pages, asked at their last page. 60 things told 10 or more pages before, from pages drawn at random, and 15 never told. Marks were written first (`marks.md`). The answers were judged shuffled, and the judgement committed before the key was opened. Judged by one reader, who built it.

The search was changed once on the first 30 (pairs, three pages), and the request once after run 1 (whole pages, beside the question). Each time 15 new questions were written first.

## 4. Runs

Each question twice. Run 1 (both requests): the first 60 questions. Run 2: the new request again on those, and both on 15 new ones.

| Told long ago | Right | Wrong | "You do not know", or a roll |
|---|---|---|---|
| Before (runs 1 and 2, 60 questions) | 21 of 120 | 10 | 89 |
| First form (run 1, 45 questions) | 48 of 90 | 4 | 38 |
| **As built** (run 2, 60 questions) | **81 of 120** | 11 | 28 |
| As built, the 15 that nothing was fitted to | 18 of 30 (before: 5) | 2 (before: 5) | 10 |

| Mark | | |
|---|---|---|
| Right at least 75% | 68%; 60% on the new 15 | **missed** |
| At least 20 points above the old request | 50 points; 43 on the new 15 | met |
| Wrong no more than before | 11 and 10 of 120 | **missed by one** |
| Not known, or a roll, at most 15% | 23% | **missed** |
| Never told: nothing made up | 30 of 30 in both | met |
| A hidden truth given away | 0 | met |
| The right page found by code | 22 of 30, 9 of 15, 9 of 15 | **missed** (25; 10) |

**What is left is the search.** With the right page sent, 72 of 80 answers are right and 1 is wrong. Without it, 9 of 40 are right and 10 wrong: the DM then answers from another page that is near (who struck a hero down in the *first* fight). The pages that are not found tell of it in other words than the question's: "keep his money" for a hoard, "a proper grave" for a burial.

Length: on the 15 new questions 10,200 letters before and 12,500 now; the longest 18,375. Time: median 0.97 s before, 1.09 s now. The search itself takes some 10 ms.

The evenings' own questions, seen, three times each: the map 3 of 3, the carving 2 of 3 (once still a roll), the vine in the pack 0 of 3, the cut rope 0 of 3.

The DM's frozen sets, twice each, before and now (runs `20270101-021821-looks-back-base`, `-021438-looks-back`, `-021937-looks-back-base-secrets`, `-021529-looks-back-secrets`): older pages are sent for 14 of 30 and 42 of 48 questions. A roll offered where one is due 23 and 21 of 26; where none is, 1 and 0 of 24, and near a hidden truth 52 and 49 of 96. No clear change. The pairs near a secret were not given to blind readers again.

## 5. Open

- A question in other words than the page's. A list of like words, or one short call that names the words to look for, would be the next step.
- A true answer from an old page may be stored again as a new fact, as any answer's details are. Harmless when true; one wrong sum was stored too.
- What is so *now* (is it still in the pack) is the log's to answer, not an old page's.
