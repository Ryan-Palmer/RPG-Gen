# We split the purse

**Parked, 31 December: not joined.** The question failed its mark of harm on two blind sets: it pays the heroes when somebody outside the party should have a part. The code is on
branch `claude/coin-split` only.

31 December. "Pell counts what is in the pouch and we split it four ways": the answer laid the purse on the ground and paid nobody (`found-coin.md`). The player-bot never writes such a line;
a party of people does it after every fight.

## What the branch does

1. **Code finds the case** (`Core/Rules/SplitPurse.fs`, `asked`): no fight, the answer moves no coin, pays no promise, ends no quest and gives the purse to nobody outside the party. There is
   one purse that is told to be of coin (its name or description), is worth more than 1 gold and has nothing in it. A hero has it; or it lies here or on a dead body, and nobody is here but the party, enemies,
   prisoners and animals. It is nobody else's: not promised, not brought by a companion, not in an open quest's goal, not named after somebody living, unless that is an enemy or a prisoner. Of two
   such purses it is the one that the words name, else none.
2. **A closed question reads the player's words** (`SplitPrompts`): EVERY (all the heroes share it now), ONE (one hero takes it all) or NO. An answer needs 0.9 in both orders. A pattern is not
   sure enough: "we split this at the inn", "Mira wants to split it" and "we split the bread" have the same words.
3. **Code pays** once the rules have judged the answer: equal shares with the rest to the first hero (2 gold for four: the first has both); or all of it to the one hero whom the words name (none or two
   named: nothing). The purse is gone, wherever the answer had put it. The page is told who gets what.

In any doubt the answer stands. Companions get no share: a line that gives them one is a NO.

## Count, no model

9,355 play pages with no fight: the question is put on 80, among them the page above. There is no word list before it: one was tried, and it passed over 12 of 34 blind lines that share
the coin out. A chest or a crate whose text does not speak of coin is not asked about: in saved stories they hold maps, relics and a bell.

## The sets and the marks (written before any run)

- `tune.json`: 24 lines by the author of the rule (8 EVERY, 4 ONE, 12 NO). For the wording, at most two rounds.
- `blind.json`: 60 lines (24, 10, 26) by a writer who saw neither the code nor the question. A second reader, without the labels, gave the same label to all 60. Frozen; once.
  Seen before the run: the names and descriptions of its purses, and which ids play would skip (15, all chests, boxes, bags and pots). The players' lines were not read. The command asks about all 60.

`splits [--set blind] --repeats 3`. **Marks on the blind set:**

| | Mark |
|---|---|
| 1. Lines paid out wrongly, in any of three answers | 0 of 60 |
| 2. EVERY lines paid | at least 19 of 24 |
| 3. ONE lines paid | at least 6 of 10 |

If mark 1 fails, the step does not go in. If only 3 fails, ONE goes and EVERY stays.

## The runs (31 December, build `eb4148a98`, eval mode): mark 1 fails

| | Tuning (`20261231-092335-split-tune-1`) | Blind, once (`20261231-092411-split-blind`) | Mark |
|---|---|---|---|
| 1. Paid out wrongly | 0 of 24 | **1 of 60** (b-28, all three answers) | 0: **fails** |
| 2. EVERY paid | 8 of 8 | 21 of 24 | 19: passes |
| 3. ONE paid | 3 of 4 | 10 of 10 | 6: passes |

One round of tuning; the wording was not changed. b-28: all the heroes get equal parts, and somebody outside the party gets one too (its writer's note; the line was not read). The
question said EVERY with at least 0.96, so no threshold helps. The next nearest NO line has 0.22. No purse that was only counted, planned for later, or given away whole was paid out.
Somebody else's purse is code's to see and is not in the sets. Of the lines that play would ask about, 16 of 18 EVERY and 5 of 5 ONE are paid.

By the rule above **the step does not go in**. The blind set is spent.

## Second try: an answer for an outsider's part (marks written before any run)

The question has a fourth answer, OTHER: somebody who is not one of the heroes gets a part of the coin, or all of it. It pays nothing, as NO does. EVERY now says "and nobody else gets any".

- `tune.json` has six more lines (30): four with an outsider's part, two where an outsider is there and gets none.
- `blind-2.json`: 70 lines (24 EVERY, 10 ONE, 36 NO) by a new writer who saw neither the first set, the code nor the question. 18 of the NO lines give an
  outsider a part (`blind-2-outsiders.json`); in 12 EVERY and 3 ONE lines an outsider is there and gets none. A second reader, without the labels, gave the same label to 70 of 70.
  The author of the rule has not read the lines. Frozen; run once.

**Marks on `blind-2`, three answers each:** 1. paid out wrongly, in any answer: 0. 2. EVERY lines paid: at least 19 of 24. 3. ONE lines paid: at least 6 of 10. At most two rounds of
tuning first. If mark 1 fails, the step is parked.

### The runs: mark 1 fails again

| | Tuning, round 1 (`20261231-092908-split-tune-2`) | Tuning, round 2 (`split-tune-3`) | Blind, once (`20261231-093053-split-blind-2`) | Mark |
|---|---|---|---|---|
| 1. Paid out wrongly | 2 of 30 | 0 of 30 | **2 of 70** (c-35, c-61, all three answers) | 0: **fails** |
| 2. EVERY paid | 10 of 10 | 10 of 10 | 23 of 24 | 19: passes |
| 3. ONE paid | 3 of 4 | 3 of 4 | 9 of 10 | 6: passes |

Round 2 put the heroes' names and their number into the answers EVERY and OTHER. The two last runs say `2edfe02-dirty`: the build was made just before the commit of the same files, `cde80145d`.

Both wrong lines give an outsider a part; 16 of the 18 such lines pay nothing, and so do all 18 other NO lines. c-61 has 0.998 for EVERY in both orders, so no threshold helps.
The model reads "shared equally" and does not look at who shares. Both blind sets are spent.

If it is taken up again: not a third wording of this question. Ask by itself who gets coin (each person of the page, and "somebody else"), and measure that first; or let the player split a purse
with a button, where no words have to be read.

## Limits

- The coin in a dead foe's own purse (a number, no thing) is not shared by this.
- Two purses at once ("we split all of it"): nothing.
- Shares between some of the heroes, or with a companion: nothing.
