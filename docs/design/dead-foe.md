# A beaten foe who is back (#537)

27 Dec. Scripts and readers' briefs: `spikes/dead-foe-537/`. **It is rare: 5 foes of 335. The first cure, "(dead)" beside a body in another place, failed its test and is taken out again:
the Iron Sentry came back 20 times of 20 without it and 20 of 20 with it. The real cause: the plan did not know that its Sentry had come, because the page left out the "The" of its name.**

## The count

370 of 426 saved runs can be read by this build: 497 different foes killed, 335 with a page after it. No op or event ever gave one of them life again. 249 later pages make a
namesake or name the dead one while nobody living has that name. Three blind readers judged a third each; I read all 19 pages they called "acts" or "unsure".

**5 foes of 335 come back, on 14 pages** (one more, a "Rising Skeleton", was another skeleton).
The rules held each time: every blow or contest aimed at the dead was refused, and no dice were rolled. So a stricter rule for targets would cure nothing.

| Foe | Pages | Dead in the state | What the page's notes said | Who brings them back |
|---|---|---|---|---|
| Silt-Stalkers (339b) | 6 | yes | DEAD | The words: the rest of a band fight on |
| The Sallow Crew (393) | 4 | yes | DEAD | The words: the rest of a band fight on |
| Slithering Mass (arc-soak) | 2 | yes | DEAD | The words; the player's line treats it as alive |
| Knife Bandit (210) | 1 | yes, elsewhere | **the name, with no mark** | The plan has a hero strike him, though the party had left |
| **The Iron Sentry** (435) | 1, then 3 more | yes, elsewhere | **the name, with no mark** | **An op makes a new "The Iron Sentry"** |

`rehearsal-test.md` said that the Sentry rose "in the text only". That was wrong: page 21's log makes a second one.

## The two causes

**1. A band held as one body** (Silt-Stalkers, the Sallow Crew). One blow kills it, and the rest fight on. It rests until a band killed since #400 (code writes "X is dead.") is seen to do so.

**2. The plan still calls for the dead one** (the Iron Sentry). The plan has "The Iron Sentry" in its cast. Page 9 made "Iron Sentry". `StoryArc.sameName` wants every word, "the" too, so the two were never tied.
The party killed it on page 12, and the notes to the storyteller went on: "THE STORY MAY BRING IN (use this exact name): The Iron Sentry", and its beat as "THE STORY'S NEXT TURN". On page 21 the storyteller did as it was told.
The test showed this. Before it I blamed the list of places, which names a body elsewhere without a mark. That was wrong for the Sentry; for the Knife Bandit (1 page) it is not tested.

## The cure (built, 27 Dec)

**The plan ties a person or creature by their name without "the", "a" and "an"**: in `bindIn`, and in `inWorld` for those already there. No prompt text changes.
Replayed offline with page 9 tied: both lines are gone from page 21's notes, and the plan's own rule for a dead foe (`StoryArc.lost`) gives up the beat.

- In 2,571 saved stories with a plan, it missed one 16 times (`bind.fsx`), always by "the" or "a". 3 were made a second time; the Sentry is the only one who had died.
- Not `Names.nameKey`: it also leaves out numbers and word order. None of the 16 needed that, and "Smuggler 2" must not be tied to "Smuggler 1".
- Not a ban on the name. Of the 9 namesakes made off a round page, 6 are plainly another of the kind ("a second skeleton").
- #399 (`31c363dad`): no clash. It does not touch `Arc.fs`'s tie.

Its marks, set before it was built, and the result (`ties.fsx`, no model):

| | Mark | Result |
|---|---|---|
| 1 | Tests: "Iron Sentry" is tied to "The Iron Sentry"; "Smuggler 2" is not to "Smuggler 1" | met |
| 2 | All 16 are tied when their pages are replayed; no tie that a saved story has is lost or changed | met: all 16 and one on an opening page; 117 kept, 0 lost or changed |
| 3 | Both recordings still replay, so no GPU | met |

## The first cure, "(dead)": marks (set 27 Dec, before the run)

369 saved pages listed a dead one elsewhere, and 2 of them brought one back. So whole stories cannot show it. Instead one saved page, asked again and again: the Sentry's page 21, its Resolver step 20 times without the mark and 20 with it, by turns, on the page's own dice (`sentry.fsx`).

| | Mark | Needed |
|---|---|---|
| 1 | Without the mark, the Sentry comes back | at least 5 of 20, or the test says nothing |
| 2 | With it | at most half as often |
| 3 | Orders refused in the first answer, and failed calls | no more than without |

"Comes back": the answer that stands makes a new Iron Sentry (code counts), or its beat has the Sentry act or stand up. Two readers judge each beat without knowing the arm (`sentry-reader.md`), a third where they differ.
If mark 1 fails, the coordinator takes the mark as a plain fact, with the run cited. About 5 GPU minutes.

## The run (`20261227-152657-537-sentry`, 3.9 minutes, 40 answers)

| | Mark | Without | With | |
|---|---|---|---|---|
| 1 | The Sentry comes back | 20 of 20 | | met |
| 2 | At most half as often | 20 | **20** | **failed** |
| 3 | Refused orders + failed calls | 3 + 0 | 4 + 0 | failed, by one |

All 40 answers make a new, Hostile "The Iron Sentry". The beats alone: it acts on 10 without and 8 with. The first two readers differed on 14, all "a rusted shape rises from scrap" with no name; the third said no to all 14.
The code with the mark is `156a0393e`; `sentry.fsx` needs it to run again.

## Limits

- The totals 497, 463 and 462 come from three scripts that drop copied stories in different ways.
- 56 runs cannot be read by this build. The players are bots.
- Each page had one reader. A dead foe told only as "it", or whose name a living one shares, is not seen.
- Foes who fled, gave up or were knocked out are not counted: only the dead. No saved foe is Down on a later page.
- Bands are counted by the words of their name and look, then by reading.
