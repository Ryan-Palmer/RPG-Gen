# The plan writes more than the player did (#509)

25 December. Counts and a proposal. No code and no GPU yet. Scripts and the readers' questions: `spikes/answers-509/`.

## What was counted

Saved runs since 23 December and copies of the play stories: 7,779 different pages with a saved plan, 12,540 party acts outside a fight. Two readers judged each line. They did not see the plan, the dice or the result.

**Limits.** Nearly all players are bots; the play stories have 19 such pages. Both readers are models. About 15 runs cannot be read by this build. Attacks added inside a running fight are not counted.

### B. An attack that the player did not write: common

The plan has 706 attacks, from 372 different lines (hero and words). The readers agree on 363 of 372.

| Fights that the party's attack began | All | No blow in the words | A blow | In doubt |
|---|---|---|---|---|
| All | 381 | **134 (35%)** | 231 | 16 |
| Stand-off runs (#317, #492) | 79 | 46 (58%) | 30 | 3 |
| Runs picked for fights (#297, #398, #400) | 251 | 72 (29%) | 170 | 9 |
| Other runs | 49 | 16 (33%) | 29 | 4 |
| Play stories | 2 | 0 | 2 | 0 |

- All 381 were begun by the party's act: the page was played as round 1. None was a danger's own strike.
- In 60 of the 134 a hero was hurt on that page.
- Lines with no blow: 110 get ready or guard, 66 prepare to strike, 27 do another deed, 6 where the readers name different kinds.
- "Draws a weapon to strike at X" is the hardest kind: 14 lines, 19 fights. Both readers say no blow yet. If it counts as a blow, the count is 115 of 381 (30%).

### A. An answer or an act of obeying made a check: rare, but costly near a danger

- **Ordinary pages:** of 240 social checks drawn by chance, 2 do or answer what somebody asked, and the readers differ on 2 more.
- **While a danger waits:** all 96 different social checks were read.

| What the hero does | Checks | Rolled | Failed | Persuasion |
|---|---|---|---|---|
| Does it, or answers plainly | 11 (2 more where the readers differ) | 10 (2) | 6 (2) | 9 (2) |
| Pleads or bargains | 16 | 16 | 10 | 15 |
| Refuses | 8 | 8 | 2 | 0 |
| None of these, mostly because nobody asked for anything | 53 | 50 | 35 | 37 |
| Lies, in doubt, or readers differ otherwise | 6 | 6 | 5 | 3 |

- 10 of the 13 come from #492's own runs. After 4 of the 8 failed rolls a fight began on that page or the next.
- Obeying is also rolled as Insight, a Wisdom save or Athletics. The sample of all other acts near a danger is too small to size that.
- Acts of a hero who is only spoken to are #513, and not counted here.

## Cure for B: ask #317's question again, better worded

#317 built the question "does this hero strike now?". It can only take an attack away, and only when NOT has 0.9 or more in both orders. It lost no blow, and cut fights with no blow from 14 to 6 in 40 stand-offs. It was parked because its mark allowed 1.

**A lower limit does not work.** A real shield blow in #317's blind set had NOT at 0.97 in one order and 0.76 in the other. At a limit of 0.7 it is lost. Three of the six misses had NOT at 0.23 or less, so no safe limit reaches them. The limit stays 0.9.

**What is new is the lines.** #317 had few lines as the bots write them in a stand-off. Here are 372, already labelled. They are split by a hash of the words into a half for wording and a half for the gate. The first half has 77 blows and 101 with no blow, the gate half 74 and 102 (the rest are in doubt). From now on nobody opens the gate half; its script prints ids and odds only. I have already seen about 33 lines with no blow, from both halves, so the wording must come from a session that has not, or those lines leave the gate half.

Two changes of wording to try, three wordings at most:
1. NOT names a weapon raised to meet somebody, aimed but not released, or held ready.
2. The question says that "I" in the player's words is the hero.

A wording goes on only if it keeps every blow of the first half, of #317's sets, and of about 10 new first-person and shield blows.

## Cure for A: later, with #492

Code cannot choose by the skill: of 66 Persuasion checks near a danger, 9 to 11 are answers and 15 are bargains. Code also does not know what was asked. On v2 a danger holds only its foe and its stage; what the foe wants is on #492's parked branch.

So the cure has two parts:
1. **Code decides when to ask:** a danger waits and the plan gives a hero a check.
2. **One closed question on the player's words and the page before:** does this hero do what was asked, or answer it plainly? Only a sure YES in both orders takes the roll away. The act then counts as an answer and holds the strike, as a won roll does now. Without that it would be worse off than with a roll. The limit of two waits stays.

A lie, a bargain, and a line that mixes an answer with a lie or with hiding keep their roll. They are the harm side of its set.

**I propose not to build A now.** Alone on v2 it touches almost nothing in ordinary play. It is what #492 needs, so it should be the first step of #492's next try.

## Marks for B (fixed before any run)

| | What | Mark |
|---|---|---|
| 1 | Gate half, 3 repeats: blows taken away in any repeat | 0 |
| 2 | About 40 new lines by a fresh author, first person, shields and odd weapons: blows taken away in any repeat | 0 |
| 3 | Gate half: get ready, prepare or another deed read as no blow | at least 80% |
| 4 | #317's sets and the guard sets from the Interpreter on: real attacks lost through the question; errors | 0; 0 |
| 5 | Stand-offs, 40 on 2 seeds, beside head: fights the party began with no blow in the words | at most half of head's |
| 6 | The same: attacks taken away in which either reader sees a blow | 0 |

- **Mark 5 is looser than #317's, on purpose.** #317 allowed 1 and got 6 against 14. A miss leaves the game as it is today; a lost blow does harm, so marks 1, 2, 4 and 6 allow none. With #317's own wording the new mark would be close. The coordinator should agree to this change openly, or refuse it.
- "Draws a weapon to strike at X" is reported apart, and counts neither way until it is ruled on.
- The first failed mark stops the work.

## GPU minutes

| Part | Minutes |
|---|---|
| Three wordings on the first half and #317's sets | about 10 |
| Marks 1 to 3 | about 5 |
| Mark 4, head beside new | about 30 |
| Marks 5 and 6, head beside new, 2 seeds | 80 to 140 |
| Record `skirmish` again | about 5 |
| **Total** | **about 2 to 3 hours** |

In play it costs about 0.2 s, only on a party attack outside a fight.

## To decide

1. May B go on with mark 5 as it stands?
2. Is "draws a weapon to strike at X" a blow, or a hero who waits? Ryan ruled only on "prepares to strike" (24 December).
3. May A wait for #492's next try?
4. May the bots' lines be committed as a labelled set? They hold no text of a play story.
