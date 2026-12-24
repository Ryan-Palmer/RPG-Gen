# The move and its beat disagree (#435, on paper; nothing built)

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

## If you want C: marks

It belongs in #336's build. The set exists and no model has seen it: `who-gate.json` and `who-gate-more.json`, 170 moves of the Resolver, labelled by two blind readers (130 all went, 21 lines; 40 not all). One pass, no tuning, **about 5 GPU minutes**.

| | Mark | Round 3 on the tuning set, from saved answers |
|---|---|---|
| C1 Not all went, and the event is held | at least 28 of 40 (70%) | 42 of 54 |
| C2 All went, and the event is held for nothing | at most 20 of 130, and at most 20% as the mean over lines | 4 of 34 |
| C3 The question's time, p95, asked behind the page | at most 1 s | 0.7 s, in eval mode |

If C1 or C2 fails, #336 goes without a guard, and its own story run counts the events told where nobody went.

A would need a new set of about 150 moves and 150 pages without one, two seeds, both arms: about 45 minutes, with "true moves lost: at most 5%" as its first mark. I would not spend it now.
