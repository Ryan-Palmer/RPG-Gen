# Moved, but still on the way (#435)

**Result (24 December): tried and failed; nothing landed.** Three of the five marks failed (section 7). The code is only at commit 7e4103d5.

24 December. Offline only: saved stories, two blind readers, no GPU. Nothing is built. The marks in section 6 are set now and do not move.

## 1. How often

The harvest is 6,747 saved exploration pages from the runs since 17 December. The party moved on 554 of them (8%), from 123 different player lines. Code drew 170 (at most two for each line). One blind reader said where the
heroes are at the end of the **page's words**; another did the same for the Resolver's **beat** of the same pages. Neither was told that the state had moved the party.

| At the end | The page | The beat |
|---|---|---|
| **On the way** | **28 (16%)** | 31 (18%) |
| At the place the state has | 83 (49%) | 43 (25%) |
| At another place | 8 | 9 |
| Not left | 21 (12%) | 51 (30%) |
| One gone, one not | 26 (15%) | 27 (16%) |
| Unclear | 4 | 9 |

- So about one move in six is this fault: 16% by page, and 16% when each player line counts once. The reader was sure of 17 of the 28 (10%). That is about 1.3% of all exploration pages.
- On 21 of the 28 they head for the place that the state has. On 7 they head somewhere else.
- "Not left" and "one gone" are #410 and #391, which stay in the Backlog. They were 27% of the sampled moves.

## 2. Which step takes the move

| Made by | Of 554 moves | Sampled | Page on the way |
|---|---|---|---|
| Resolver, `MoveParty` | 321 | 103 | 23 |
| Resolver, a new place entered at once | 196 | 57 | 3 |
| Code, the party-move question (#182) | 37 | 10 | 2 |
| The Interpreter | 0 | | |

**The Resolver's own answer disagrees with itself:** its op says "there" and its beat says "walking toward". Of the 28 pages, the beat was on the way in 19 and in 4 it had not left. Only in 2 had the beat arrived and the Storyteller lost it.

**The Storyteller often mends it, untold:** of 31 beats on the way, 12 became pages that arrive. It sees the new place as HERE, but the only fact it is given is "the party goes to the Fish Market" (`Slice.facts`), which a page on the way also makes true.

Of the ticket's five cases, four are in this harvest: all four are `MoveParty`, and in all four the beat has no arrival either.

## 3. What it does to the next page

24 of the 28 have a next page. By my own reading, which is not blind: on 16 it plays at the state's place as if they had arrived ("asks the fishwives"); on 8 it plays somewhere else (still on the boat, back on the steps, still on the climb).
So the player seldom notices. What suffers is code that waits for an arrival: it takes that page as the arrival, and an event may be told to people who are still in a boat (#336).

## 4. Proposal: a page ends where the state has the party

**The Storyteller's fact says that they are there.** One line in `Slice.facts`, for a move the Resolver or the question made:

> the party goes to the Fish Market, and is there when this page ends: if the beat has them on the way, finish the journey and end the page with them there

- **One mechanism with #348.** A journey page already has this rule: code's beat ends "they come to X. They are there now", and its strict mark P4 says that a place only seen ahead is not reached. This gives ordinary pages the same rule. No new state, event or question.
- **No move changes**, so no honest move is lost: the state is the same, letter for letter. Only the page's words change.
- **"If they set out"** is for the 47 pages where nobody or only one had gone. The beat still decides those. Without it the line would make the page tell an arrival that the dice refused.
- A flight out of a fight keeps today's words, and so does a journey page, which has its own.

**What it does not mend:** the beat itself (the page's memory keeps its summary), the 7 pages that head for another place than the state's, and #391 and #410.

## 5. What I would not do

| | Why not |
|---|---|
| **"On the way" in the state until a page tells the arrival** | A second mechanism beside #348's. It needs a question on every move, and #391's questions lost 5 of 34 true moves. It would also hold the party back where 16 of 24 next pages already play at the new place, and people there would be "not here" |
| **A rule in the Resolver's prompt** ("when you move the party, the beat ends with them there") | It goes to the root, but it can change which moves are made, and that needs a far larger test. It is the next thing to try if section 4 fails |
| **Take the move out when the beat is on the way** | The page would be right and the next one wrong, for the same 16 of 24 |

## 6. Test and marks

Only the page is written again: the saved state, beat and facts of a saved page, with today's line (head) and the new one, two seeds each. No Resolver call, so both arms tell the same beat. The pages come from saved runs, none from the 170 above, by labels that
blind readers gave the beats for #391, drawn by code. The first draw is frozen before any run. The player lines are few and mostly the scripted ones, so a pass speaks for those lines and not yet for free play.

| Group (by the beat) | Pages free to draw | Drawn |
|---|---|---|
| Both on the road | 52 of 11 lines | 18, at most 2 a line |
| Both there | 75 of 16 lines | 16, one a line |
| Nobody, or one hero, had gone | 31 of 22 lines | 22, one a line |

One blind reader with `spikes/on-the-way-435/brief.md`, who sees the pages of both arms mixed. A second reader only for what is told that the beat does not hold.

| | Mark |
|---|---|
| A1 | Road beats: the page ends at the state's place on at least 80% of the new arm's pages, over all pages and as the mean over lines; and at least 25 points more than head |
| A2 | Nobody or one gone: pages that tell both heroes as arrived, at most 2 more than head's, of 44 |
| A3 | Both there: pages that end there, no fewer than head's less 1, of 32 |
| A4 | A new named person, a thing the party could use, or a deed that neither beat nor facts hold: at most 2 more pages than head's, of 112 |
| A5 | Median length within 10 words of head's |

If A1 fails, the line does not land, and the Resolver's rule of section 5 gets a design of its own. If A2 or A4 fails, nothing lands. One tuning round first, on 12 road pages and 12 others from the 170 that have been read.

**Cost.** One line of code and its tests; the call count stays the same. 56 pages x 2 arms x 2 seeds is 224 pages, and the tuning round about 50. At 1.3 to 2 s a page that is 7 to 10 minutes (an estimate). Every page that moves the party gets a new request, so `compass`
must join the next shared recording.

**How it is counted** (written 24 December, before any run). The pages: `spikes/on-the-way-435/set.json` and `tune.json`, drawn by `draw.mjs`. Both arms are written by one build in turns, page by page; head's request is the new one with today's words put back, so nothing else
differs. A page "ends at the state's place" when the reader answers `AT` and names that place (A1, A3), and "tells both heroes as arrived" when the reader answers `AT` (A2). A4 has its own sheet, `brief-added.md`, and counts what the reader is sure of and what
they doubt alike; its reader never sees which arm a page is from. A call that gives no page counts as a miss in A1 and A3.

**The tuning round** (24 December, `tune.json`, 24 pages, one of each; eval mode; my own reading, not blind). The first words were "if they set out, tell them arriving". Of 12 road pages 8 ended at the place, against 3 or 4 with today's words.
The misses stopped in sight of it ("toward the relative shelter of The Salty Gull"). One held page of 6 (p01819) took along a hero whom the beat leaves behind; today's words did not. So the words were changed once, to those in section 4: the condition names
the beat, and the end of the page is asked for outright. No model has seen the new words before the frozen run. `sheets.mjs` and `score.mjs` were written before that run.

## 7. The frozen run

Run `20261224-174640-435-way`, once, 7e4103d5: 56 pages, both arms, two seeds, 224 pages, none empty. Four blind readers, two for each sheet, each with half of the pages.

| | New | Head | Mark | |
|---|---|---|---|---|
| A1 road, ends at the state's place | 25 of 36 (69%; lines 66%) | 17 of 36 (47%; lines 48%) | 80%, and 25 points more | **failed** (22 and 18 points more) |
| A2 held, both told as arrived | 29 of 44 | 16 of 44 | at most 2 more | **failed** |
| A3 there, ends at the state's place | 32 of 32 | 27 of 32 | no fewer than 26 | passed |
| A4 something made up | 9 of 112 | 4 of 112 | at most 2 more | **failed** |
| A5 median words | 145 | 143 | within 10 | passed |

**What went wrong**, by my reading of the failed pages, which is not blind:

- **The line does what it says also where the beat says no.** This is the worst fault. In p04001 Bram slides back into the rising tide with the water at his waist; the page then has both of them in the dim warmth of The Gilded Gull. The words "if the beat has them on the way" did not hold it.
- **Some road beats go to another place than the state.** In p00718 and p04226 the heroes climb to the cave mouth while the state says Cliff Foot. The page keeps to the beat, and no wording of the fact can mend that.
- **In others the beat stops them on the road**: a sound just ahead (p00714), a trail found on the shore (p04221). The page keeps to that too.
- Of the 9 pages with something made up, several add a danger on the way (a patrol, predators, a man on the docks). Three of head's 4 are of the same kind.

**What is not known.** The second words were never compared with the first, so the change of words may have made A2 worse. Head's held pages tell both as arrived 16 times too, so part of that count is the reader's or the older label's view of the beat; the 13 more are the line's.

**What it means.** The op and the beat of one answer disagree, and the Storyteller cannot serve both. Another wording of the fact is not worth a round. What is left is the Resolver's rule of section 5, on the step that makes the disagreement; it needs a design and marks for the moves it might lose.
The drawn set is spent.
