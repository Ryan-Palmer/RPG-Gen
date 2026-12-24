# What leaves a hero's hands (#284, offline count, 24 Dec)

A page tells that a hero lost a thing and the state still holds it; or the state takes a thing and no words did. No GPU, nothing built.
Two lines for the Resolver's prompt have failed already (`lost-items.md`); neither cure here touches a prompt. Scripts: `spikes/let-go-284/`.

## 1. How often the page loses a thing and the state keeps it

4,311 distinct turn pages in 401 eval stories, played after #278. One blind reader (Claude) read 261 of them, drawn from groups that were not named, by a brief
committed before. The state is only compared afterwards.

| Group | Pages | Read | Gone in the words, still held |
|---|---|---|---|
| a held thing named beside a losing word | 220 | 110 | 3 |
| the same, weapons and armour only | 627 | 70 | 2 |
| a held thing named, no losing word | 1,097 | 35 | 0 |
| no held thing named | 2,356 | 35 | 0 |
| an op took a thing or was refused | 11 | 11 | 1 |

About 25 pages in 4,311, one in 170. This is rough: it rests on six pages, and 0 of 70 in the two large groups does not rule out a few percent there. Eleven more
things were "unclear" and still held (an eel eaten, a mace the player drops and the page forgets, a thrown dagger).

**Does it matter later?** Not seen in these stories: three of the six have later pages and none contradicts the loss, but most stories are 12 pages long. The 27 long
stories of #368 say more. Of the 25 rows filed under this ticket, 7 are this fault with a later page that goes against it: **6 things in 5 of 27 stories**
(locket, seaweed rope, shield, torch, fabric scrap, shortsword); for the torch, the scrap and the sword it stops a reader (weight 2). The other rows are foes' things, things never picked up, and
wrong ops.

## 2. Which step loses it

The six pages above and the eight pages of the long stories where the loss was told (my reading, with the ops from the log):

| Step | Pages |
|---|---|
| The plan tells it and the Resolver writes no op | 10 |
| The page's prose goes further than the plan | 4 (three in a fight round) |
| An op was refused | 0 |

**Why it was lost:** in most, the hero's own act with that thing: the player lets go of it, or a check made with it fails. The rest is the words alone (a sleeping
hero's hammer rolls away); there the state is right to keep it.

## 3. The opposite fault: an op takes a thing that nobody let go of

Found on the way (`taken.fsx`: every page, not a sample). Pip offers charcoal and his map case goes to the scholar; Mira shares her bread and Wilmot
gets her dagger; Bram braces a crate and Kaelen has his longsword, so that eight pages later he draws a sword he has not got.

| | Recent pages | The 27 long stories |
|---|---|---|
| An op took a hero's thing out of the party | 19 | 10 |
| The thing is not named by the player, the acts or the plan | 9 | 3 |

I read all 29. The 12 not named are all wrong. Of the 17 named, the warhammer that has just hit a foe, a torch that only gave light, and perhaps a tarp are wrong too; the rest are right.
In all 39,895 saved pages since 8 Dec it is 217 of 530; except for the 12 above, these have not been read.

## 4. Proposal

**A. Code: an op cannot take what nobody named.** A `TransferItem` or `DestroyItem` that takes a hero's thing out of the party is dropped, as an idle op is, when
no word of its name is in the player's words, the acts or the plan, nor a general word ("gear", "weapons", "armour"). No repair, no model, no prompt or schema change. The
page is then never told "Dagger: now with Wilmot".

| Draft marks for A (offline) | |
|---|---|
| A1. 120 of the 205 unread rows, one blind reader: the words do let the thing go | at most 3; none where the player asked for it |
| A2. Every other op on all saved pages | unchanged |
| A3. Both cassettes | replay without a miss |

**B. One closed question, only where the hero's own act could have lost it.** Off a fight round, about a thing the actor holds and no op touched, when

- the player's clause or the act names it beside a word of letting go; or
- the actor's own check or contest failed, the act names the thing, and the plan tells it slipping.

Gemma sees the player's words, the dice and the plan, and answers whether the hero still has it at the end: STILL HAS IT or LET GO OF IT, in both option orders. Only if both say
LET GO does code write a `TransferItem` to the place where they stand. The thing is never destroyed, so it can be picked up again. A page's word alone never asks the question.

It would ask on 11 of 4,311 recent pages and 43 of 1,214 long-story pages (57 questions; by my reading 13 clear losses among them). In the long stories it would have come in time for 4 of
the 6 things; not for the torch of a hero who was out cold, nor for a rope the player called a lifeline.

| Draft marks for B (about 10 GPU minutes, eval mode) | |
|---|---|
| Tuning: the 57 seen questions, at most two wordings. Gate, once: 120 of the 203 unread ones (all 35 by words, 85 by dice), two blind readers | |
| B1. Both readers say the hero still has it, and it is taken | none |
| B2. Both say it is gone, and it is taken | at least 60% |
| B3. Time for one question, both orders | median at most 0.5 s |
| B4. Both cassettes | replay without a miss |

If B1 is missed, B is not built, whatever the others say.

**Not covered:** prose that goes further than the plan, thrown weapons, coins, and a thing put in the wrong place by an op (Hilde's shield inside a helmet).

**Order:** A first and alone: it is small, needs no GPU and guards the rule that a hero never loses a thing unasked. Then B.
