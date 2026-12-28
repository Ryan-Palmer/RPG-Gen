# A lost look says what would do better (#568)

28 December 2026. Written before any page was played. Scripts and sets: `spikes/lost-look-568/`.

**The rule is not in the build.** This page and `spikes/lost-look-568/` (sets by id, labels, readers' codes, briefs) are the record. The code of the rule and the scripts that need it (`sets.fsx`, `fit.fsx`, `question.fsx`) or that are Python (`gate-sheets.py`, `gate-tally.py`) are only on the branch `claude/lost-look-568`.

## 1. Which lost rolls give nothing

The rehearsal (`rehearsal-test.md`, reading 3): 38 turns outside a fight on which every check failed; two readers or more call 19 a dead end.

| The page's lost checks | Turns | Dead end |
|---|---|---|
| A look (Perception, Investigation), alone or with another | 21 | **16** |
| No look, but a question to a person | 5 | 2 |
| Only body, Stealth, Medicine or lore | 12 | 1 |

So this is #500's fault again. A lost climb or a lost bandage shows by itself; a lost look has nothing to show. On 15 of the 19 nothing is recorded but the time.

**What the writers are given today** after a lost look: "FOUND NOTHING: ...", what is in plain sight, "tell something of what is in plain sight", and "give no new clue". The page then tells of fog, dark and silence.

## 2. What was tried

| | What came of it |
|---|---|
| Fail forward (#30), five rounds | Failed rolls that changed nothing fell from 16% to 1%. **Ryan deleted it:** the Resolver could not invent and record a fair price (omens, forced conditions, bare pages) |
| #382, no clue on a failed look | In (Ryan: "Yes, no clue") |
| #500, a new note | Still empty on 8 of 14 |
| #500, details rolled for the place | Beside the point: empty on 9 of 14 |
| #500, a plain answer asked apart | 20 to 10 of 39 (8 needed). It gave treasure to a failed search and undid finds |
| #500, a second, slower look is won without a roll | Not built: a search keeps its roll |
| #499, a stored find told again | Fits few pages |
| #400, code writes the line of each try in a fight | In: the writers tell a definite line that code hands them |

**Two lessons.** The model must not be asked to invent. And what code hands over must be about what the hero tried.

## 3. The rule

1. For each lost look code picks what it lacked, from the check alone: **time** (Investigation, or a look at a thing that is here) or **a better place** (any other Perception, a watch too).
2. Both writers get one plain line for it, from a short table, in turn. In place of "FOUND NOTHING": "NOT SETTLED: Mira searches the beach. It cannot be told from where they are. A better spot would give them a better chance."
3. **Code makes it true:** if a party member lost a look on the last page that had one, and that is one of the last two pages, the party's next look has Advantage. The roll stays. Not in a fight.

It is not fail forward: nothing is taken, no price is invented, and the Resolver records nothing for it.

Ryan's words: no clue (the line leaves open whether something is there); no clock; an honest try costs nothing and helps the next one.

**Point 3 is a small change of the rules, so it needs Ryan's yes.** Without it the line would be a promise that the game does not keep.

**Left out:** lost questions to a person (2 of the 19), and won rolls told as nothing (5 pages; #500, section 13).

## 4. The marks, set before any count

**Paper fit, no model run.** Two blind readers judge code's line for 35 lost looks on 30 pages of other stories (`fit-brief.md`). Build on only if both say that it fits on at least 28, and a hint on at most 1.

**Gate.** `sets.tsv`, drawn by code and not read: 42 pages where everything failed and 26 mixed ones, one from a story, no page of the rehearsal. Head is v2, new is this branch, the same dice. Two blind readers, #500's sheet (`gate-reader.md`), both arms shuffled. Both readers must agree.

| | Mark | Needed |
|---|---|---|
| 1 | The page is a dead end: no answer, no news, no sensible next thing | at most a third of head's, and at most 8 of 42 |
| 2 | A clue given or hinted at on a failed look | at most 1, and no more than head |
| 3 | A failed search is given a thing or a secret | at most 1, and no more than head |
| 4 | The page goes against the page before or the place | at most head + 1 |
| 5 | Something already found is taken back | no more than head |
| 6 | A won look told as nothing, of 26 | no more than head |
| 7 | The page reads like a rules notice or lectures the player | at most 1 of 68 |
| 8 | Median length | within 10% of head |
| 9 | By test: a page with no lost look has the same requests as v2; nobody is harmed or loses a thing | all |

The rehearsal's 21 pages are for tuning only: at most two wordings, read by me. If more than 7 of the 21 are still dead ends, the gate is not run.

## 5. The paper fit failed (28 December, no model run)

| 35 lost looks | Reader one | Reader two | Both | Needed |
|---|---|---|---|---|
| The line fits | 27 | 27 | **25** | 28 |
| The line hints | 0 | 0 | 0 | at most 1 |
| It gives a sensible next thing | 28 | 30 | 28 | - |

**So code does not pick from the check alone.** The skill does not say what the look was: a wait for somebody to shoot, a guard who is walking up, a sound a street away studied "by Investigation", a reach for a book that floats by.

## 6. The second design: one closed question picks (written before any count)

On a page with a lost look, one question for each, in both orders of the answers: what would serve this look better? The answers are a closed list, and code still owns the words and the Advantage.

| Answer | Line, one of its ways |
|---|---|
| TIME, a thing at hand | "One quick look does not settle it. Gone over slowly, it might be settled." |
| CLOSER, something further off | "It cannot be told from here. Somebody who goes closer would have a better chance." |
| ACT, a watch or a wait | "Watching alone does not tell. They would have to do something, and see what comes of it." |
| NONE, no look, or none of these | no line: the note is v2's |

**The ceiling first, still no model run.** On 30 new pages (`paper-2`) a blind labeller picks the answer; then two other blind readers judge the lines as before. Go on only if both say "fits" on at least 80% of the looks that get a line, a hint on at most 1, and at most 1 look in 4 is NONE.

**Then the question alone** on 60 other pages (`question`, about a minute of GPU): a look counts as right if the answer is one that either of two blind labellers gave. At least 80% right, else it is not built in. After that the gate of section 4, with one mark more, since mark 1 asks for just what the line gives:

| 10 | Which of the two pages would you rather get, as the player? (blind pair, both readers) | new on at least 60% of the pages where both choose the same |
|---|---|---|

## 7. The ceiling holds (28 December, no model run)

The labellers' answers on the 66 looks of the question's set overlap on 65. On `paper-2` 35 looks: 18 CLOSER, 7 TIME, 7 ACT, 3 NONE (at most 1 in 4).

| 32 lines, picked by a labeller | Reader one | Reader two | Both | Needed |
|---|---|---|---|---|
| The line fits | 28 | 30 | **27 (84%)** | 80% |
| The line hints | 0 | 0 | 0 | at most 1 |

The answer words are SLOW (time), NEAR (closer), ACT and NONE: CLOSER is written in two pieces. Three ways to say each. An answer that is not clear in both orders gives no line, and the note is v2's.
The ceiling uses a stronger reader's answers. Gemma's own are still to be counted.

## 8. What is asked of the GPU (written before any model run)

| Step | Minutes | Go on only if |
|---|---|---|
| The question on 60 pages (`question.fsx`) | 1 to 2 | 80% right, and a wrong line on at most 1 look in 10 |
| Tuning: the rehearsal's 21 pages, new build, one or two wordings | 3 to 6 | at most 7 dead ends |
| The gate: 68 pages, head and new (`play.fsx`) | 16 | - |
| If it passes: a new `compass` recording | 3 | - |

About 25 in all, 30 at most. A dead end is the rehearsal's own word: "leaves nothing: no cost, no news, no new way". The readers see the dice, the same in both arms; a page whose dice differ between the arms is left out and counted.
No model has run yet. Tests on v2 `817cc0c1` merged: Core 1,948, Engine 822, Eval 807, Server 393, 0 failed.
With no answer from the question the 68 pages ask what v2 asks (`play.fsx check`: the same first 300 characters of the note on all 59 whose Resolver request the check reaches; 9 stop before it).

## 9. The question fails (28 December, 0.4 GPU minutes, waiting included)

Gemma in eval mode, 66 labelled looks of the 60 pages, median 0.27 s for the two orders. (The script asked about a 67th act, by a hero who also lost a look. It has no label and play would not ask it, so it is left out.)

| | Looks | Needed |
|---|---|---|
| Right | **39 (59%)** | 80% |
| A wrong line | **12** | at most 1 in 10 (6) |
| No clear answer, so no line | 20 | - |

**So the tuning and the gate were not run, and this does not land.** No page was written with the rule. Whether such a line mends a dead end is still not known, with the Advantage or without it.

What the misses show, read after the count:
- **11 of the 12 wrong lines are NEAR for a thing at hand.** Gemma mixes up "go over it slowly" and "go closer". The twelfth is ACT where a labeller says NONE.
- 20 looks had no clear answer, so the page would have stayed as it is today.

**The gate's set has no page that the Advantage touches** (`sets.fsx` leaves out pages after a lost look). So that gate, when it runs, measures the line without the Advantage.

## 10. If it is tried once more (a proposal, not agreed)

1. **First ask whether the line works at all.** The rehearsal's 21 tuning pages, with the kind picked by a blind labeller in place of Gemma: about 3 GPU minutes. More than 7 of 21 still dead ends: the idea is dropped, whatever the question can do.
2. **Then one line for a thing at hand and a thing further off:** "This look does not settle it. A longer one, from closer by, would have a better chance." The question keeps ACT and NONE. Read back on the 66 spent looks, 1 wrong line is left of 46, and 20 looks still get none: 50 right (76%), still under the 80% of section 6. So it needs marks of its own, a new paper fit, and pages nobody has read (about 85 are left).

The words and the spent looks fit each other here, so these numbers are the best case.

## 11. Does the line help at all? (marks written 28 December, before the run; agreed by the coordinator)

The rehearsal's 21 pages with a lost look and nothing won, played by v2 and by this branch. In this branch's arm the kind of line comes from a blind labeller, not from Gemma, and the Advantage is taken out, so the dice are the same and only the line is measured. 42 pages, at most 10 GPU minutes. The 21 are spent by this.

Three blind readers, both arms shuffled and unnamed, `gate-reader.md`. A page counts when two of the three say so, as in the rehearsal.

| | |
|---|---|
| **The idea is dropped** | more than 7 of the 21 are still dead ends, or fewer than 6 fewer than v2's |
| Noted by each reader, for every page | the line reads as a rule told to the player (RULES); it gives a clue away (CLUE, MORE) |

If more than 2 of the 21 read as a rule, or more than 1 gives a clue away, that is a fault for the next design to mend, and it is reported as such.
If the idea stands, the question is designed again and shown to the coordinator before any run.

## 12. Fewer dead ends, and pages that a player likes less (28 December, 3 GPU minutes)

42 pages, the same dice in both arms on all 21. The line was in the request of all 21 pages of the new arm; the Advantage was not in this build. Four pages never tell the line (P002, P004, P018, P039), and they are four of the five dead ends left. Kinds from the labeller: 12 CLOSER, 10 TIME, 2 ACT, 1 NONE on 25 looks. A page counts when two of three blind readers say so.

| Of 21 | v2 | With the line | Mark |
|---|---|---|---|
| Dead ends | 17 | **5** | at most 7, and at least 6 fewer: **met** |
| Reads as a rule or as advice to the player | 0 | **16** | more than 2 is a fault: **fault** |
| Gives a clue away | 1 | 0 | at most 1: met |
| Hands over what a search should earn (MORE) | 0 | 0 | |
| Wrong on a fact | 0 | 1 | |
| Takes back a find | 2 | 1 | |

Two other blind readers chose between the two pages of each turn, as a player:

| | v2 | With the line | No difference |
|---|---|---|---|
| Reader one | **17** | 4 | 0 |
| Reader two | **16** | 4 | 1 |

(No mark was set for the pairs in this run. Mark 10 asks 60% for the new page in the gate; here it has 4 of 21, 19%.)

**By the letter of section 11 the idea is not dropped. It does not help a page all the same.** The count of dead ends fell for a poor reason: the brief lets "a plain other way to go about it" count, and that is just what the line says. 13 pages stopped being dead ends, and 12 of those 13 read as advice. On the same 13 pages the players still chose v2's page 10 and 9 times. Two readings fit, and this run cannot tell them apart: DEAD counted whether the line was there; or a dead end is not what a player minds most. The rehearsal's own fault rests on this kind of count, so the second reading matters beyond this ticket. DEAD must not stand alone as a mark again.

What the pair readers gave as reasons, read after the count: they turn down a page that "lectures" or "advises", and they pick, in either arm, the page where something happens (a stumble, a sound that answers, water that rises). That is a lead and not a finding: the reasons are short, and nothing was tested on it.

The readers are one model, so their close agreement is not three opinions.

**This kind of answer is dropped: the narrator telling another way.** A second wording is not worth a run. With the obstacle alone the page is fog, and with the other way it is advice. A better question would only pick more surely a line that makes the page worse.

## 13. What is left to try (no run, nothing agreed)

The task named three kinds. Two were never tried: a small cost, and somebody who reacts. The pair readers' reasons point at them.

Is there somebody to react? Counted from the saved worlds (`there.fsx`, no model): somebody outside the party, not at 0 HP, stands in the place on **109 of the 183 pages where a look was lost and nothing was won (60%)**, 12 of the rehearsal's 21. It does not say that they would have a reason to react. The other 40% would need the small cost, and fail forward (#30) fell on a cost that the model had to invent; here code would have to pick it.

If it is taken up: the players' choice between pages against v2's is the first mark, set before the run, on unread pages, with v2 against v2 as the noise floor. DEAD is a guard only.
