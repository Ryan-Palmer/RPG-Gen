# The Resolver names the place first (#435, with #384, #391, #410)

25 December. No model asked, nothing built. **The Storyteller is not where it goes wrong: the Resolver's answer is. Advice: the Resolver names where the party ends the page before it writes the beat, and that answer is the move. Measure it alone first, 4 minutes. Even done perfectly it reaches 39 of the 85 wrong pages, and 26 of those only if it also names places that the story does not have yet.**

## 1. At which step do they go wrong?

80 of the 85 wrong pages of `page-place.md` only carry on an earlier fault. So I went back to the page where each stretch of wrong pages begins: 15 in those 12 stories, and 21 in the six soak stories (87 more pages). A blind reader said where the Resolver's beat leaves each hero, on these 36 pages and 31 right ones, mixed (`spikes/place-first-435/`). What the finished pages say is from the two earlier blind readers.

| The stretch begins with | Stretches | Pages, of the 85 | Pages, of the 87 |
|---|---|---|---|
| **The beat takes both heroes away, no order** ("They reach the edge of the Fish Market") | 8 | 24 | 14 |
| **An order that the beat does not bear out**: nobody went, one went, or they go somewhere else | 13 | 20 | 28 |
| **The beat takes one hero away**, rightly no order | 6 | 22 | 11 |
| No step moves them; the words drift ("stay clear of this pier") | 6 | 13 | 31 |
| **The Storyteller moves them, the beat had not** | 3 | 6 | 3 |

- **So both of your two cases are real, but very unequal:** the Storyteller alone starts 3 of 36.
- **On the 8 pages with no order, the Resolver never wrote one.** None was dropped or refused, in the first answers before a repair too, and today's move question was not asked: it needs a sign of a move in the orders.
- **The rehearsal is of the first kind.** On its page 9 the beat reaches the Fish Market, a known place. The answer has no move, and it puts the children it makes *at the fish market*. Code could see that clash, but it is rare: 4 pages in the 18 stories, 1 of them a true sign.

- **The 13 orders:** nobody went on 3, one hero went on 5, and on 5 both were on the way or going somewhere else. Two of the 13 came only with the repair of an answer that had no move.
- **The heroes part at the start of 11 of the 36** (6 with no order, 5 with one).

One reader, who was unsure on 15 of the 36. On the 24 right pages without a move that reader had both heroes stay every time, so they do not see moves that are not there. The class "Storyteller" against "drift" is my own cut, not blind.

## 2. What this rules out

**Telling the Storyteller the place in a plain line.** It starts 3 of 36. "Do not leave this place without an order" would have to work against the beat on the 14 pages where the beat has taken one or both away, and the Storyteller cannot serve both. A line of the other kind, "they are there", was tried: it also told heroes as arrived whom the beat had left behind (`on-the-way.md` section 7).

**A place named after the beat, with code putting the orders right by it.** This was my first choice and yours, and the old counts speak against it. The beat stops before the page does. On 12 of 71 moves where the party really is there on the page, the beat had nobody leave (`state-place.md`). So even an answer that read its own beat perfectly would take out about 1 true move in 6. The limit has been 1 in 20. The 7 right moves in my own set say the same: the beat had arrived on 2, was on the way on 4 and had not left on 1.

**A repair when the two differ.** It costs about 4 s and asks the same step again. It is not needed if there is only one answer.

## 3. The shape

**One new field, first in the Resolver's answer; the party's move order goes.**

`Ends`, a closed choice made by code for each page: *still at Saint Orla's Steps* / each known place that can be reached / *a new place* / *on the way* / *not together*.

The prompt, in place of today's lines on moving the party: *First choose where the party is when this page ends. Then write the Beat so that it ends there: if they set out for a place and nothing stops them, they arrive.*

| Ends | What code does |
|---|---|
| Still here | no move |
| A known place | moves the party there, by today's rules |
| A new place | enters the place that the answer makes; if it made none, today's small call for a new place |
| On the way | no move; `Ends` is asked again on the next page. Only for when something stops them |
| Not together | no move |

- **The order and the place cannot disagree:** they are one answer. Only the beat can still disagree, and it is written after.
- **It is asked on every page.** A story that is wrong gets a new chance each time, from a step that sees the state and the last pages.
- **It is less, not more:** `MoveParty` leaves the answer, and `PartyEntersNow` too if step 1 goes well. Today's move questions after it (#182, #188) can go. About ten more words to write, no new call.
- Not in fights, nor on journeys that code tells.

## 4. How much it could mend, at best

- **39 of the 85 pages:** the first two rows, less 5 pages where the heroes are apart.
- **26 of the 39 begin with a place that the story does not have:** an alley, a tunnel, a lower stair. If the Resolver does not pick *a new place*, only 13 are left.
- **Not the parted heroes** (22 pages begin so). The party has one place. "Not together" only stops a wrong move. That choice is still Ryan's (`state-place.md` section 6).
- **Not the drift or the Storyteller's own** (19), except by the new chance on each page, which I cannot count without a run.

## 5. What is different from everything that failed, and what is not

| Tried | Why it failed | Here |
|---|---|---|
| Questions on the beat (#391, #384, C of #435) | the beat stops before they arrive | the place comes before the beat |
| The question on the finished page | the page seldom says where it is | nothing reads a page |
| The line to the Storyteller | order and beat disagreed already | there is one answer to disagree with |
| The check of a named place (#502) | code lacked the facts | nothing is checked |

**What it is close to:** choice A of `on-the-way-cause.md` (arrived / on the way / not all, on the move order), which was never built. Two things are new: it comes before the beat, and it is asked where no order was written. A alone would have missed the whole first row.

**What is the same, and speaks against it:**

- It is the same model in the same answer, and today that answer contradicts itself. That it will write the beat to fit what it has just chosen is my hope, not a finding.
- *A new place* may not be picked. Gemma wrote *new* as a move's target 0 times in 504 (#137). But today it does enter new places by `PartyEntersNow`, on 196 of 554 moves. So that field stays until step 1 has shown that `Ends` does as well.
- *On the way* leaves the state behind for a page. Most next pages play at the new place (16 of 24, `on-the-way.md`), so it must stay rare. No test of single pages sees this; step 3 does.
- A change of this schema has cost other answers before (#137: one item of the main set).
- Choosing first may make it choose *still here* out of habit, so that heroes who set out do not get away.

## 6. Marks

**Step 1, the choice alone: 4 GPU minutes.** The 36 pages above and the rehearsal's page 9, asked again with the saved dice, new answer and page only. They have been read, so this is for tuning: at most two wordings (8 minutes). It goes on only if:

- by a blind reader, the **page** ends where `Ends` says on at least 30 of 37;
- *a new place* is picked on at least 4 of the 6 pages that need one;
- *still here* is picked on at most a quarter of the lines that set out for somewhere (sorted from the lines before the run).

**Step 2, against today's build: about 20 minutes, side by side** (12 for the pages, 8 for the main set). 120 unread pages from the first 8 turns of the player-bot's stories, where the state is seldom wrong already, new and head with the same dice: 80 whose line sets out for somewhere, 40 whose line does not (sorted by a reader from the line alone). Two blind readers say where each hero is as the page ends, without knowing the build. And the Resolver's main set, three times. A page whose dice cannot be rolled again is left out before the draw.

| | Mark | Needed |
|---|---|---|
| **H1, harm** | Page and state agree, of the 120 | no fewer than head |
| **H2, harm** | The 40 quiet lines: the state moves the party and the page does not | at most 1 more than head |
| **H3, harm** | The 80: nobody gets away, where head's page has them go | at most 4 |
| **H4, harm** | The Resolver's main set: items lost | none that head gets right 3 times in 3 |
| G1 | The 80: both heroes are together somewhere, and the state has them elsewhere | at most half of head's. If head has fewer than 12, it says nothing |
| G2 | Failed turns; answers sent back; time to the page | 0; no more than head; at most 0.3 s more |

If a harm mark fails, it is parked, with no second shape. If only G1 fails, you decide.

**Step 3, whole stories: about 70 minutes, only if step 2 holds.** The three samples, two seeds, 24 turns, beside today's build. Its mark is the count that began this: pages where both heroes are together and the state has them elsewhere, at most half of head's.

**My odds:** step 1, 1 in 2. Steps 1 and 2 together, 1 in 5: the new place decides most of it.
