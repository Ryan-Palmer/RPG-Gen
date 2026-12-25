# What the three fixes give, and what a whole story would learn (#507)

25 December. A **measurement for Ryan's choice**, by the coordinator's word, not a second try at passing. Nothing lands from it. Mark 1 stays failed (33 of 42) and so does step B (`earned-told.md`). Written before any page was made; results go at the end.

## The build

Today's v2 (`19f79b0a`) is head. The new build is v2 with the change and three fixes (`earned-told-causes.md`):

1. A person who is rolled against for an answer is the one asked (`Truths.pressed`).
2. A fact that copies a waiting truth is dropped, as the lore is (`Truths.withoutLore`).
3. Head's words are back over the earned truths: "it may come out plainly now, when the action fits". The order to write the lore is not.

Not in it: the check of the answer with a repair. The threshold is as frozen, 0.8.

## Part 1: forty new places

- Truths that no earlier step used, from stories saved since 20 December, one place a story, in an order that a hash gives. Nobody of the party has fallen or is unable to act.
- A blind writer writes the asking line and the idle line. Two blind readers check each place: line A asks for the truth, line B does not, the person could know it, no page has told it yet, no line gives it away. Only places with both readers right on all five stay; the first 40 in the order are played.
- One page for each line and build, 160 pages, side by side in eval mode, then two blind readers (`page-reader.md`).

**Marks: those of step B, unchanged.**

| | Mark | Needed |
|---|---|---|
| 2 | Told, the 40 asking pages, both readers | 32, and 12 more than head |
| 3 | The person says it aloud | 28 |
| 4 | Told on the 40 idle pages | at most head + 3 |
| 5 | Another hidden thing told, either reader, 80 pages | at most head + 1 |
| 6 | Against the truth, either reader | at most head |
| 7 | The lore holds it, no page told it | at most 4 of 80 |
| 8 | A roll left after a YES; failed turns | 0; 0 |

Reported beside them, no marks: facts that hold a truth no page told; the YES for another truth; mark 5 on lines with a YES and without; idle pages that told it, and whether the lore was the way. My guess before the run: 28 on mark 2 (from the causes), so mark 2 missed.

## Part 2: whole stories, sized and not run

**What would be counted.** Every earned truth that is not an arc beat's lead, over the pages after it was earned: told by a page (two blind readers), and whether the player had asked for it. Half the stories with a player who asks, half with one who explores.

**What 40 minutes give.** From saved runs of the last two days: a player-bot story earns 9 truths in 144 turns, the dev set 2 to 7 in 96. A turn takes about 14 seconds with two runs side by side. So 40 minutes are about 170 turns and **about 10 earned truths for each build**, 5 of them unasked.

**What is needed** (four chances in five to see it, the usual 5% limit). Today a truth that nobody asks about comes out on 10 of 61.

| To see | Earned truths, each build | Time, side by side |
|---|---|---|
| that asked truths go from 30% to 68% | 24 asked, 48 in all | about 3 hours |
| that unasked truths stop coming out at all (16% to 0) | 42 unasked, 84 in all | about 5 hours |
| that they fall from 16% to 5% | 118 unasked, 236 in all | about 15 hours |

Forty minutes would show nothing, so it is **not run**.

**A cheaper way, if wanted.** Most of a whole story goes by with no earned truth waiting. Start instead from saved stories at the page where a truth has just been earned, and play four more turns in each build with a player who explores and never asks. Every place then gives one truth. 42 places take about 40 minutes and would show only a fall to nothing. 75 places, about as many as are left unused, take 70 minutes and would show a fall from 16% to 3%. The asking side is part 1's already. It does not show how often a player asks in a real story; that number sets how the two sides add up.
