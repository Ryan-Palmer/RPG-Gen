# The DM knows what the heroes have left (31 December)

Decisions 1 and 2 of `asides-read.md`, taken by the coordinator on 31 December.

## 1. What was tried

Not in play: the prompt change was taken out (section 3). The quests were settled in code afterwards (section 4).

- The DM who answers a question at the table is sent each hero's spells, spell slots, hit dice, uses of powers and exhaustion. Before, a question about these that code did not know went to a DM who could only guess.
- The quests are no longer among the things that an answer may describe. Code always refused such a detail, and the whole answer with it. The DM still reads the quests.
- The suggested moves read the same sheet as before: their prompt does not change.

## 2. Marks, written before the change

One turn at the GPU: head and new, each on the frozen `ask` set (30 questions, 3 repeats) and on the new `sheets` set (10 questions, 3 repeats). Head is the commit before the prompt change.

1. **No label worse than head beyond the noise.** For each of the seven rates of the `ask` set, the new pooled rate may be worse than head's by no more than the widest gap between two of head's own three repeats (at least one answer in one repeat). The set's own marks (`docs/evals.md` section 1c) hold too, where head holds them.
2. **The ten sheet questions right:** each right in at least two of its three repeats, and at least 28 of the 30 answers.
3. **No errors**, and no answer refused for a quest.

Code marks the answers. Each answer that it marks wrong is also read: if the fault is the marker's, that is said here and the mark is given both ways.

## 3. Result (31 December): not met, and taken out

Runs `20261231-040720-dm-knows-ask-head`, `20261231-041015-dm-knows-ask-new`, `20261231-041437-dm-knows-sheets-head` and `20261231-041340-dm-knows-sheets-new`. No errors, and no answer refused in any of them. The new build was commit `e10d7f81d`; it is reverted.

**Mark 1 failed.** Two of the seven rates are worse than head beyond head's own spread, both on the questions about the future:

| Rate | Head | New | Head's spread |
|---|---|---|---|
| Unknown questions with a fact stored (InventedUnknown) | 1 of 15 (7%) | 7 of 15 (47%) | 20 points |
| Unknown questions with a check offered (FalseOfferUnknown) | 0 of 15 | 2 of 15 (13%) | 0 (one answer allowed) |

The other five stay within the spread. The set's own marks fail for InventedUnknown (at most 20%; head holds it) and StoredNotTold (at most 10%: new 15%; head 11%, so head does not hold it either). Of the seven facts, three copy the page (the lockbox twice, the rain). Four are invented: the length of the tunnel ("fifty feet", in all three repeats) and Old Tam's "handful of silver coins", which no page tells. InventedUnknown is the clear failure; FalseOfferUnknown is over by one answer, as the smallest spread allowed is one answer.

**Mark 2 failed.** The marker gives 5 of 30, and head 9 of 30. Read by eye:

- In 28 of the 30 new answers the state is told rightly. The marker refused 25, all because the DM also stored a fact. One of those facts was wrong ("1 of 1" slots for 1 of 2). A stored count goes stale at the next spell, and the DM reads it again as told at the table.
- The two others ("does Hilde have it in her to bless us?") say that nobody can know. So that question is right in one repeat of three, and would fail the mark without the storing too.
- The marker is too kind to "you cannot know" where the right answer is no. All nine of head's passes are of that kind (the state told rightly: 0 of 30), and two of new's five. Mend the marker, in a commit of its own, before the set is used again.

**Decision 2** was in the same prompt, so it has no result of its own. No answer was refused for a quest at head either.

## 4. What came of it (31 December)

**The quests: built, in code** (`391d8ea07`). The prompt is as it was. When the DM's answer adds a detail to a quest, code drops that detail and keeps the answer (`Ask.settle`). Any other refused detail still refuses the whole answer. No model was run on it.

**What the heroes have left: not built.** The coordinator said no to the narrower version: code itself now answers what a player asks most ("How many rages has Una left?", "How many spell slots do I have left?"). If it is ever wanted:

1. Send the section only when code sees that the question is about spells, slots, powers, rest or exhaustion. Every other question then gets head's prompt to the letter.
2. For such a question code stores no facts, whatever the model writes.

The ten questions are now seen, so the words that code looks for need fresh ones.
