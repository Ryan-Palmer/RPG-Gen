# The Resolver names the place first (#435, with #384, #391, #410)

25 December. No model asked, nothing built. **The Storyteller is not where it goes wrong: the Resolver's answer is. Advice: the Resolver names where the party ends the page before it writes the beat, and that answer is the move. Measure it alone first, 4 minutes. Even done perfectly it reaches about half of the wrong pages; heroes who part are most of the rest.**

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
- **On the 8 pages with no order, the Resolver never wrote one.** None was dropped or refused, and today's move question was not asked: it needs a sign of a move in the orders.
- **The rehearsal is of the first kind.** On its page 9 the beat reaches the Fish Market, a known place. The answer has no move, and it puts the children it makes *at the fish market*. Code could see that clash, but it is rare: 4 pages in the 18 stories, 1 of them a true sign.

One reader, who was unsure on 15 of the 36. The class "Storyteller" against "drift" is my own cut, not blind.

## 2. What this rules out

**Telling the Storyteller the place in a plain line.** It starts 3 of 36, and the line was tried: it ended road pages in the right place on 69% against 47%, and also told heroes as arrived whom the beat had left behind (`on-the-way.md` section 7).

**A place named after the beat, with code putting the orders right by it.** This was my first choice and yours, and the old counts speak against it. The beat stops before the page does. On 12 of 71 moves where the party really is there on the page, the beat had nobody leave (`state-place.md`). So even an answer that read its own beat perfectly would take out about 1 true move in 6. The limit has been 1 in 20.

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
| On the way, not together | no move |

- **The order and the place cannot disagree:** they are one answer. Only the beat can still disagree, and it is written after.
- **It is asked on every page.** A story that is wrong gets a new chance each time, from a step that sees the state and the last pages.
- **It is less, not more:** `MoveParty` and `PartyEntersNow` leave the answer, and today's move questions after it (#182, #188) can go. About ten more words to write, no new call.
- Not in fights, nor on journeys that code tells.

## 4. How much it could mend, at best

- **42 of the 85 pages:** the first two rows, less 2 pages where the heroes are apart.
- **Not the parted heroes** (22 pages begin so). The party has one place. "Not together" only stops a wrong move. That choice is still Ryan's (`state-place.md` section 6).
- **Not the drift or the Storyteller's own** (19), except by the new chance on each page, which I cannot count without a run.

## 5. What is different from everything that failed, and what is not

| Tried | Why it failed | Here |
|---|---|---|
| Questions on the beat (#391, #384, C of #435) | the beat stops before they arrive | the place comes before the beat |
| The question on the finished page | the page seldom says where it is | nothing reads a page |
| The line to the Storyteller | order and beat disagreed already | there is one answer to disagree with |
| The check of a named place (#502) | code lacked the facts | nothing is checked |

**What is the same, and speaks against it:**

- It is the same model in the same answer, and today that answer contradicts itself. That it will write the beat to fit what it has just chosen is my hope, not a finding.
- Gemma wrote *new* as a move's target 0 times in 504 (#137). If it never picks *a new place*, half of the first row is lost.
- A change of this schema has cost other answers before (#137: one item of the main set).
- Choosing first may make it choose *still here* out of habit, so that heroes who set out do not get away.

## 6. Marks

**Step 1, the choice alone: 4 GPU minutes.** The 36 pages above and the rehearsal's page 9, asked again with the saved dice, new answer and page only. They have been read, so this is for tuning: at most two wordings (8 minutes). It goes on only if, by a blind reader, the beat ends where `Ends` says on at least 30 of 37, and *a new place* is picked at least 3 times.

**Step 2, against today's build: about 18 minutes, side by side.** 120 unread pages of the player-bot's stories, new and head with the same dice: 80 whose line sets out for somewhere, 40 whose line does not (sorted by a reader from the line alone). Two blind readers say where each hero is as the page ends. And the Resolver's main set, three times. A page whose dice cannot be rolled again is left out before the draw.

| | Mark | Needed |
|---|---|---|
| **H1, harm** | The 40 quiet lines: the state moves the party and the page does not | at most 1, and no more than head |
| **H2, harm** | Pages of the 80 where both heroes are at a new place and the state has them at the old one | at most 2, and no more than head |
| **H3, harm** | The 80: nobody gets away, where head's page has them go | at most 4 |
| **H4, harm** | The Resolver's main set: items lost | none beyond head's own spread |
| G1 | The 80: both heroes are together somewhere, and the state has them elsewhere | at most half of head's. If head has fewer than 12, it says nothing |
| G2 | Failed turns; answers sent back; time to the page | 0; no more than head; at most 0.3 s more |

If a harm mark fails, it is parked, with no second shape. If only G1 fails, you decide.

**Step 3, whole stories: about 70 minutes, only if step 2 holds.** The three samples, two seeds, 24 turns, beside today's build. Its mark is the count that began this: pages where both heroes are together and the state has them elsewhere, at most half of head's.

**My odds:** step 1, 1 in 2. Steps 1 and 2 together, 1 in 4.
