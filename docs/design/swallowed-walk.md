# The walk that a roll swallows (#574)

**Counted and tried, not built (28 December).** The question failed its harm mark on both gates; sections 1 and 8 are what to keep. The rule code is on
`claude/swallowed-walk`, not in v2; the scripts here that draw, ask or replay need it.

The second rehearsal (`rehearsal-test.md`, reading 4) says "not ready". On some of its pages the player walks and looks, the
Interpreter returns only the look, and nobody goes anywhere. This page counts how often, and proposes one change.

## 1. How often

The brief has one kind for "a new place" and "further in the same place", so they are counted together as "on".

1,156 of the players' own lines since 26 December, off fights: all 703 of both rehearsals' own stories, all of the six unseen stories, and
240 by chance from other runs. Two blind readers said of each where it takes the party, with #435's brief; they
agree on going or not on 1,145. "Moved" is by the log.

**266 lines take the whole party away. 175 moved them (66%), 91 did not (34%).**

| | lines | moved |
|---|---|---|
| nobody rolled on the page | 146 | 139 (95%) |
| somebody rolled | 120 | 36 (30%) |
| of these, no roll was lost | 47 | 19 (40%) |
| of these, every act was a look | 21 | 3 (14%) |
| to a known place, nobody rolled | 141 | 137 (97%) |
| to a known place, somebody rolled | 71 | 28 (39%) |
| on to somewhere new or further in | 48 | 9 (19%) |

So it is any roll, not only a look: a check stands for the whole act, "the dice decide", and the Resolver takes no walk from it.
Only 1 of the 91 had a move refused, and #182's question was asked on 6.

**The old build has it as often.** With a roll, `a90a31aad` moved 12 of 43 (28%) and the new build 11 of 37 (30%). It did not make the
rehearsal worse.

**What the page says of the 91** (two other blind readers, the same on 82):

| | pages |
|---|---|
| the party arrives, though the log has it where it was (#573's fault) | 24 |
| on their way as the page ends | 23 |
| the page says what keeps them | 24 (11 with a lost roll of the body) |
| nothing: they look or stand, and no word says why | 11 |
| the readers differ | 9 |

By kind, `nothing` is 4 to a known place and 7 on to somewhere new. Of the coordinator's three pages one is `nothing` (22); on 5 and
21 both readers found a reason in the page.

**It does not feed the three faults much.**

- Lost looks with nothing won: 170, of which 11 hold such a walk.
- Stories that two or more readers called stuck: 8, with 22 swallowed of 55 going lines (40%). The other 16: 38 of 104 (37%). Every stuck
  story has one, and so have 13 of the 16 others.

So the guess does not hold: mending this will not by itself make the rehearsal ready. It is still a real loss: a player who writes "we head back
to the gate" with a roll gets there 4 times in 10.

## 2. What was tried

- #435 (`where-the-line-goes.md`): a question on every typed line, with a second for where. It failed three
  gates: too small a lift over all lines, and too many wrong moves in the stories. But its question sent 13 of 33 lines, all
  rightly; the wrong moves were the Resolver's own.
- #348 asked the line about journeys, and failed. #552 asked the beat: 7 wrong moves.

The question the ticket gives as an example is #435's. This proposal is a small part of it, and can only add a move.

## 3. The proposal

Code asks one closed question when all of this holds:

- a hero makes a check or a contest on the page;
- the words name exactly one place the players know, not the one they are at, a few steps away by ways they could find;
- the map's button would take them there now: no foe who can attack, no danger, no captors, nobody down or held, no lost roll of the
  body (`PartyMove.press`).

"Do these words take all the heroes to X?", YES or NO, in both orders, at least 0.8 for YES in each. On YES the page goes as the
button's does (#435): the Resolver is told where they go, and code makes the move if the answer leaves it out. Journeys, barred
ways and events hold as for the button. The dice stand. A lost look is told from the place they come to.

What it leaves: a line that names no place ("we climb on"), or names it in other words. It meets 44 of 703 rehearsal lines, among them page 5 of the three
but not 21 and 22.

## 4. The marks, set before any run

The frozen lines are the 211 that the rule itself asks about in other stories since 22 December, each once
(`spikes/swallowed-walk-574/gate.tsv`), which nobody on this ticket has read. Two blind labellers agree on 205: 78 take all the heroes there, 127 do not (79 no
going, 34 only some of them, 13 a few steps, 1 mixed). The log moved 37 of the 78, and 12 of the 127.

The question's words and limit may change on the rehearsals' own 44 lines only (22 go, 21 do not). Then, in order, stopping at the
first failure:

1. **Harm.** Of the 127, at most 3 get a YES.
2. **Use.** Of the 78, at least 55 (70%) get a YES.
3. **Pages.** 20 lines drawn by code from the 78 that got a YES and whose saved page did not move, taken again by v2 and by this build with the saved acts and dice:
   a. this build has the party at the place at the end on at least 18;
   b. two blind readers, each asked whether the page does what the player wrote: "yes" at least 8 more times for this build than for v2, of 40 answers;
   c. shown both pages, the readers would rather read on from this build's at least as often as from v2's;
   d. at most 2 pages where a reader finds that the page says two different things of where they are.

If any mark fails, the rule code does not land.

## 5. The first gate: failed on harm (28 December)

The rehearsals' own lines needed no change: YES on 21 of 22 that go, 0 of 21 that do not. The frozen lines, asked once (0.7 minutes):

| mark | needed | got |
|---|---|---|
| 1 harm: YES on lines that do not go | at most 3 of 127 | **9: failed** |
| 2 use: YES on lines that go | 55 of 78 | 75 |

No page was played. Of the nine, 4 have one hero go while the other stays or acts elsewhere, 3 only look at a thing that the map has as a place (a crate, a fissure), 1
goes a few steps nearer, 1 watches others arrive there. No limit mends it: at 0.95 six are left.

## 6. A second question, on the spent lines

The 255 lines above are spent, so the words were changed on them (100 go, 148 do not, 7 where the labellers differ):

| question | go, of 100 | wrong, of 148 |
|---|---|---|
| all of them, YES or NO (section 5) | 96 | 9 |
| EVERY, ONE or NO | 99 | 14: one hero alone is now told apart, looks and "prepare to" are not |
| each hero in turn, YES or NO, YES needed for all | 97 | 5, three of them "prepare to" |
| the same, and NO says that preparing is not going | **96** | **2** |

The last is in the code, with the limit as it was (0.8). It is #435's question for each hero, asked in far fewer places.

## 7. The second gate, and the last: its marks

Too few of the rule's own lines are left unseen: 49, from before 22 December and from the exploit hunts. With them go the 113 other unseen lines that name a
place near by where the rule would not ask (nobody rolled, or the way was lost): a fair test of the question, which reads only the line.
The button's own words are left out. `gate-2.tsv`, 162 lines, labelled by two blind readers before the run. The marks are those of
section 4, as shares:

1. **Harm.** A move on at most 2.4% of the lines that do not go (3 of 127), and at least one is allowed.
2. **Use.** A move on at least 70% of the lines that go.
3. **Pages.** As in section 4 (20 lines), drawn from the first gate's lines: the pages were never played, and the question is not judged by them.

If one fails there is no third gate on this ticket.

## 8. The second gate: failed on harm, so nothing lands

The labellers agree on 161 of 162 lines: 83 go, 78 do not. Asked once (1.0 minutes, about 7 of the 20 in all):

| mark | needed | got |
|---|---|---|
| 1 harm: a move on lines that do not go | at most 1 of 78 (2.4%) | **5 (6.4%): failed** |
| 2 use: a move on lines that go | 59 of 83 | 81 |
| 3 pages | | not played |

Four of the five are the same case: one hero goes to the place, and the other stays or does something beside it. The fifth has them turn
towards it.

**In play the harm would be less than five.** The rule itself would ask about 49 of the 162 (`gate-2-asked.txt`):

| | lines | a move | the log moved |
|---|---|---|---|
| asked in play, go | 18 | 17 | 7 |
| asked in play, do not go | 31 | **2** | 4 |
| the others, go | 65 | 64 | 35 |
| the others, do not go | 47 | 3 | 8 |

V2 moved nobody on the two (K016, K105), so they would be new wrong moves. The mark was set on all 162 and stays failed; the 31 are too few to say more. On all
205 lines of both gates that do not go, v2 itself moved the party on 24 (12%), and nothing here mends that.

**For whoever takes it up:**

- The use is not in doubt: 81 of 83 unseen lines, and 17 of the 18 that play would ask about, of which the log moved 7. Only the harm is.
- The words cost it, not the limit alone. Read after the run, a limit of 0.9 would have let 2 of 78 through (and 2 of the 148 tuned on), with 79 of 83 right. That
  misses the mark too (1 allowed), and there are no unseen lines left to try it on.
- The case that is left is a party that splits. Play has no answer to it ("the party moves together"): v2 keeps them, or moves both. An answer
  to that (`one-goes.md`) would take away most of this harm.
- A line that names no place, and one that goes further in, is the larger part of what the rehearsal's readers met (pages 21 and 22), and no design here
  touches it. #383's session found the same in its cave story: the inside of the cave has no place in the log.
- A quarter of the lost walks (24 of 91) are told as arrivals, and the log stays behind (`log-behind.md`).
