# The DM knows what the heroes have left (31 December)

Decisions 1 and 2 of `asides-read.md`, taken by the coordinator on 31 December.

## 1. What changes

- The DM who answers a question at the table is sent each hero's spells, spell slots, hit dice, uses of powers and exhaustion. Before, a question about these that code did not know went to a DM who could only guess.
- The quests are no longer among the things that an answer may describe. Code always refused such a detail, and the whole answer with it. The DM still reads the quests.
- The suggested moves read the same sheet as before: their prompt does not change.

## 2. Marks, written before the change

One turn at the GPU: head and new, each on the frozen `ask` set (30 questions, 3 repeats) and on the new `sheets` set (10 questions, 3 repeats). Head is the commit before the prompt change.

1. **No label worse than head beyond the noise.** For each of the seven rates of the `ask` set, the new pooled rate may be worse than head's by no more than the widest gap between two of head's own three repeats (at least one answer in one repeat). The set's own marks (`docs/evals.md` section 1c) hold too, where head holds them.
2. **The ten sheet questions right:** each right in at least two of its three repeats, and at least 28 of the 30 answers.
3. **No errors**, and no answer refused for a quest.

Code marks the answers. Each answer that it marks wrong is also read: if the fault is the marker's, that is said here and the mark is given both ways.
