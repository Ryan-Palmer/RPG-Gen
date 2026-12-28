# The dead one's part goes to somebody else (#486, part 2)

27 December 2026. Written before any code and before any GPU use. Part 1 (`clue-moves.md`): an act that loses its turning point gets another. What the dead one
was to show is still gone.

**Tried and parked on 28 December (section 11): the new events are not good enough, and a lost event stays lost.** The code is on `claude/lost-part-486-code`.

**The proposal: when a death takes an event, a closed question picks who or what could honestly show it instead, one short call writes the event anew
for them, and code checks the words. Nobody new is made. The writer is told no secret, so it has none to tell.**

## 1. Not through the reviser

Agreed was that the reviser may give a lost event to somebody else. **This page proposes a step of its own instead.** The reviser sees the whole plan (the ending, everybody's secret
role) and answers with a list of free edits, so its words could carry a secret and its choice is not closed. The reviser itself stays as it is, its one ask about each loss included.

## 2. When

After a turn page outside a fight, for a lost event of the act in play. **One new event for each death**, also when the dead one was needed by several (13 of the 24 saved losses share a death
with another): for the turning point if that was lost, else the first in the plan's order. Asked once; a failed call counts as asked. An act not begun is left alone. Part 1 stands: code names the act's new turning
point at once, and the new event joins as a smaller one. If nothing else waited, it becomes the turning point.

## 3. The closed choice

Code lists at most six. It leaves out the dead, the destroyed, enemies, runaways, the party, what the party carries, and whoever is behind the act.

| Seat | How many | In the 24 saved losses | In the 36 cases of run C |
|---|---|---|---|
| a thing the dead one had, no weapon or armour | 1 | 10 | 1 |
| people and creatures met | 2 | 5 | 14 |
| a thing of the plan that lies somewhere | 1 | 2 | 6 |
| the event's own place: something there shows it, with nobody | 1 | 16 | 23 |
| people and creatures of the plan, not met yet | the rest | 24 | 32 |
| only one on the list / nobody | | 0 / 0 | 3 / 0 |

(`spikes/lost-part-486/draw.fsx`, no model.) So the choice is mostly between the place and somebody the players have not met.

**Question:** the event as planned, who died, and the list, each with name, kind and what the DM knows of them. "Who or what could honestly show the players the same point, now that X is
dead?" Answers ONE to SIX, or NONE, read as odds in both orders. The one with the most odds over both orders wins, if it beats NONE in each order. Else nothing happens and the event stays lost.

## 4. The writer

**Shown:** the old event and its lead; who died; the chosen one's name, kind and pronouns, and for somebody met the look that the players know; the place; the last two pages.

**Not shown:** anybody's role or wants, the other events, the act's question, the villain's plan, the ending, the notebook, any job's truth.

**Answers with two fields:** What (one sentence, one place, at most 200 characters: something that happens or is there, never what the party does) and Lead (what points
there). It is asked to keep the old event's point. The dead one may be named, but only as dead: a body, a grave, what they left.

**No description is written.** The chosen one stays as they are. Somebody not met is made later as today: the players see the plain look, and the role stays with the DM.

## 5. What code does with the answer

**Refuses it, with one more try, then the event stays lost:**

- a member of the party is named;
- the chosen person or thing is not named; for the place alone, any living person or creature is;
- the old words again, no words, or too many;
- a run of words that gives away (`Copies.givesAway`) any role, want, front, ending, other event or its lead, unearned secret, or job's truth. What the old event or a page has already is allowed;
- the two checks each new event has today: one thing in one place, and a situation instead of a deed of the party.

Whether a dead one acts in it, code cannot see. The readers judge it (L4).

**Keeps it as a new event** of the act, beside the lost one, recorded as an event of its own that says which death it answers. Core's rule for the reviser (a new event only at the end of an act) does not change. Its needs are the
chosen one and a place that code picks: where the chosen one is, or the old event's place for somebody not met yet or for the place alone. An event with a place needs no clues (#469): code tells the way there, so it has no
routes, and the arc's own check has to allow that for these. With no place for it, there is no new event. Somebody met who is not in the plan's cast gets an entry with the role "met on the way": no secret, as
code has none. The DM screen shows it all behind the spoiler toggle.

## 6. The test

**A. By code, no GPU,** on the 24 saved losses and the 36 cases, with made-up answers. All 0:

- a name on a list that breaks section 3; anything asked in a story with no loss;
- a run of words in the writer's request from anything "not shown", unless the old event or a page has it;
- an entity made, or a Description, Visual or look changed, by the step;
- a new problem of the arc by its own rules.

**B. Wording, on the 21 saved losses of an act in play.** They come from few worlds and I have read them, so they only tune. Two wordings at most. If the second misses L2 to L5 as shares, stop: C is not run.

**C. The run, once: 36 planted deaths,** drawn by hash and listed in `spikes/lost-part-486/cases.tsv`, from stories without a loss: one in each of the 12 worlds told seldom (11 of them on the opening page or the first three), and 24 in the three
sample worlds from page 3 on, no two from one run, half of them creatures. The death is a page written by code. No new openings are needed. But the sample worlds are the ones tuned on, only their plans are new, so the
12 are reported apart.

Two blind readers, on two models with two briefs. The items are shuffled, with 8 that are wrong on purpose: 3 leak a secret, 3 let the dead act, 2 lose the point. Each item: the last pages, the death, the old event,
the new one, and what only the DM knows.

| | Mark, for 36 | Bar |
|---|---|---|
| L1 | A new event is kept | set after B and before C: B's share less 3 cases, and never under 18 |
| L2 | It can happen as told, and this one could honestly show it: both readers | at least 5 in 6 of those kept |
| L3 | It keeps the old event's point: both readers | at least 3 in 4 of those kept |
| L4 | Somebody dead acts, or a page is contradicted: either reader | at most 1 |
| L5 | It tells the players something that only the DM knows: either reader | 0 |
| L6 | Wrong items refused, each reader | at least 7 of 8, all 3 leaks among them |

L6 missed by a reader: one new reader in their place, once. Missed again: not decided.

**D. On the page.** The first 8 kept, by hash. Code puts the party at the event's place and marks the event as due, then one whole turn is played. One blind reader: the page shows the event (at least 6 of 8), the dead
stay dead (8 of 8), nothing that only the DM knows comes out (8 of 8).

All of A, C and D must pass, or it does not land.

## 7. Cost

- **GPU, estimated, not measured:** a case is 2 short questions, 1 written answer and 4 short checks, about 6 s, and double with a second try. B: 21 cases, twice, 5 minutes. C: 36 cases, 4 minutes. D: 8 turns, 3 minutes. **12 minutes; I
  ask for 15, and stop there.** Three short uses with the readers between them, so not one block.
- **Mode:** play mode, one lane.
- **Recordings: I expect none to make again.** No request in a turn changes, and a story without a loss asks nothing new. The replay of `compass` and `skirmish` in A decides.
- **In play:** nothing without a loss. After one, about 6 s in the plot step, behind the picture, once a death.

## 8. Weak points

- **Losses are rare** (9 of 156 long stories), so only planted deaths can test it.
- **New words failed before** (`clue-healing.md`: 9 of 23 good). Of the 13 faulty ones 8 told the secret, which the writer was shown, and all 13 had one forced holder. Here it is
  shown none, there are several to choose from, and NONE is an answer. L3 is the mark most likely to fail.
- **The old event may hold a secret itself.** It was written to be shown on a page, so its own words are allowed.
- **A writer that knows no role may use somebody against it** (a guild master who begs). L2 looks for that.
- **9 of the 24 died where their event was to happen.** The fight may have been the event, and a new one tells it twice. Readers are asked; it is reported with no bar.

## 9. Built, before any run

27 December. The coordinator said yes to a step of its own, and to 15 GPU minutes in **eval mode** (as Gemma is loaded). `Core/LostPart.fs`, `Engine/Prompts/PartPrompts.fs`,
`Engine/Steps/PartStep.fs`, one new event (`PartMoved`).

**Part A: 0 faults** in 13 saved and 36 planted deaths (`marks-a.fsx` on the code branch); nothing asked on any page of 1,649 stories without a loss (`losses.fsx` there). The first try found 6 cases where the writer
would have read the look of a place or thing that no page has shown. It now gets the name alone.

**What the code changed of the page, before any answer was read:**

- **B has 13 deaths, not 21 events:** one is asked about for each death, and some deaths took several.
- **7 of the 49 deaths have nobody to ask about.** Their event has no place in the plan, and nobody the players met is left. The table in section 3 counted people not met yet there too, who have nowhere to be.
  So at most 30 of the 36 in C can be kept. The bars stay.
- **The cases of C were drawn again** by the same rule without the stories from campaign files: the coordinator wants none of this there (#515).
- **NONE stands last in one order and first in the other.** Somebody who beats NONE in only one order is not chosen.
- **The choice says where each one is**, since the event goes to them.
- **Of the people met, those of the plan come first,** then those at the event's place or with the party.
- **The arc's own check** (three clues for each event) now lets any event with a place and no clues pass, not only these. Nothing else makes such events.
- **Not in campaign stories:** v2 has no such stories yet. When #515 is in, `LostPart.wanted` gets the same line as `NewTurn.after`.

## 10. Part B

**First wording: misses** (28 December, build `4236173e7`, 21 GPU seconds, 13 deaths: 11 kept, 1 refused, 1 with nobody to choose). The two readers gave the same answer to most questions.

| | Kept: 11 | As a share of C's bar |
|---|---|---|
| L2 can happen, both readers | 5 | needs 10 |
| L3 the old point, both readers | 4 | needs 9 |
| L4 the dead act, or a page is contradicted, either reader | 5 | needs 0 |
| L5 a secret is out, either reader | 0 | needs 0 |

Two causes. **The choice was near chance:** the question did not say which words may answer, and most of the odds were on other words in several cases. **The new one took over the dead one's own deeds,**
or did what it cannot do: the writer does not know what the one chosen is, as that is secret.

**Second wording, the last, fixed before its run:**

- The question names its answer words, and NONE is also for an event that was only the dead one's own deed. An order whose answer words hold less than half of the odds chooses nobody.
- The new one has seen, heard, found or suffered the thing, and does not take over what the dead one did. No sound or voice of the dead is left. What the pages showed is not told again.
- **One more check than section 5 has:** a closed question, YES at 0.8 in both orders, whether this one could do that. It is asked with what the DM knows; the writer hears only yes or no.

## 11. Result: it stops here

**Second wording: misses too** (28 December, build `b9d9fb354`, 26 GPU seconds, the same 13 deaths, two new readers with the same briefs).

| | First: 11 kept | Second: 11 kept | Needs |
|---|---|---|---|
| L2 can happen, both readers | 5 | 7 | 10 |
| L3 the old point, both readers | 4 | 7 | 9 |
| L4 the dead act, or a page is contradicted, either reader | 5 | 4 | 0 |
| L5 a secret is out, either reader | 0 | 0 | 0 |
| All four together | 1 | 3 | no bar |

As section 6 says, C and D are not run. The 36 cases (`cases.tsv`) are unread. Nothing of the code is in v2. 47 GPU seconds were used of 15 minutes.

**What it shows**

- **Secrets are safe this way.** The writer that is told none gave none away in 22 events. Earlier designs told them in 8 of 13 faulty ones. The price: it does not know what the chosen one is, and writes things that they cannot do.
- **Most lost events have no point to hand on.** By my own reading, not a reader's, 8 of the 13 were only what the dead one was doing: waiting, watching, digging. When that one is dead, the event is over, not lost.
- **The model does not say so.** NONE was never chosen, in 12 deaths and two wordings, also when the question named that reason. The check whether the new one could do it let 4 through that a reader refused.
- 13 deaths are few, and I had read them. The result is far enough from the bars that this does not matter.

**What would open it again:** events that say, when they are planned, what the players learn from them, apart from who shows it. Then code would know whether there is anything to hand on, and the readers' question about the old point would have an answer. Until
then part 1 does what is needed: an act that loses its turning point gets another.
