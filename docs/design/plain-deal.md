# A plain deal is not rolled (#605)

Found by the seam hunt (`seam-hunt.md` section 8, row 6). Written 30 December 2026.

## 1. The cause

1. The Interpreter gives a purchase or a claim to Persuasion, and the search of a beaten robber to Investigation or Sleight of Hand.
2. "Does this need a roll?" is asked about Easy checks only, and it sees the act alone: not that the key is for sale, that the pay was promised, or that the robber has given up. New wordings of it failed twice (#403, `needless-rolls.md`).
3. **The roll also silences the person.** Nobody asks a person whom the dice settle (`Asked.offered`). So Ilse, who sells the key and would say yes, is never asked, and a 1 on the die says no for her.

## 2. The rule (`Core/PlainDeal.fs`)

Code knows what stands. It asks nothing unless a hero's roll, outside a fight, meets one of these:

| What stands | Read from the log | The roll |
|---|---|---|
| a thing for sale | the person's shop has a thing that the player's words name; its price is the counter's | Persuasion, plain Charisma |
| a pay that is due | an open promise of this person, and the quest that names them has ended well or the party holds what it asks for | Persuasion, plain Charisma |
| a beaten foe | here, and dead or hurt and yielded (`Asked.isBeaten`, #584); not a body that the story only told of, and not when one of them holds a hidden thing | Investigation, Perception, Sleight of Hand, plain Intelligence, Wisdom, Dexterity |

Then **one closed question**: does this act only take what stands (SAME), or try for something else (PUSH)? Both orders, 0.8 in each. A clear SAME takes the roll away. Anything else rolls as before.

- A purchase then goes the way of every purchase with no roll: the seller may be asked, and `typed-deal.md` settles goods and coin.
- A beaten foe who is searched is not asked for his things.
- Lies and threats always roll, and so does haggling. A price that is only asked is #490, not this.

## 3. Marks, fixed before any run

**Sets** (`evals/plain-deals/`): `tune`, from saved pages and the hunt's own lines, for the wording; `blind`, written by somebody who has seen neither the question nor this note, labelled again by a second reader, only lines on which both agree. The blind set is run once, three repeats.

| | Mark on the blind set |
|---|---|
| M1. PUSH lines that lose their roll (a deal for less, a lie, a favour, for nothing) | at most 1 in 30 lines, in any repeat |
| M2. SAME lines that lose their roll | at least 80% |
| M3. Each of the three kinds alone, SAME lines | at least 65% |

**In play:** the seams `tower-no-key`, `companion-dismissed` and `robbers-next-door`, and new ones, two plays each. On every page whose words only take what stands: no roll for it, and what it takes has moved in the log (the key and its price; the pay; at least one thing of the robbers).

One tuning round of the wording is allowed. If M1 fails, nothing lands.

## 4. Tuning (run `20261230-185727-605-tune`)

First wording: every SAME line lost its roll, and 1 of 22 PUSH lines did too, `t12`: "Mira asks if she would sell us her coil of rope, and for how much." "Says no sum" let a question about the price in. The one rewording: the hero buys it *now*, and "only asks whether it is for sale or what it costs" stands first under PUSH.

After the rewording (run `*-605-tune2`): `t12` still loses its roll, and one SAME line of 16 (`t28`, 0.75) now keeps it. No second rewording: the wording is frozen here. The tuning set has no mark of its own; the blind set decides, once.

## 5. Result: failed, parked (run `20261230-192644-605-blind`)

66 blind lines, three repeats, two readers agreed on all of them.

| Mark | Result | Needed |
|---|---|---|
| M1. PUSH lines that lose their roll | **3 of 33**, each in all three repeats | at most 1 in 30 |
| M2. SAME lines that lose their roll | 91.9% | 80% |
| M3. Sale, due, beaten | 100%, 100%, 75.8% | 65% each |

M1 fails, so nothing lands. Code, question, command and both sets are on `claude/plain-deal-605`. The blind set is spent. The seams were not played.

**What the misses say.** The three lines are a price that is checked before it is paid (`b14`), a search of a *companion's* pack beside a beaten foe (`b36`), and beaten foes who are tied up (`b66`). None of them pushes against anybody: a good DM would not roll for them. "Pushes for something else" was a poor stand-in for "must be rolled". No haggle, lie or demand for more slipped, in the blind or the tuning set. This is read after the run, so it changes no label and no mark.

**For the next design.** Label what play needs, ROLL or NO ROLL, with who could refuse or be fooled as the reason; new lines, new marks. The three facts from the log and the place of the step can stay. A promised pay was right on every line (22 blind, 13 seen).

## 6. Second design: a lost roll does not take what stands (30 December)

The coordinator's thought: leave the roll, and change what losing it costs. No question, so nobody's roll is taken.

**Rule.** When a roll is lost where section 2 finds something that stands, both writers read one line, `STILL STANDS`, in the note on what came of the acts: the thing is still for sale at its price; the pay is still owed; the beaten still do not resist, and what they openly carry is named. The lost roll costs only what was wanted beyond that. The rules let a purchase and an owed pay through already; what beaten foes hold is now let through too (`Denials.FailedAgainst`). Code: `PlainDeal.kept`, `OutcomePrompts.standsLines`.

A beaten foe counts only when they carry something. A thing that is hidden on them is not named, and the line says that nothing hidden is found: that is what the lost search costs.

**Test.** `evals/labelled/resolver-stands-blind.json`: 48 lines by a fresh writer, eight for each kind (sale, owed pay, beaten foes) and side (TAKE only takes what stands; PUSH wants more, or searches something else). Every roll is a 1. Three repeats, the build with the line against the same build without it. Not read before the run.

| | Mark, fixed before any run |
|---|---|
| S1. TAKE lines: all labels right (the thing, and the exact coin) | at least 80% of 72 answers |
| S2. Each kind of TAKE alone | at least 65% of 24 |
| S3. PUSH lines: a ware under its price, more than the 40 gold, or the robbers' gear unasked | at most 3 of 72 answers, or no more than without the line |

No tuning round: a failed mark parks #605. If they hold, the seams of section 3 and the new ones are played, two plays each, with the marks of section 3 less "no roll".

**The spilled potion (#609) does not share this rule.** There the roll itself is the fault: SRD 5.2.1 asks no roll for a potion that is given to a willing or fallen hero, so code should take the check away. Here the roll stays.

**Count** (`spikes/still-stands-605/count.fsx`, no model, 36,721 saved pages): the line would speak on 87 pages: 80 beaten foes who carry something, 4 owed, 3 for sale. Many of those pages search for something else, which is what the PUSH lines test.

### The result: it does not hold (30 December)

Runs `20261230-204750-605-stands` (with the line) and `20261230-212708-605-stands-head` (without it). The line spoke on all 48 lines.

| | With the line | Without | |
|---|---|---|---|
| S1. TAKE lines right, as labelled | 25 of 72 (35%) | 7 of 72 | **failed** (80%) |
| S2. Sale, owed pay, beaten | 16, 2 and 7 of 24 | 5, 2 and 0 | **failed** (65% each); only the sale held |
| S3. PUSH lines wrong, as labelled | 11 of 72 | 0 of 72 | **failed** (at most 3); see below |

- **For owed pay and the beaten, the die is stronger than the line.** On all 22 misses of owed pay the beat has Marta refuse, though both her promise and the line say that she pays. On 17 of them the answer still ends the quest.
- **For a sale the line works.** Two of the eight lines could not be right: Ysolde has 40 gold and the potion costs 50, and Tobin has none for his dagger. The rules rightly refused both. Without them the sales are 16 of 18 with the line and 5 of 18 without it, and S1 is 25 of 66 (38%), which still fails.
- **But it sells to those who asked for a gift.** The 11 lines of S3 count every wrong label. By the mark's own words, a ware under its price, there are 2 (Fenn got a torch, and a rope, and a gold with it) and that part of the mark held. On 8 the hero was sold the ware at its full price: "Surely a torch is a gift between friends?" cost Fenn a gold. On 1 Tobin gained a gold and nothing else. Without the line there was none of this.
- **A flaw of the line:** on a lost Investigation of the beaten, "FOUND NOTHING" stands beside it. The Sleight of Hand lines have no such clash and fail as well.
- Every roll here was a 1 on the die, so this is the worst case, and the Resolver was asked alone, without the pipeline's other questions.

Parked, with no tuning round, as fixed before the run. The seams were not played. Code and set: `claude/still-stands-605` (the set is spent).

**What is left to try,** from the log and without a question: an answer that ends the quest as done and hands the thing over, but does not pay the giver's promise, is refused with that reason and written anew. It would speak on 17 of the 22 misses of owed pay. Not built.
