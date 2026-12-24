# Who moved? (#384, #391)

23 December. Built and tuned on branch `claude/who-moved-391-4918c3` (section 7): **the tuning marks failed on 24 December and the fallback could not be judged (section 8), so no code has landed**. The gate and blind sets are unasked. The marks in section 4 were set before any run and did not move.

## 1. What the saved stories show

5,517 exploration pages from the runs since 17 December. I drew 695 (at most three from one scripted line). Two readers each labelled all of them blind, from the beat: who
has left the place by its end. They agreed on 656 (94%); a third settled the rest. All are models of one kind, so they can share a taste. 3 pages stayed unclear and are out.

**When the state moves the party** (138 pages; the party moves on 8% of all pages):

| Who really went | Pages | |
|---|---|---|
| Both | 62 | 45% |
| One hero | 27 | 20% |
| **Nobody** | 49 | 36% |

The third row is in neither ticket and is the largest fault: "Hilde steps toward the stairs" and the state has both on them.

**When it does not move them** (a fair draw of 300, 2 unclear): both had gone on 17 (6%), one hero on 6 (2%). In 14 of the 17 they had left on an *earlier* page, so one missed move spoils many pages.
Over the whole sample both had gone on 33 such pages, and only 11 had what makes us ask today (a dropped move, a new place).

**After one hero goes** they mostly stay apart for the next page too: one acts at the old place, the other at the new one.

**Other people.** On about one page in 40 somebody leaves and stays in the state. When the Resolver moves a person to where they already are, they have really gone in 6 of 26.

## 2. The question

(As first designed. Rounds 2 and 3 ask one question for each hero instead: HERE or GONE, after the last pages' summaries. Code puts the answers together.)

One closed question on the beat replaces today's two (`stillHere`, `gone`):

> At the end of this, who is away from {place}?
> ALL: every one of them. ONE: only Bram. TWO: only Mira. NOBODY: they are all still there.

- **When.** Every exploration page with two heroes who can stand. "Only when the beat says somebody went" would need a word list, or this same question. So a page where nothing moved stops after one short call if NOBODY has 95%;
  otherwise it is asked in the other order too. Not on a round page, nor on one where code itself moved the party (a flight, a journey). With one hero standing: ALL or NOBODY only (the fallen are carried).
- **In doubt nothing changes.** An answer needs 70% (mean of both orders) to change what the Resolver did.
- **ALL**, no move made: today's `where` question, now also with the places next door, then the move. A move already made stands.
- **NOBODY**, a move made: the move is taken out. A new place stays made, not entered.
- **ONE**: the party stays, and the line below is written. Its place is the one the Resolver moved them to, or the `where` answer, or none.

A party of three or more gets one option for each hero, and SOME ("more than one, not all"), which changes nothing but takes no move out either.

## 3. The line

`World.Apart`: which hero, and which place if known. The hero's own location in the state does not change, so no rule splits the party. In the state all steps read, under HERE:

> APART: Bram has gone on alone to the Cave Mouth. Mira is still here.

**What it does on the next page.** The Resolver is told: "Bring them together on this page: the others follow (MoveParty), or Bram comes back. Only if the player's words keep them apart, leave them so." After the
beat the same question reads the end: ALL moves the party there, NOBODY removes the line, ONE keeps it. So the line always says what the last page told and never forces anybody. A move, a journey or a fight ends it.

A person or thing made after the move in the same answer belongs to the new place, not to HERE (3 of the 27 pages).
The hero may pick up a thing that lies there.
**Known limit:** until the others follow, the people at the new place are "not here" for the hero who is there. To change that would be a split party. When an answer starts a fight, nothing is asked: a fight takes everyone. Taking a move out also takes away the fresh allowance of foes a new place gives, so a second foe met there may be refused.

## 4. Marks

`evals/labelled/who-tune.json` (372 pages) is for tuning, at most three rounds. `who-gate.json` (320 pages, other scenarios, which I have not read) and `who-blind.json` (60 beats written and labelled by
others who never see the question; a second reader agreed on who in all 60, so it is an easy set) run once, 3 repeats, by majority. The right state: ALL, the party moved; ONE, it stayed and the line names that hero; NOBODY, it stayed and no line.

| | On | Today | Mark |
|---|---|---|---|
| W1 | Gate: pages where the party did not all go and today's state kept them: new false moves | - | at most 2 of 248 |
| W2 | Gate: a line where nobody or everybody went | - | at most 4 of 306 |
| W3 | Gate: true moves the Resolver made, lost | 0 | at most 2 of 28 |
| W4 | Gate: everybody went and the state missed it, found | 0 | at least 14 of 24 |
| W5 | Gate: one hero went, right line | 0 | at least 9 of 14 |
| W6 | Gate: nobody went and the state moved them, taken out | 0 | at least 10 of 16 |
| W7 | Gate: right state in all | 266 of 320 | at least 296 |
| W8 | Blind: right state; one hero's beats; false moves | - | 50 of 60; 15 of 20; at most 1 |
| W9 | Gate: the place of the moves found (a place that was not offered counts as NEW; settled after the review, before any gate run) | - | at least 80% as the readers |
| L1 | Dev stories, head against new, 3 seeds | | no failed turn or broken invariant; repairs at most head + 4 points; p95 of the question at most 0.5 s |
| L2 | The same: 60 of the new arm's pages with a move or a line, two blind readers | | right state on at least 85%; at least 9 lines in 10 gone within three pages |

If W4 or W9 alone fails, the rest lands without the found moves. If W5 fails, ONE only takes the joint move out. If W1, W2 or W3 fails, nothing lands.

## 5. People who flee (second step, its own marks before its run)

The same form for the people here: "Who has gone?" with their names and NOBODY, then `where` among the ways out. When nobody can say where, the small new-place call makes the spot, not entered. Asked when the Resolver moves somebody to where they
already are. Whether to ask on every page with people depends on its false alarms on the tuning half. A move to where they stand is dropped either way.

## 6. Cost and what it touches

About 0.15 s on a quiet page and 0.3 to 0.5 s where something moved (estimates). `PartyMove.fs`, `Settle.fs`, `Slice.fs`, one hidden op and one event (older stories open as before). Both cassettes break. GPU: tuning 3 x 3 minutes, gate
and blind 6, dev 25 (estimates).

## 7. Tuning, 24 December: three rounds used

Runs `20261224-011918-391-tune-a` and `012028-b` (round 1: one question, ALL / a hero / NOBODY), `024141-c` and `024353-d` (round 2: one question for each hero, with and without the last pages), `054354-e` and `054610-f` (round 3:
the question names the place the answer sent them to and the places around; without and with the description of HERE). One repeat each, 372 pages.

| | a | b | c | d | e | f | The gate mark as a share |
|---|---|---|---|---|---|---|---|
| W1 new false moves, of 275 | 6 | 4 | 0 | 0 | 1 | 1 | 0.8% |
| W2 false lines, of 338 | 0 | 1 | 1 | 3 | 3 | 3 | 1.3% |
| **W3 true moves lost, of 34** | 4 | 4 | 13 | 15 | 6 | **5 (15%)** | 7% |
| **W4 missed moves found, of 9** | 3 | 3 | 0 | 0 | 1 | **1 (11%)** | 58% |
| **W5 one hero right, of 34** | 7 | 1 | 14 | 15 | 17 | **19 (56%)** | 64% |
| W6 false moves taken out, of 31 | 23 | 21 | 27 | 25 | 25 | 25 (81%) | 63% |
| **W7 right state** (298 before), of 372 | 321 | 314 | 326 | 321 | 334 | **336 (90%)** | 92.5% |

Before round 3 the set was corrected: 6 moves that the old question made are asked about as play would ask them. The rows of a to d are from before that, so W3 is not alike across the table. Counting only moves
the Resolver made, a lost 4 of 30, c 12, e 5 and f 4: round 3 bought W1 and W5, and nothing on W3. Three of the lost moves (p01282, p01405, p02481) are lost in c, d, e and f, with GONE near 0: a steady mistake that repeats would not mend.
The question took 0.70 s at p95 in f, but in eval mode; L1 needs play mode, and the time to first words is not measured.

**The fallbacks**, computed from f's saved answers (`spikes/who-moved-391/fallback.mjs`), not run as builds. "False moves left" are of the 329 pages where the party did not all go (54 before).

| | W1 | W2 | W3 lost | W5 | W6 | Right | False moves left |
|---|---|---|---|---|---|---|---|
| A. No found moves; the old question is gone | 0 | 3 | 8 | 19 | 25 | 333 | 10 |
| B. As A, but the old question stays | 0 | 3 | 4 | 19 | 23 | 335 | 12 |
| **C. As B, and asked only when the answer moved the party** | 0 | 2 | 4 | 14 | 23 | 331 | 12 |
| D. As C, but only a move of one hero is taken out | 0 | 2 | 0 | 14 | 0 | 312 | 38 |

A, B and C fail W3 here too (4 of 34 is 12%). D loses nothing, but leaves the false moves where nobody went (#410). C asks on about 8% of pages. No fallback finds the moves that the state misses (#384).
These were picked after seeing the answers, so only the unread gate set can judge one of them.

## 8. Fallback D: not judged, not built (24 December)

The coordinator allowed D one gate run if the pages could judge it: at least 10 where the state moved both and one hero had gone, from at least 5 different player lines. Counted before anything ran, there are too few.

| Pages where the answer moved the party | All | Both went | **One hero** | Nobody |
|---|---|---|---|---|
| `who-gate.json` | 42 | 24 (17 lines) | 4 (4 lines) | 14 (13 lines) |
| `who-gate-more.json` | 128 | 106 (13 lines) | 5 (2 lines) | 17 (9 lines) |
| Together | 170 | 130 (21 lines) | **9 (4 lines)** | 31 (19 lines) |

The second set is every other saved page of the gate scenarios where the answer moved the party: 142 pages of 17 lines, none of them in the tuning set. Two blind readers agreed on who had gone in 135 of 142. Left out are 7 on which they
differed (both went, or unclear) and 7 that both called unclear. No third reader was used: neither reader saw one hero go on any of the 7.

**What this says of #391.** In these scenarios one hero had gone on 9 of 170 such pages (5%), against 23 of 82 in the tuning set. So the 20% of section 1 leans on a few scripted lines, and the fault may be rarer in play. To take D up again, first
label new pages from other player lines. Neither gate file has been asked of a model.
