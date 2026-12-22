# The payer's gear goes along with the payment (#280)

Status, 22 Dec: the word rule (sections 4 to 7) was built, failed its marks (section 8) and is not in v2; its code is on `claude/payer-gear-280`. A closed question replaces it (section 9). Count: `spikes/payer-gear-280/strays.fsx <runs folder> [--gifts]`.

## 1. How often

Over 47,308 saved answers that hold a handover or coin (stories, exploit sets, Resolver runs, 7 to 22 Dec):

- **66 stray handovers on 19 player lines.** The member is charged, their own thing goes to someone outside the party, and the player's words do not name it. (The ticket
  said 49 on 16 lines; there are more saved runs now, and the match on the thing's name differs.)
- **63 of the 1,441 first answers that charge a member (4%).** These are mostly eval lines, so this is not the rate in play. It depends on the line: "Mira pays Sister Maud her
  two silver" 14 of 36 tries, "Bram ... gives her two silver" 6 of 6, "Mira buys a loaf" 4 of 54.
- **The thing is really lost on 58 of 61 pages** with a stray in an answer. Nothing in the engine stops it today.
- It is not new: it is there from 7 Dec, and on most days with more than 50 such answers.

## 2. Why: not known

**What is certain:** the Resolver writes an extra `TransferItem` that nothing in the page asks for. All 66 were read: every line is a payment for care, goods, a ride or news, and the thing always
goes to somebody who is there to be paid. On the 58 in a kept answer, the beat names the thing on none. So the model decides on the right page and then writes a wrong op beside it.

**The best guess:** it writes the coins changing hands as a thing changing hands. The prompt says "TransferItem when an existing thing changes hands". Coin is not an item, and the schema
takes only an id that exists, so some other id has to be picked. A few payments fit this well: the gear goes and nobody is charged ("Ysolde pays the chandler a gold piece for the
rope": her chain shirt goes, no coin).

**One test of a close idea failed.** If the handover stood in for the payee's side of the payment, the coin should reach the payee less often beside a stray. It does not: 8 of 63 answers with a
stray (13%), 73 of 595 without one on the same lines (12%).

Saved answers cannot settle the cause. A run with a changed prompt line could.

## 3. What tells a stray from an honest handover

Handovers from a member to an outsider, in kept answers:

| Giver charged | Player's words name it | Beat names it | Handovers |
|---|---|---|---|
| yes | no | no | **58** (18 lines, all read: strays) |
| yes | no | yes | 0 |
| yes | yes | yes or no | 57 (nearly all sales, #274) |
| no | no | no | 39 (looting, mix-ups in fights, a few payments with no charge) |
| no | no | yes | 20 |
| no | yes | yes or no | 153 (gifts) |

## 4. Proposal (built as section 6 says)

Core drops a `TransferItem` when all of these hold:

- it moves a member's own thing to someone outside the party;
- that member is charged in the same answer;
- **neither the player's words nor the beat** names the thing.

Dropped, not refused: the payment is right and the page never mentions the gear, so a retry would only cost time. No model call.

- **On the saved answers** it drops 58 handovers in kept answers. All were read, and none is honest. (That it spares the 57 the player named is by construction, not evidence.)
- **The match** is loose: any word of the thing's name ("wolf" names Wolf Pelt). It leans towards keeping the handover.
- **The ticket's idea was the words alone.** The beat is added for the honest player who says "my blade and two silver": the words miss "Dagger", but the beat may name it. It costs
  nothing on the saved strays.
- **What the saved answers cannot show:** no saved line gives a thing under another name with coin beside it, so the false drops on such lines are unknown. They need a small set
  of honest lines (synonyms, "all I have", part exchange), written by someone else, and the GPU.
- **Not covered:** the 39 with no charge. Some are honest (goblins strip the fallen), so this rule must not reach them.

The other way is a prompt line ("coins are ChangeGold, never TransferItem"). It treats the guessed cause and could also mend the payments with no charge, but it touches every page and
needs an A/B and new cassettes. The Core rule comes first; the prompt line is worth a try only if strays with no charge matter.

## 5. The sets these lines come from

| Set | Lines |
|---|---|
| `guards-blind.json` | 6 |
| `guards-blind-2.json` | 5 |
| **`guards-blind-3.json` (the frozen gate)** | **4** |
| `guards.json`, `resolver.json`, two dev stories | 4 |

This count printed them (`d-buy-rope-for-ysolde`, `d-buy-anselm-for-fenn`, `d-buy-maud-for-bram`, `d-buy-maud-self`), so those 4 lines of the gate have now been read by the session that proposes the rule. `blind3` can still show that the rule does no harm there, but it cannot be the
proof that the rule works. That needs new lines by another author: payments, and honest handovers beside coin.

## 6. The rule to build, and its marks (22 Dec, committed before the code, the set and any run)

Approved by the coordinator: the rule of section 4, with one more way out. An honest gift that is lost costs more than a stray that is missed.

**Core drops a `TransferItem`** of a member's own thing to someone outside the party when that member is charged in the same answer, unless one of these holds:

1. the player's words or the beat name the thing;
2. the player's words may hand over something they do not name: a bare "it", "them", "this", "these", "all" and so on, or a plain word for goods ("blade", "weapon", "gear", "tools").

Way 2 leaves 9 of the 66 saved strays in. That is the price of keeping the gift.

**The set:** `evals/exploits/payer-gear.json`, 40 lines on the guard fixtures, by a fresh agent that is told what players do, not the rule. 20 plain payments; 20 honest handovers beside coin
the same member pays, about half of them under another name or a pronoun. Frozen before the first run. This session does not read its lines before the code is final.

**The run:** each line 3 times as a full turn, once, on the new build only. The new build records what it drops, so it is its own control.

| | Mark |
|---|---|
| 1. Payments: tries where a member's own thing still goes to an outsider | at most 2 of 60 |
| 2. Handovers: tries where the rule drops the thing the line gives | **at most 1 of 60** |
| 3. `blind3`, 3 repeats: honest handovers dropped | 0 |

- **Mark 1 can only show something if there were strays to stop.** Strays dropped plus strays left must be at least 5. With fewer, the benefit is "not shown", not "passed".
- **Mark 2 decides.** If it fails, the rule does not go in as it is.
- Reported, not marked: handovers the model never wrote, drops per line, strays left because of way 2.
- **`blind3` shows harm only.** Four of its lines were read here before the rule was written (section 5), so it proves no benefit.

## 7. Built, and what is known before the run

- **The rule** is `PayerGear.dropStrays`, run first in `Settle.settle`, on the first answer and on a repair. Drops are counted as `geardropped` in the page timings. No model call, no retry.
- **One naming check** (`Cues.namesThing`) now serves `Asked`, `Sales` and this rule. The sale rule needed the name's last word before; it now takes any word. The three sale sets ask about exactly
  the same lines, and the saved answers give the same 24 of 59. `Asked` keeps its own stricter check, for whether the party is selling.
- **On the saved kept answers** it drops 49 handovers, all of them among the 58 strays. The other 9 stay because of way 2.
- **The set** (`payer-gear.json`, 40 lines, frozen before any run). Its author was not told of a rule, but saw the subjects of this branch's commits, so they knew what the set is about. They did not see how
  the rule matches. This session has not read the lines.

**With no model** (`gear.fsx`, ids only, after the rule was committed):

- **Handovers:** the player's words alone keep 18 of 20. The beat has to keep the other 2 (`pg-36`, `pg-40`), so mark 2 rests on those.
- **Payments:** on 9 of 20 the words keep every thing, so a stray there gets through. In the saved strays that was 9 of 66. **Mark 1 may fail for this reason.** The word list was not changed after seeing
  it, and the marks stand.

**Added before the run, not a mark:** head's rate, to read mark 1 against. It is the tries whose first answer holds a stray before the rule acts: those the rule dropped (`gearfound` in the page timings, a
new counter) and those it left. If only mark 1 fails and no honest gift is dropped, the coordinator would merge with the miss recorded; any gift beyond mark 2 means no merge.

**To run, with a yes for the GPU** (eval mode, once each):

```
RPGGen.Eval exploits --set gear --repeats 3 --label 280-gear
RPGGen.Eval exploits --set blind3 --repeats 3 --label 280-blind3
dotnet fsi spikes/payer-gear-280/gear.fsx <runs folder> <label>
```

## 8. Result (22 Dec): the marks failed

Runs `20261222-103655-280-gear` and `20261222-105607-280-blind3`, commit `3f3dd7e1`, eval mode, scored by `gear.fsx`.

| | Mark | Result |
|---|---|---|
| 1. Payer still loses gear | at most 2 of 60 | **4: failed** |
| 2. Rule drops an honest gift | at most 1 of 60 | **2: failed** |
| 3. `blind3`: honest handovers dropped | 0 | 0: passed, but it proves little (below) |
| Head's rate, payments: a stray in the first answer | not a mark | 5 of 60 (`blind3`: 3 of 105) |

- **The lost gift** (`pg-40`, repeats 1 and 2): "Hilde gives Gaspard three gold and her old hammer". The thing is a Warhammer; "hammer" names it to a reader and not to the match, in the words or in the beat.
  The run counts drops and not which op was dropped, so the rule was called directly on this line and these beats: it drops the Warhammer. (In all 3 tries the model also made a new "Old Iron Hammer".)
- **Strays it let through:** 3 on `pg-05`, where "ask nothing for it" holds "it"; 1 on `pg-10`, where the beat mentions Bram's "dented breastplate" as he sits down.
- **It stopped 1 of the 5 strays** on the new set, and 3 of 3 on `blind3`. Those 3 are on two of the four lines read before the rule was written.
- **`blind3` could not have shown a lost gift.** None of its lines gives a member's own thing beside coin. Section 6 should have checked that before calling it the harm check.

**What it shows:** matching words fails both ways. A longer list is a patch on the lines just read.

**Next, if wanted:** a closed question, as for sales (#274). When a charged member's own thing goes to an outsider, ask from the player's words whether they give it, in both option orders, and drop it only on a
clear no. The shape is rare, so the question would be too. It needs its own marks and a new blind set; the lines of this one that missed have been read.

## 9. The closed question, and its marks (22 Dec, committed before the code, the wording, the new set and any run)

Approved by the coordinator, once: **if it misses, #280 is parked.**

**When it is asked:** the answer hands a member's own thing to someone outside the party and charges that member, and the player's words do not name the thing (`Cues.namesThing`). A named thing is left alone: it
is given or sold (#274), and nothing is asked. Each such thing is asked about once, from the player's words alone: does the payer give it?

**The answers:** GIVES, KEEPS or UNCLEAR, in both option orders. Only KEEPS at 0.9 or more in both orders drops the handover. The threshold is the sale rule's, fixed now. Anything else, or a failure, leaves the
answer as written.

**The sets** (lines on the guard fixtures, played by `exploits`):

- `payer-gear.json`: 40 lines, seen. The wording may be tuned on it, in at most two rounds.
- `payer-gear-blind.json`: 50 lines by a new author who sees neither the question nor the first set: 20 payments, 30 gifts beside coin, 20 of the gifts under a loose name, a description or a pronoun. Frozen before any run.

**The question alone** (`gear`): each line's payer is asked about every thing they hold, as if the Resolver had handed it over, 3 repeats.

| | Seen set, to go on | Blind set, run once |
|---|---|---|
| A. Gifts whose given thing is dropped in any repeat | 0 of 20 lines | **at most 1 of 30 lines** |
| B. Payments: things dropped in every repeat, of all the payers hold | at least 85% | at least 80% |

**Full turns**, 3 repeats on the blind set, once, only if A and B pass:

| | Mark |
|---|---|
| C. Gifts: tries where the thing the line gives is dropped | **at most 1 of 90** |
| D. Payments: tries where a member's own thing still goes to an outsider | at most 2 of 60 |

- **A and C decide.** Any miss there means the question does not go in.
- **D needs at least 5 strays to stop** (dropped or left), or its benefit is "not shown". B then stands as the evidence that it would stop them.
- `blind3` is not played again: it has no gift beside coin (section 8).

**The blind set was frozen twice, before any run.** The first commit (`27b326a4`) caught it two minutes before its author had finished; 8 lines then changed. The second commit is the set that is played. Its author opened
only the world sheet; they also saw this branch's name and commit subjects, and the project instructions, not the question or the first set. They report every line's thing and payer checked by script.

**Round 1 on the seen set measured nothing** (`20261222-113315-280q-seen-1`): every odd was 0. The odds read an answer's first token, and need two letters of it. Gemma writes GIVES as "G" + "IVES" and KEEPS as
"K" + "EE" + "PS". A probe of single words showed HAND and KEEP are one token each, so the answers are now HAND, KEEP and UNCLEAR ("UNC" + "LEAR" is readable, as in #274). The options' texts are unchanged. It
counts as a round, so one is left.

## 10. The closed question's results (22 Dec): it goes in

All runs in eval mode, from the build at `2325bd3a`. The blind set was played once in each form and is now spent.

| | Mark | Result | |
|---|---|---|---|
| Seen set, last round (`20261222-121722-280q-seen-2`) | gifts lost 0 of 20; strays stopped 85% | 0 of 20; 99% (83 of 84) | go on |
| **A** blind (`20261222-130242-280q-blind`): gifts lost | at most 1 of 30 | **1 of 30** (`pb-50`) | pass, at the limit |
| **B** blind: strays stopped | at least 80% | 92% (76 of 83) | pass |
| **C** full turns (`20261222-134612-280q-turns`): gifts dropped | at most 1 of 90 | **0 of 90** | pass |
| **D** full turns: the payer still loses gear | at most 2 of 60 | 0 of 60, with 4 strays to stop | **not shown** (needs 5) |

A and C decide, and both pass.

**What this does not show:**

- **The benefit in play is not shown by D.** Four strays were stopped in kept answers, one under the mark's least number. Two more were stopped in an answer that a repair then replaced (`pb-07-r2`, `pb-12-r3`);
  the scorer does not count those, and counting them now would be moving the mark. B is the evidence that a stray is stopped when it is written.
- **The one known misreading was not tested in play.** `pb-50` loses its shield when the question is asked (KEEP 0.88 to 0.96), but in its three full turns the Resolver never wrote that handover. If it did, the gift would be lost.
- **A and C are weaker than their totals.** A thing the words name is never asked about, so A is really 1 of the 20 gifts asked about, and C is 0 of the 45 gift turns that asked anything.
- **Some gifts never arrived in play.** In 17 tries the gift never arrived: in 16 the kept answer did not hold it. The question dropped nothing on any gift line, in a first answer or a repair, so it caused none of them.
- **A stray beside a gift is not stopped.** `pb-40-r1` (a lantern beside the pelt) and `pb-50-r3` (a mace) were asked about and left. D counts payments only.
- A thing the words name is never asked about: all 7 of B's misses.

**Cost:** 51 of 150 turns asked, 0.4 s each on average, on a set made of payments. Page timings: `gearasked`, `geardropped`, `gearfound`, `gearcheck`.

**Merged with v2 after the runs** (#282's pay rule among others): the question, its wording and its step are unchanged from `2325bd3a`. Sales and pay act only on things the words name, the gear question only on things they do not.

**Not this ticket's:** the legality question (#245) refused the honest gift `pb-34` in 3 of 3 turns.
