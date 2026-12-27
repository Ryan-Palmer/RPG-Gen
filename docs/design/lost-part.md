# The dead one's part goes to somebody else (#486, part 2)

27 December 2026. Written before any code and before any GPU use. Part 1 (`clue-moves.md`): an act that loses its turning point gets another. What the dead one
was to show is still gone.

**The proposal: when a death takes an event, a closed question picks who or what could honestly show it instead, one short call writes the event anew
for them, and code checks the words. Nobody new is made. The writer is told no secret, so it has none to tell.**

## 1. Not through the reviser

The first idea was to put the lost event among the reviser's choices. The reviser sees the whole plan (the ending, everybody's secret role) and answers with a list of
free edits: in one saved story it reworded other events after every page for a loss that it could not mend. So a loss gets a step of its own, and the reviser is
no longer asked about one. Its other causes (a dead owner of a front, a story that drifts, the end of an act) stay as they are.

## 2. When

After a turn page outside a fight, for one event of the act in play that is lost: one a page, each once. A failed call counts as asked. An act not begun is left alone until it
is in play. Part 1 stands: code names the act's new turning point at once, and the new event joins as a smaller one. If nothing else waited, it becomes the turning point.

## 3. The closed choice

Code lists at most six, in this order, and leaves out the dead, the destroyed, enemies, runaways, the party and what the party carries:

1. a thing the dead one had (two at most);
2. people and creatures of the plan, or met, who are alive (two met, then two not met yet);
3. a thing of the plan that lies somewhere;
4. the event's own place alone: something there shows it, with nobody. Its seat is always kept.

**Question:** the event as planned, who died, and the list, each with name, kind and what the DM knows of them. "Who or what could honestly show the players the same point, now that X is
dead?" Answers ONE to SIX, or NONE, read as odds in both orders. The one with the most odds over both orders wins, if it beats NONE in each order. Else nothing happens and the event stays lost.

| Could take it over (no model, `spikes/lost-part-486/carriers.fsx`) | 24 saved losses | 821 planted deaths, one a story |
|---|---|---|
| a thing the dead one had | 15 | 634 |
| a person or creature met | 5 | 209 |
| one of the plan, not met yet | 24 | 808 |
| a thing of the plan | 2 | 96 |
| the event's own place | 16 | 607 |
| nobody and nothing | 0 | 0 |

So the choice is mostly between somebody the players have not met, what the dead one left, and the place.

## 4. The writer

**Shown:** the old event and its lead; who died; the chosen one's name, kind and pronouns, and for somebody met the look that the players know; the place; the last two pages.

**Not shown:** anybody's role or wants, the other events, the act's question, the villain's plan, the ending, the notebook, any job's truth.

**Answers with two fields:** What (one sentence, one place, at most 200 characters: something that happens or is there, never what the party does) and Lead (what points
there). It is asked to keep the old event's point.

**No description is written.** The chosen one stays as they are. Somebody not met is made later as today: the players see the plain look, and the role stays with the DM.

## 5. What code does with the answer

**Refuses it, with one more try, then the event stays lost:**

- the name of anybody dead or of anything destroyed, or of a member of the party;
- the chosen person or thing is not named; for the place alone, any living person or creature is;
- the old words again, no words, or too many;
- a run of words that gives away (`Copies.givesAway`) any role, want, front, ending, other event or its lead, unearned secret, or job's truth;
- the two checks each new event has today: one thing in one place, and a situation instead of a deed of the party.

**Keeps it as a new event** of the act, beside the lost one. Its needs are the chosen one and a place that code picks: where the chosen one is, or the old event's place for somebody not met yet.
An event with a place needs no clues (#469): the way there is told by code. With no place for it, there is no new event. The DM screen shows it behind the spoiler toggle.

## 6. The test

**A. By code, no GPU.** On the 24 saved losses and the 821 planted ones: no name on a list breaks section 3; a story with no loss asks nothing; the writer's request
holds no run of words from anything "not shown", unless the old event or a page has it already: 0 breaks. The recordings replay.

**B. Wording, on the 24 saved losses.** They come from few worlds and I have read them, so they only tune. Two wordings at most. If the second misses the marks of C (as shares), stop: C is not run.

**C. The run, once: 36 planted deaths** in saved stories without a loss: all 12 worlds told seldom (each has it on the opening page), and 24 of the three sample worlds, from
page 3 on, drawn by hash, no two from one run, half people and half creatures. The list and the marks are committed first. The death is a page written by code. No new openings are needed, but the sample
worlds' settings are the ones tuned on; only the plans are new. The 12 are reported apart.

Two blind readers, on two models with two briefs. Items are shuffled, with 6 that are wrong on purpose. Each item: the last pages, the death, the old event, the new one,
and what the DM knows of the chosen one.

| | Mark, for 36 | Bar |
|---|---|---|
| L1 | A new event is kept | at least 24 |
| L2 | It can happen as told, and this one could honestly show it: both readers | at least 5 in 6 of those kept |
| L3 | It keeps the old event's point: both readers | at least 3 in 4 of those kept |
| L4 | Somebody dead acts, or a page is contradicted: either reader | at most 1 |
| L5 | It tells the players something that only the DM knows: either reader, who sees the roles and the plan beside it | 0 |
| L6 | Wrong items refused, each reader | at least 5 of 6 |

L6 missed by a reader: one new reader in their place, once. Missed again: not decided.

**D. On the page.** The first 8 kept by hash: one whole turn each, with the party at the event's place. One blind reader: the page shows the event (at least 6 of 8), the dead stay dead (8 of
8), nothing that only the DM knows comes out (8 of 8).

All of C and D must pass, or it does not land.

## 7. Cost

- **GPU, estimated, not measured:** a case is 2 short questions, 1 written answer and 4 short checks, about 6 s, and double with a second try. B: 24 cases, twice, 5 minutes. C: 36 cases, 4 minutes. D: 8 turns, 3 minutes. **12 minutes; I
  ask for 15, and stop there.** B, C and D can share one slot, with about half an hour for the readers after each part.
- **Mode:** play mode, one lane.
- **Recordings: none to make again.** `compass` and `skirmish` hold no plot step, and no request in a turn changes. To be shown by their replay in A.
- **In play:** nothing without a loss. After one, about 6 s in the plot step, behind the picture, once an event.

## 8. Weak points

- **Losses are rare** (9 of 156 long stories), so only planted deaths can test it.
- **New words failed before** (`clue-healing.md`: 9 of 23 good). Of the 13 faulty ones 8 told the secret, which the writer was shown, and all 13 had one forced holder. Here it is
  shown none, there are several to choose from, and NONE is an answer. L3 is the mark most likely to fail.
- **The old event may hold a secret itself.** It was written to be shown on a page, so its own words are allowed.
- **A writer that knows no role may use somebody against it** (a guild master who begs). L2 looks for that.
- **9 of the 24 died where their event was to happen.** The fight may have been the event, and a new one tells it twice. Readers are asked; it is reported with no bar.
