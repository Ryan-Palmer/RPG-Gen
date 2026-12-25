# The state follows the finished page (#384, #391, #410, #435, #502; blocks #469)

25 December. A count and a design for the coordinator. No model asked, nothing built. **Advice: ask the question alone, once. Nothing found kills the idea, but of the 85 pages where page and state disagree it mends 22, or 35 with a second step.**

`state-place.md` (24 December) advised against this same idea. Its numbers stand, but it read only pages where the state **moved** the party. Whole stories show another fault, which it did not count: once wrong, the state stays wrong, because nothing asks again.

## 1. The count

12 whole stories by the player-bot, of 24 and 25 December, 25 pages each. Two blind readers said where each hero is as every page ends. They never saw the state's place. They agree on 571 of 600; 19 pages are left out. (`spikes/where-they-are/`)

| As the page ends, 281 pages | Pages | Of these, truly elsewhere |
|---|---|---|
| Page and state agree | 196 | |
| All at another place that the state knows | 37 | **22**, in 7 stretches |
| All at a place that the state does not have | 17 | **13**, in 3 stretches |
| Parted | 26 | one hero is at the state's place on all 26 |
| On the way | 5 | |

"Truly elsewhere" is my own grade: 35 pages (12%), in 7 of the 12 stories. The other 19 are a step away in the same scene, such as the chapel's doors above the steps.

- **It grows.** Page and state disagree on 3 of 48 pages in turns 1 to 4, and on 19 of 39 in turns 21 to 24. Short scripted stories hide it.
- **It lasts.** 80 of the 85 pages are pages where the state made no move. Of the 35, 16 follow an earlier wrong move (one of them for 10 pages) and 19 a move that the state missed (#384).
- **On move pages the earlier count holds:** of 136 scripted moves 35 are on the way and 12 elsewhere. Most on the way come true by themselves.
- **#469's first probe:** of its 7 clashes its own page puts 2 down to a wrong place in the state (cards 5 and 20) and 2 to an event that the page had already told. So a right place alone would not have saved that probe.

## 2. What it costs on the pages after

| | After or on a wrong page | After or on a right page |
|---|---|---|
| The next page puts them somewhere with no way told (both readers) | 5 of 81 | 1 of 190 |
| The check before the picture let in the look of the state's place | 26 of 26 truly elsewhere | as it should |
| Things and people stored at the state's place | 5, on 5 of the 35 pages | |
| An order refused | 2 of 85 | 1 of 196 |

So a reader seldom stumbles over it. The harm is mostly unseen: the wrong picture, finds left in the wrong place, the map, and every rule that waits for a place, which is what #469 needs.

## 3. A question that is always right

| | Pages of the 35 + 31 | |
|---|---|---|
| At another known place | 22 | **mended** by the answer alone |
| At a place the state lacks | 13 | mended only if code also makes the place (one more call, which exists) |
| Parted | 26 | **not mended.** The party has one place. Ryan's choice, as `state-place.md` says |
| On the way | 5 | nothing moves; an event waits |

By ticket: #384 and the lasting part of #410, yes. #435, only as a hold. #502, only with the second step. #391, no. These are counts on fixed pages. A state that is put right also changes the next page, and only played stories show that.

## 4. The smallest design

At the start of the plot step, after a turn page (not a fight's round, not a journey that code tells):

1. **"When this page ends, are the heroes at X?"** X is the state's place. The words are those of #469 C (`ArcPrompts.thereQuestion`), letter for letter, both orders. "In it or right at it" counts as there, so the 19 near pages should change nothing. **#469 uses this same answer to hold its event: one question, two uses.**
2. **Only on a sure NO** (0.90 in both orders): **"Where are the heroes when this page ends?"** A closed choice: up to five known places (those that the page names, the ways out of X, the place they last left), or *on the way*, or *not together*, or *a place not named here*.
3. **Only a sure known place** changes anything: a new event, `PartyFound`, puts the party there. It is not a journey, so no road, chapter or time comes with it. Every other answer changes nothing.

A second step, only if the first passes: "a place not named here" makes the place with today's `newplace` call. If all of it passes, today's three move questions on the beat (#182, #188) can go, so the number of nets does not grow.

## 5. What speaks against it

- **The next steps need the place soon.** Not a problem. The summary and the picture are made from the plan before the question, as today, so the first wrong page keeps its wrong picture. The plot step runs last, and the next turn already waits for it.
- **A wrong reading undoes a true move.** The real danger: 234 of the 269 pages after the opening should stay as they are, so 3 wrong moves in 100 would spoil 7 pages to mend 22. But it is asked again after the next page, so an error lasts about one page and not ten.
- **Gemma may not read it well.** #336 asked nearly this on 27 pages: a wrong yes on 2 of 6, a wrong no on 3 of 21. At 0.90 in both orders it is not known.
- **It is late by one page**, always.

## 6. The question alone: marks and GPU

**First wait for #469 C's second probe** (its own 6 minutes): it measures question 1. If its Q1 mark fails, stop here at no cost.

The set: the 269 judged pages after the openings, and 150 fresh pages (turns 9 to 33 of six older bot stories that nobody has read for this), labelled by two blind readers before the run. One round, no rewording. I have read about ten of the 269, so the fresh pages are also given alone, and N1 must hold on them too.

| | Mark | On the 269 |
|---|---|---|
| **N1, the harm** | Pages that should stay (agree, near, parted, on the way) and the party is moved to a place that is not the readers' | at most 2%: **4 of 234** |
| N2 | Truly elsewhere at a known place: put right | at least 14 of 22, and in at least 5 of the 7 stretches |
| N3, for #469 | Called "there" when all are elsewhere or on the way | at most 3 of 40 |
| N4, for #469 | Called "there" when page and state agree | at least 80% of 184 |

If N1 fails, it is parked. If only N2 fails, question 1 stays as #469's hold and the state is not changed.

**GPU: 6 minutes** in eval mode (about 1,050 short calls). My guess at the odds: N1 1 in 2, N2 1 in 2, N3 with N4 1 in 3.

If it passes, played stories come next: the three samples, two seeds, 24 turns, with today's build beside it, about 70 minutes. Its mark would be section 1's count: truly elsewhere on at most half as many pages.

**Limits.** 12 stories from 3 openings; the 22 pages are 7 stretches, and one of them is 10 pages. The readers are models of one kind. Near and far are my grade alone.
