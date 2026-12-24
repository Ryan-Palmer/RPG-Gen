# The move and its beat disagree (#435)

**Result (24 December): A and B are parked. C was built and tried once, and failed its mark C2; nothing landed.** Its code is only at commit ed65e426.

24 December 2026. **Advice: park the change to the Resolver. #335 and #336 need not wait for "still on the way". They do need a guard for moves where not everybody went, and that can sit on the event, where no move is lost.**

## The count

Runs since 23 December: 3,933 exploration pages, 347 with a move (9%). I drew 150 of them by code (44 player lines) and read each beat against the state's move. I am the only reader and I saw the state's place, so this is not blind. The lines are mostly scripted.

| The beat ends | Of 150 moves | Mean over lines | Of all pages, about |
|---|---|---|---|
| At the state's place | 73 (49%) | 39% | |
| **Still on the way** | 35 (23%) | 15% | 2.1% |
| **At, or going to, a different place** | 7 (5%) | 2% | 0.4% |
| **Stopped on the road** | 2 (1%) | 3% | 0.1% |
| *Only one hero went* (#391) | 17 (11%) | 22% | 1.0% |
| *Nobody went* (#410) | 12 (8%) | 16% | 0.7% |
| Unclear | 4 (3%) | 4% | |

- **Your three kinds: 44 of 150 moves, 1 page in 39.** Being on the way mostly mends itself: of 24 that have a next page, 19 play at the state's place.
- **The other two kinds, 29 of 150, do more harm.** There the state is wrong, and at least 9 of 28 next pages play on at the old place.
- **#336's arrival test runs after the page**, so an event is told on the next page at the earliest. A party still on the way has then usually arrived. When nobody went, the event is told, and spent, at a place they are not at.

## The choices

| | What it does | True moves lost | My odds |
|---|---|---|---|
| **A. A closed choice on the move**: `Arrived`, `OnTheWay` or `NotAll`, on `MoveParty`, and in place of `PartyEntersNow` | `Arrived`: as today. `NotAll`: no move. `OnTheWay`: see below. No value for "stopped": too rare, and #348 has its own stops | `OnTheWay`: none, one page late. `NotAll`: every wrong one. #391's separate question lost 5 of 34. Here the same answer judges its own move, so I expect fewer lost and fewer faults caught. A schema change can also shift other answers (#137) | 25% |
| **B. A prompt rule**: "when you move the party, the beat ends with them there" | Nothing to store | Unknown: it may leave the move out, or tell an arrival that the dice refused. The prompt already says that the party has not moved if only some get there, and 17 of these 150 break that | 15% |
| **C. Ask only when an event waits at the place** | #391's closed question (round 3's words), asked after the page: did they all go? If not, the event waits and is asked about again after the next page. After two noes it is told anyway | **None: no move is touched.** A wrong no makes an event at most two pages late | 60% |

**How A stores "on the way".** The party stays at the old place and `World.Going` (there since #348) holds the goal. At the start of the next turn, before the Interpreter reads the state, code moves them there and the page is told that they come to it. So it never lasts longer than one page.
So A gains little: the player mostly sees the same next page as today.

None of the three mends "a different place" (7 of 150). In all 7 the place in the beat is not in the state (a customs house, a ferry landing), so the move names another one.

## C: marks set before the run

`Core/AllThere.fs`, `QuestionPrompts.allThereQuestion`, `Settle.askAllThere` (only at ed65e426; nothing in play called it). For each hero: are they HERE or GONE, in both orders? The words are those of #391's third tuning round, letter for letter, and were not changed after anything below was read.
The event is held when every hero has a clear answer (70%) and one at least is still there. In doubt it is told.

The set: the 170 moves in `who-gate.json` and `who-gate-more.json` that the Resolver's own answer made (`RPGGen.Eval all-there --check`): 130 all went (21 lines), 40 not all (23 lines), by two blind readers. One pass, eval mode, about 5 minutes, no tuning after it.

| | Mark | The same moves of the tuning set, from saved answers |
|---|---|---|
| C1 Not all went, and the event is held | at least 28 of 40 (70%) | 42 of 52 |
| C2 All went, and the event is held for nothing | at most 20 of 130, and at most 20% as the mean over lines | 4 of 30; 17% over lines |
| C3 The question's time, p95 | at most 1 s | 0.8 s |

(The page first said 42 of 54, 4 of 34 and 0.7 s: those counted other pages too.)

**Was anything tuned on these files?** No: none of their pages or player lines is in the tuning set, and no question about who went has been put to a model on them. **But they are not unseen, as this page first said.** The Storyteller wrote pages from some of them for #435's frozen set, which was drawn partly from these files, and I read some of their beats there and in
the count above. In all 101 of the 176 moves in the two files (6 of them made by the old question, so not in the 170) were in #435's study, its frozen set or that count. The words were fixed before all of that. The result is also given for the moves that were in none of them.

If C1 or C2 fails, it is recorded and #336 and #335 stay in the Backlog.

A would need a new set of about 150 moves and 150 pages without one, two seeds, both arms: about 45 minutes, with "true moves lost: at most 5%" as its first mark. It is parked, and so is B.

## C: the result

Run `20261224-200404-435-all-there`, once, ed65e426, 170 moves, every question answered.

| | Result | Mark | |
|---|---|---|---|
| C1 Not all went, held | 33 of 40 (82%) | at least 28 | passed |
| C2 All went, held for nothing | **35 of 130 (27%); 31% over lines** | at most 20, and 20% | **failed** |
| C3 p95 | 0.79 s | at most 1 s | passed |

- **Having seen some of the pages made no difference to C2**: 18 of 62 on the seen moves, 17 of 68 on the others. C1 rests on the seen ones: 30 of 36, and 3 of 4 on the others. One hero gone: 5 of 9. Nobody gone: 28 of 31.
- **The tuning set was too kind**: 4 of 30 there, 35 of 130 here. Two lines give 16 of the 35: "walk along the shore path" (8 of 15) and "light the lantern and go inside" (8 of 14).
- **On 14 of the 35 the readers have the party still on the road.** The question calls them still there. To hold an event then would do little harm, but the mark counts it as wrong, and it stays so. A question about arriving ("are they at the new place?") is another question, and would need its own marks and new pages.

These two files are now spent.
