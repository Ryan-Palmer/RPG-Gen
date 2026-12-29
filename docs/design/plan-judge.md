# A judge of story plans, and how to know that it works

29 December 2026, for #365. **Paper only: nothing is built or run.** Ryan's idea: let the judge first judge a work that we know is good.

## In short

- **Do we need one?** Only when two ways of writing plans are to be compared: the act writers of #365, or a change of the planner. Not as a standing score.
- **What we have:** one question, "does the plan hang together?" (`act-journey.md`, section 11). Two draws of the same request scored 18 and 19 of 24, but 7 of the 24 worlds changed their answer. It cannot say what is wrong.
- **The design:** five closed questions, proved on known good plans and on the same plans damaged on purpose. A question that cannot tell them apart is thrown away.
- **Cost:** about 250,000 tokens for the first half, which can stop it, and about 600,000 for all.

## 1. The sheet

One plan at a time. Each answer comes with the words of the plan that it rests on; an answer with no such words counts as the worst one.

| | Question | Answers, best first |
|---|---|---|
| Q1 | At the end of act 1, what does the party have for the next act? The same for act 2 | A REASON AND A PLACE, ONE OF THEM, NEITHER |
| Q2 | Could acts 2 and 3 change places and the story still make sense? | NO, YES |
| Q3 | Does the last main event settle the ending question? | YES, PARTLY, NO |
| Q4 | If the party misses any one of the smaller events, or takes them in another order, can it still come to the act's main event? | YES, NO |
| Q5 | For each act: is something different for the party when it ends? | YES, NO |

**Likeness is asked apart, of two plans at once:** "With the names changed, are these the same story?" SAME, NEAR, DIFFERENT. A single plan cannot show it.

## 2. The known good and the known bad

**Eight works:** the game, three published adventures whose own form has three parts (nothing forced into three), and four plans of our own. Ours are needed because the judge will be used on that kind of text. They are picked before any reader sees them, and each must have the
things that the damage takes away.

**Six versions of each,** all of the same form and nearly the same length (about 375 words, like our plans):

| Version | What is done | The question that must fall |
|---|---|---|
| Good | nothing | |
| Swapped | acts 2 and 3 change places and numbers | Q2 |
| No answer | the last main event becomes another event with the same people, which settles nothing | Q3 |
| No link | the sentence that gives the reason and the place at the end of act 1 becomes one that gives neither | Q1 |
| One road | the smaller events are made to need each other, in one order | Q4 |
| Harmless | the cast in another order, a few words changed | none |

- Nothing is simply cut: a gap would show the damage by itself.
- Q5 has no damage of its own. It is reported and decides nothing.
- For likeness: a work against itself with new names must be SAME, and two different works DIFFERENT.

## 3. The traps

1. **The judge knows the work and praises the name.** Every name is changed, and so are the kind of world and the thing at the centre of the story. Only what causes what is kept. After its answers the judge is asked: "Do you know this story? Which work is it?" A work that is named rightly is out, whatever it scored.
   If two of the four are out, there are too few anchors, and the calibration stops. "I do not know it" is no proof, so the twins below carry the weight.
2. **A published plan is polished.** So a work is compared only with its own damaged twin, written by the same hand.
3. **The retelling is by a model that knows the works.** Whoever retells writes down first what ends each act and what sends the party on, from the outline alone; where the outline does not say, the work is not used.
4. **One reader sees one version of a work.** Two twins side by side give the damage away.
5. **The score becomes the aim (Goodhart).** How far our plans are from the game is a number to look at. It is no mark, no gate, and no reason for a change. The anchors and the sheet are never shown to the planner or put in a request, and nobody words a request with the anchors open. For that distance alone, ours are first retold by the same hand.

## 4. The run and its marks (frozen before any plan is damaged)

- **48 plans, 6 readers with 8 plans each,** one version of each work, spread so that every reader has each kind. Then the same again with 6 fresh readers. They are told only that they read plans for games.
- **A question holds** if, in **each** of the two readings, the good plan is answered better than its twin in at least 7 of the 8 works. The same answer for both counts as a miss.
- **Harmless:** at least 90% of the answers are those of the good plan. Else the judge moves by itself, and none of it holds.
- **The two readings** give the same answer at least 8 times in 10.
- **Q1 must hold,** as it is the one that #365 needs. If it falls, or two of the four fall, the whole judge is thrown away. No second wording on the same plans.
- **Stop after the first 6 readers** if Q1 or two others have already missed.
- **Likeness:** 8 pairs that are the same and 8 that differ, two readers: at least 7 of 8 right in each.

**Its limits, if it passes.** It finds large faults that somebody made on purpose. It is not shown to rank two decent plans, and it says nothing of whether a plan is fun. The readers are one model, so two readings are not two opinions; a few plans marked by Ryan would be worth more.

## 5. What it costs

Tokens, reckoned from this: a plan is about 550, and a small agent here used about 40,000 in all, nearly all of it what every agent is given before it begins.

| | Tokens (a guess, within about half as much again) |
|---|---|
| Writing the anchors and their twins | 40,000 |
| First 6 readers | 250,000 |
| Second 6 readers | 250,000 |
| Likeness, 2 readers | 80,000 |
| **In all** | **about 600,000;** about 290,000 if the first half stops it |

No GPU. Not before 30 December, 12:00 UTC, when the week's tokens begin again.

**A cheaper way for #365 alone:** Q1 by itself, on the plans of its own trial, with a "no link" twin of four of them mixed in unmarked. If the readers do not catch the four, their answers on the rest do not count. That needs about 2 readers more than the trial has. **I would do this first,** and build the whole judge only when the planner itself is
to change.
