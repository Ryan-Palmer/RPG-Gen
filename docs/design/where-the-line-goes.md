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

## 5. The first half, 25 December (the gate half is not asked)

Two wordings, 240 lines each, 76 s each. The odds agree on *whether* they go and split over *where*: "chase him into the
woods" is Goat Path in one order and "not named here" in the other. So the answers that lead away are added up first: the party
goes when they hold 0.9 in both orders, whichever place it is. That reading was found on this half, before the gate.

| | Lines that go (34) | Nobody goes (188) | One hero goes (9) | Same place in both orders, right / wrong (12 known) |
|---|---|---|---|---|
| Today, moved on the page | 8 | 3 | 2 | |
| As written, one letter at 0.8 | 13 | 2 | 2 | 6 / 0 |
| Added up, first wording | 20 | 1 | 2 | |
| Second wording, one letter at 0.8 | 18 | 3 | 0 | 9 / 0 |
| Added up, second wording | 28 | 4 | 2 | |

The second wording adds "further down the stairs, deeper into the woods or the cave" and says what the other hero does. Of its
six wrong ones, five have one hero going and the other busy; one is a hero who pushes at a door. No line went to a wrong known
place. Each question takes 0.3 s. **As it stands it would miss mark 1**: 4 of 188 is about 6 of 284, and 2 of 9 about 8 of 36.

## 6. What to build, if the gate is good

1. The question of section 3, second wording, added up at 0.9. About one line in eight gets a yes.
2. On a yes only, a second closed question: do all of them go, or does somebody stay? A sure "all" is needed. #348 found the same
   cure. Not tried yet.
3. The place: the same known place at 0.7 in both orders sets `Toward`, as the button does. Else the Resolver is told that the whole party
   leaves here on this page and is somewhere else at its end: it moves them to a place that the state has, or makes one. If its
   answer does neither, code makes the place with the call that exists (`PartyMove.GoNew`).
4. A lost roll stops them only when the way asked for it. The check's own field tells that, with no question: Athletics,
   Acrobatics, Survival, or plain Strength, Dexterity or Constitution (`PartyMove.goes`, built for the button). Of the 25 lines
   with a lost roll in section 1, this frees 16; the others lost a climb, a carry, a trail or their footing.
5. When the odds are not sure, nothing is told and the page is made as today.

## 7. Too many places

By one reading (mine), of the 40 lines to a place that the state does not have, 9 name one ("the customs house", "the docks"), 14 name a kind ("the
alleyway", "the cave mouth"), and 17 only go on ("further down the stairs"). The first 23 give the new place its name.

Today a story of 21 pages makes 1.4 new places after its opening (94 in 66 stories; the most is 6). If four in five of these
lines made one, that is about 1.2 more, so up to twice as many. Two guards: no new place on the page after one was made, so that
"we climb down a little" twice in a row is one place; and a mark for the stories run, at most 3 new places in 20 pages on
average, and none that the party left on the next page without anything done there, over what today gives.

## 8. Next, for a yes

Build the second question's words on the first half (2 minutes of GPU: only the lines with a yes are asked), commit, then the
gate half once with both (3 minutes). The marks of section 4 stay as they are.

## 9. The second question, frozen before the gate

Asked only of a line that the first question sends away. One wording asked about the heroes together: it cured the door and the
single step, and missed "Pip creeps down while Hilde holds the light" (2 of 9 again). So it is asked of **each hero by name**: do these words take Hilde
away from here? They go when every hero has 0.7 of YES in both orders. On the first half, both questions together:

| | Sent away | Today, moved |
|---|---|---|
| Lines that go | 20 of 34 | 8 |
| Nobody goes | 1 of 188 | 3 |
| One hero goes | 0 of 9 | 2 |

The place is the known one with 0.7 in both orders of the first question, else a new one. Frozen: the words in `ask.fsx`, 0.9 for the first question
(added up), 0.7 for the second, 0.7 for the place (`score.fsx both`). The gate half is asked once, by the marks of section 4.

## 10. The gate half: one mark missed, not built

Asked once, 380 lines, 153 s (run `20261225-435-lines`). The gate half is spent.

| Mark | Allowed or needed | Came out | |
|---|---|---|---|
| 1. Nobody goes: sent away | at most 3 of 284 | 2 | met |
| 1. One hero goes: party sent away | at most 2 of 36 | 0 | met |
| 2. The party goes: sent away | at least 25 of 50 | **22** | **missed** |
| 3. Sent to a wrong known place | at most 2 | 0 | met |
| 4. Half of the questions within | 0.6 s | 0.31 s | met |

Both lines of mark 1 are ones where both readers were unsure ("Mira rushes after them, while Bram gives chase").

Of the 28 that were not sent, the first question let 16 go by and the second held 12. Today moved 16 of the 50, partly
others: today's moves and the question's together are 30. Together they also move 13 of the 284 where nobody goes, against 11
today, and 6 of the 36 where one hero goes, as today. That sum supposes that today's moves stay as they are; no page was played.

## 11. Built on its branch, and the marks for the stories (25 December, before any story was played)

The coordinator said yes to building it, though mark 2 of section 4 was missed (22 of 50, 25 needed). That miss stands, and Ryan decides on the landing with it
in front. `Engine/Steps/LeaveStep.fs` holds the questions: for all 620 lines of the set the text is the one that was measured, and over the saved odds it gives the same 22, 2 and 0.

**How it works.** After the dice, a sure answer becomes a press like the button's. To a known place near by: the Resolver is told, and code makes the move that it leaves
out. To somewhere else: the Resolver is told that they leave, and code enters or makes the place if its answer does not. Not asked, and the page is as today:

- in a fight, for a command or the button, after the party's fall; when captors or a danger's strike hold them, a hero is down or held
  (the words may carry them), or a roll of the way is lost. Typed words keep their rolls;
- with other than two living heroes in the party (one hero, three, or a companion): no such line was measured.

A sure answer changes nothing when the place is a journey away (#348: such lines too often do something here first), or when it is a new place on the page after one was made.

**The stories.** `rehearsal-bell/bell-curious` and `rehearsal-greyhollow/greyhollow-long`, seeds 1 and 2, 24 turns, normal difficulty, eval mode: each has its twin in the rehearsal.
Only Bell has the curious player. Two blind labellers mark every player's line of the eight stories, shuffled, by `spikes/rehearsal/leave-brief.md` as it stands.
In the twins, by the labels of that day: 12 lines take the party away and 1 moved it; the party changed place on 0, 0, 1 and 1 pages; 1 page moved it with no such line; 6 new places in 96 pages.

1. **Help:** of the lines that both labellers call `party`, at least half move the party on that page.
2. **Harm, the question's own:** no page where the question sent the party, and it moved, on a line that both call `one` or `no`.
3. **Harm, the build's:** pages that move the party on such a line: no more than in the twins, by the same labellers.
4. **Places:** at most 14 new ones in the 96 pages (3 in 20).

Told beside them: place changes in each story against its twin; lines that the labellers differ on; what stopped each line that did not move.

**Four stories show only a large change.** About 12 lines will count for mark 1, and one story's lines hang together: from 1 in 12 to one in two would show, from a quarter to a third would not. No page moved wrongly in 96 still allows
one in 30. With fewer than 8 lines that go, mark 1 is not judged. If a mark is missed, the question goes and the button stays.

## 12. The stories: mark 3 missed, so the question goes and the button stays

Runs `20261225-175730-435-typed-bell` and `20261225-181750-435-typed-greyhollow`, build `398f58b2e` (branch `claude/typed-lines-435`), 96 pages, none failed. The twins ran on `e137a9f7b`, before the button and #523;
the button plays no part in typed stories, but the builds differ by more than the question. The two labellers agree on all 192 lines (`stories.fsx count`; labels beside the second run). They are one model: that is not two opinions.

| Mark | Needed | New | Twins | |
|---|---|---|---|---|
| 1. Lines that take the party away, moved | half | 5 of 10 | 1 of 12 | met, with none to spare |
| 2. The question sent the party on a line that stays | 0 | 0 | | met |
| 3. Any page that moved it on such a line | at most the twins' | **2 of 86** | 1 of 84 | **missed** |
| 4. New places in 96 pages | at most 14 | 7 | 6 | met |

Place changes a story: 0, 2, 4, 1; the twins 0, 0, 1, 1.

- **The two wrong moves are the Resolver's own.** The question was asked on both pages and did not send them: "Fenn asks Silas … while Ysolde enters the Shuttered Chapel" (0.97 for one hero going) and "… then
  they prepare to descend". So the mark counted a fault that the question neither makes nor mends, and 2 against 1 is well inside luck. The mark was still written that way beforehand, and it is missed.
- **What the question surely gave is small.** It sent five lines and four of them moved. On one the answer had no move and code made it; on three the Resolver, told so, wrote it. The fifth line that moved was not sent.
  The twins' Resolver also moved one such first line by itself.
- **A hole in the build:** one sent line did not move. The answer entered a new corridor and then wrote a move back to where they stood; code took that for a move that lands (`PartyMove.lands` must ask where they end).
- Not sent of the ten: three by the first question or the second ("continue their careful descent", 0.86 and 0.14), one with 0.40 for a hero who "trails closely behind", one that moved all the same.

The code stays on its branch and is not merged. A next try needs new lines: these stories, the tuning half and the gate half are all read.

## 13. One last test: the rehearsal's next reading (marks written before any story of this build was played)

The coordinator keeps the question for one test more, as four stories could not tell a cause from luck. **If it fails, the question goes for good.** Both misses stand: 22 of 50 where 25 were needed
(section 10), and 2 wrong moves where 1 was allowed (section 12). Ryan hears all three results before anything lands.

**Changed since section 12, and nothing else of the question:** an answer that enters a place and then moves back to where they stood loses the way back (`PartyMove.withoutReturn`).

**The test:** twelve new stories, the three rehearsal sets with seeds 1 to 4, against the twelve of 25 December on the same sets and seeds (`rehearsal-test.md`). Two blind labellers mark every line of all 24 stories, shuffled,
by `leave-brief.md` as it stands (`stories.fsx draw`, then `count`, which gives a to d).

| Mark | Met when |
|---|---|
| a. Lines that take the whole party away (both labellers) move it on that page | at least 50 in 100, **and** at least 25 in 100 more than the old twelve; at least 10 such lines |
| b. Pages where the question or code sent the party against the words | at most 1 in all twelve. Counted when **either** labeller does not call the line `party`, and also when the older move question (#182) moved it |
| c. Every wrong move, whoever made it (both labellers say `one` or `no`) | at most the old rate a page, plus 1 in 100 |
| d. New places a story | at most twice the old: 15 in the old twelve, so at most 30 |
| e. The readers (`score.fsx`) | "the story stops" has a lower mean than the old twelve, and no other fault's mean is worse by 0.75 or more |

Sharper than the coordinator's words: the ten lines of a, and in b either labeller and the older question.

**What it cannot say.** The old build also lacks the button, #523 and all else that v2 got since, so a better mark is this build's and not surely the question's. I read pages of my own build on Bell and Greyhollow, seeds 1 and 2, and the mend comes from
Greyhollow 1: a to d are also told for the other eight stories alone. In e, "lower" by itself is luck half the time; `score.fsx` says whether it is more, and that is told beside it. No build after this one is read on these seeds for this question.

## 14. The result of the last test (25 December): a and c missed, so the question goes for good

Build f8068d41, runs `20261225-*-435-last-*`, 288 lines against the old twelve's 288. The two labellers agree on 571 of 576.

| Mark | New twelve | Old twelve | |
|---|---|---|---|
| a. Lines that go, moved on that page | 17 of 33 (52 in 100) | 8 of 27 (30) | **missed**: 22 points more, 25 needed |
| b. Sent against the words | 0 | | met |
| c. Wrong moves | 10 (3.5 in 100 pages) | 5 (1.7) | **missed**: at most 2.7 allowed |
| d. New places | 16 | 15 | met |
| e. The readers: "the story stops", mean | 2.47 | 2.81 | met as written, but `score.fsx` does not say FELL: more than luck begins at 0.90, and the fall is 0.33. Worst rise of another fault: `other`, 0.44 |

**The eight stories outside Bell and Greyhollow 1 and 2, alone:** a) 13 of 26 (50 in 100) against 7 of 15 (47), so 3 points more; wrong moves 6 against 4; new places 10 against 9. The gain is almost all in the four seeds that were read before.

- The question sent the party 13 times. Each time both labellers call the line `party`, and each time the party moved. It spoke for 13 of the 33 lines that go.
- **Where they went was wrong twice** (Greyhollow 1, pages 14 and 17; seen by the rehearsal session). "Deeper into the darkness", from the bottom of the stairs, took them back up: the question said "a place not named here", and the answer chose the one place it knew. The marks do not ask where, so the counts stand; without those two, a) is 15 of 33.
- Page 18 of that story made a place, entered it and came back, and the mend did not act. It could not: the question about Hilde fell short (NO in one order, YES in the other), so nothing was sent and the page was as today.
- None of the 10 wrong moves is the question's own: all are the Resolver's. In 7 of them the words send one hero away and the whole party goes. The old twelve had 1 such line that both call `one`. So few pages do not say whether this build does it more or luck does.

**All three tests:** 22 of 50 where 25 were needed (section 10), 2 wrong moves where 1 was allowed (section 12), and this one. Mark e is in `rehearsal-test.md`, Readings 2. `LeaveStep`, `PartyMove.typed` and `Settle`'s part for it were never merged and stay out; the map's button stays.
