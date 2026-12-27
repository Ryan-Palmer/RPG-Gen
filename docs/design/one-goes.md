# One hero goes and the whole party is moved (#435)

25 December. No model asked, nothing built. **It has not risen: it was always so, and the old twelve stories had few by luck. Advice: no guard on the move. If it is taken up, first ask what the Resolver writes, about 8 GPU minutes.**
Earlier papers on the same fault: `who-moved.md` (#391), `on-the-way.md`.

## 1. The count

All saved story runs that two heroes played, 13,129 pages outside fights. Two blind readers (models) labelled the lines with `leave-brief.md`; they agree on 958 of 969, and on 470 of 480 more. The fair comparison is the stories that a player-bot wrote (`-long`, `-curious`): the other
runs mostly repeat scripted lines.

| Player-bot stories | Pages | Lines that send one hero | Of those, everybody moved | In 100 pages |
|---|---|---|---|---|
| Before 25 December noon | 1,069 (60 stories) | about 100 | 19 (19%) | 1.8 |
| With #507 (the old twelve) | 281 (12) | 13 | 1 (8%) | 0.4 |
| With the button's note and #523 | 366 (16) | 35 | 8 (23%) | 2.2 |

- **No change did it.** Of the three, #507 came before the old twelve, which have the fewest. The button's note is empty unless the button or the dropped question sends the party, and it did on none of the 8 pages. #523 speaks only on a repair, and none of the 8 was repaired.
- The 7 against 1 that started this used "both labellers say one". One old line had `one` from one labeller and `no` from the other.
- "About 100" is worked out from 538 of the 991 pages that did not move; the other rows are full counts.

## 2. The cause

**The Resolver has an order for it, is told not to use it, and code turns it into everybody's move.** `MoveCharacter` takes any id. The prompt says "for NPCs only" and "say so in the beat". Since 10 December (#131) `Mechanics.shapeMoves` makes a hero's own `MoveCharacter` a `MoveParty`.

- **It did use it.** Before that change the log kept such orders. On 618 pages with a scripted line that sends one hero, it wrote the hero's own move on 95 and the party's on 68.
- **Code is not the main cause, as far as the log shows.** On the same 8 lines the party moved on 70 of 618 pages before the change and 157 of 2,230 since. One line did go up: "Pip scouts ahead a short way while Hilde guards the passage", from 0 of 78 to 10 of 323.
- **Not known:** how many of today's moves were a hero's own order. The log keeps the answer only after code has changed it.

## 3. What it does to the story

| 73 pages where one was sent and the log moved both | The page leaves the other hero behind | Brings them too | Does not say |
|---|---|---|---|
| The words give both something to do (40) | 30 | 9 | 1 |
| The words name one hero (33) | 6 | 13 | 14 |

- **Then the player goes on either way.** By my own reading, not blind, of 26 next lines after such a move: on 12 the heroes are still apart, on 13 they go on together where the log has them, 1 is unclear.
- **Readers notice some of it.** Of the 5 new stories that have such a page, readers named it in 2: "Ysolde is at her ledge yet feels the Customs House floor" (2 of 3 readers) and "the party moves while Bram stays on the beach" (1 of 3), each with a harm of 2.
- How often: about one page in every two stories of 24 pages.

## 4. What does not work

| | Why not |
|---|---|
| Hold the party when one goes | Right on about half of the next lines and wrong on the other half; it also adds to "the story stops" |
| Tell the Storyteller that both are there | Tried on 24 December (`on-the-way.md` section 7): it brought heroes along against the beat, and failed |
| Ask the player's words whether only one goes | The saved answers of the dropped question: sure of it on 1 of 36 such lines |
| Ask the beat who went | #391: right on 19 of 34, after three rounds of tuning |
| Drop every hero's own order | Of 94 old orders for one hero to a known place, 29 stood for the whole party ("We run away", "Bram leads the way") and 24 for a hero who follows the other |

## 5. The one shape that is left: let the order say it

No question. The Resolver's own order is the sign, which is how the state learns everything else.

- **The order:** `MoveCharacter` is allowed for one hero, "when the player sends only that one". If the player's words name no hero ("we"), or all heroes get one, it is the party's move, as today. On the 94 old orders that leaves 5 wrong ("Bram leads the way"), and the 24 where one follows the other are right only if the state already had the other hero apart.
- **The state:** the party's place stays. One line beside it, `Apart` (`who-moved.md` section 3): "Bram has gone on alone to the Cave Mouth." It is a note, not a second place: no rule splits the party.
- **Its end:** the next move of the party there, the hero's own order back, a fight or a journey.
- **Known limit:** people at the new place are "not here" for the hero who is there, until the others follow. More than that is a split party, which `rules-cuts.md` rules out, and that is for Ryan.

## 6. Steps and marks

**Step 1, what it writes today: about 8 minutes (an estimate).** The Resolver only, today's prompt, on the 73 pages twice, raw orders kept. Nothing is built. **Go on only if a hero's own order stands behind at least a third of the answers that move everybody.** If it is less, the order must first be taught by the prompt,
and that is a larger test that I would not start for this fault.

**Step 2, new against today, the same dice, on lines nobody has read:** 40 that send one hero, 40 that take both, 40 that go nowhere; two seeds each.

| | Mark |
|---|---|
| 1. One is sent, and the log moves everybody | at most half of today's count, and at least 10 fewer |
| 2. Both go, and the party moves | at most 2 of 80 fewer than today |
| 3. Nobody goes, and somebody is moved or marked apart | at most 2 of 80 more than today |
| 4. `Apart` names the right hero and place | at least 9 in 10 |
| 5. The page after, played on 20 lines: both heroes are where the page before left them (blind) | at least 25 in 100 more than today |

If 1 or 2 fails, nothing lands. Then the rehearsal's next reading: "the story stops" not higher, and no other fault worse by 0.75.

**My advice:** the fault is old, small and mild, and "the story stops" is the big one. Step 1 is cheap and says whether the rest is worth a day; until then this can wait.

Count again: `spikes/one-goes-435/` (`draw.fsx`, `count.fsx`, `written.fsx`, `before-131.fsx`).
