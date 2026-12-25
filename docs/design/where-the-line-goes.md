# Where the player's line takes the party (#435)

25 December. The paper before this one is place-first.md. The button's part is built apart (`claude/button-moves-435`).

## 1. What the saved stories say

620 different lines from 24 runs since 22 December, off fights: 420 drawn by chance, 200 more by chance among the lines with
a word of going. Two readers labelled each line from the line, the end of the page before and the known places; neither saw
what the log did. They agree on 601. (`spikes/line-goes-435`: `draw.fsx` makes the set again, `labels.tsv`, `score.fsx count`.)

Of the 420 drawn by chance:

| The line | Lines | Moved on its page | On the next page | Neither |
|---|---|---|---|---|
| takes the whole party out of the place | 50 | 13 | 4 | 33 |
| - to a place that they know | 10 | 4 | 2 | 4 |
| - on, or to a place not in the list | 40 | 9 | 2 | 29 |
| takes one hero out, not all | 22 | 4 | 2 | 16 |
| a few steps inside the place | 148 | 7 | 3 | 138 |
| talk, look, search, plan | 187 | 4 | 13 | 170 |
| the readers differ | 13 | 1 | 0 | 12 |

- About one line in eight takes the party away, and one in four of those moved it. So the coordinator's rough count holds.
- Of the 37 with no move on their page, today's move question was not asked on 35.
- **Four in five go to a place that the state does not have.** `Toward` names a known place, so by itself it reaches 10 of the 50.
- **On 25 of the 37 a hero lost a roll**, though the readers find that only 1 of the 37 needs luck or skill to get there. A rule
  that any lost roll stops the party, right for the button, would leave most of these lost.

## 2. Earlier tries that read the player's line

It is not so that none did. #348 asked before the page where typed words send the party, for places half an hour away or
more, and failed three times (travel.md section 13): the place was read well, and lines that do something here first were not.
#502 read the line and the place after the Resolver. This question differs: near places too, "a place not named here", "not all
of them go", and a line that does something first may still go. The unread set of #348 stays unread.

## 3. The question

One closed question, letters for answers, asked in two orders (`ask.fsx`): where do these words take the whole party? Nowhere /
each of at most six known places / a place that is not named here / not all of them go. A letter counts only when both orders
give it the limit.

## 4. Marks, written before any answer

The lines are in two halves by run: 240 to word the question on (runs whose pages were read for this ticket), 380 as the gate
(set.json, sha256 6c566f6fd132ff5a…), asked once. The gate has 50 lines that go, 36 where one hero goes, 284 where nobody does, 10 in doubt
(reported, not marked). The limit is chosen on the first half, at 0.8 or higher.

1. Harm: of the 284, at most 3 are sent away. Of the 36, at most 2.
2. Help: of the 50, at least 25 are sent away.
3. Place: of those sent to a known place, at most 2 to a wrong one (a line to a known place answered "not named here" is counted
   apart).
4. Time: half of the questions within 0.6 s, both orders together, when nothing else runs.

If mark 1 or 2 is missed there is no second gate: the design is dropped or changed, not the marks.
