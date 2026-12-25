# A campaign as a file, held against #469 (#514)

25 December 2026. One page, for the coordinator and #469. **No code reads the file.** It is private and has no public copy; here it is described without names. #469 was read on its branch (`book-shape.md`, `HeroAim.fs`); its conditions are a design and not built.

**What it holds.** Levels 1 to 5, one region. 19 in the cast (7 people, 2 creatures, 9 places, 1 thing), 3 acts, 14 beats (2, 9 and 3), one `Turn` in each act. Code found every name that a beat needs in the cast, and 8 of the 9 places in the region file; the ninth is the road where it opens. Who holds which prisoner agrees with the store. People's wants and the places of the clues are from memory.

## Field by field

| In the file | In v2 or #469 | Fit |
|---|---|---|
| `Throughline`, `Ending`, `Opening`, `Acts` (question, front), `Cast`, `Beats` (what, lead, needs, routes) | the same fields of the arc | **as it is** |
| `Turn`, one in each act | the act's big event | **as it is** |
| A beat's place: the one place in its `Needs` | #469 step C: a place on the turning point | **nearly**: all three turns have exactly one place. Better written as a field than worked out |
| `Aim` | the card's line: what the heroes believe, starts with "We", at most 200 characters, names nothing unseen | **no**: it is an order to the party, and there is one for the whole book. It is the first job, not a belief |
| `Truth` | hidden, beside the aim (#337, not in v2) | **waits for #337** |
| `Acts.Region`, `Part` | #469 step B: act 1 is a region | **waits for B.** Here three acts share one region |
| `Acts.Shut`: a place, what is seen, "any 1 of these beats" | #469 4b: one fact that code can check, two ways, one of which can always be met | **no, see below** |
| `Acts.Ends` | an act ends when its turn is told | **not needed**: a line for the writer at most |
| `Opening.Ends` | the intro has no end yet | **waits**: #469 names the gap |
| `CanBeMissed` (9 of 14) | #469 drops the count of discoveries, so every beat but the turn can be missed | **drop it**: not `Turn` says the same |
| `Gives` ("the way to the castle") | nothing | **drop it**: the lock already lists what opens it |
| `Cast.At`: where a person is | people are made where a page first needs them | **missing in v2**, and the field a campaign needs most |
| `Year`, `Levels`, `Source`, `World` | the region file has them | **as data about the file**, not in the arc |

## The three that do not fit

1. **The locks are made of things learned.** Two of the three acts open when any one of four beats is reached, such as "the druid tells the way". #469 does not use "something learned", because a clue can count as found while the player was never told it (#507). Each can be turned into a fact that code holds:

   | Beat | Fact |
   |---|---|
   | a letter names the place | a hero holds the letter |
   | the druid, the ghost or a captive tells | that person is won over |
   | the prisoner is freed | the prisoner is with the party |
   | the map is taken | a hero holds the map |

   What is still missing is the way that can **always** be met: every one of these people can die and both things can be lost. A plain one: a day's search of the wood finds the place, with a danger on the way.

2. **The aim must change and the file has one.** A belief for each act would do: the job; then "somebody took the man who hired us"; then "the mine must not go to the one behind it". They would be what code offers when the heroes have learned it, and #469's own call may word it. A campaign file should give the truth for each act, and leave the wording to that call.

3. **The size.** 19 in the cast and 9 beats in act 2. The arc that the game makes has at most eight in its cast and 2 to 5 smaller beats in an act, by the length the player asked for, and both go into prompts. A campaign would need code to show a step only the act's own cast and the beats near the party. That is work, and nobody has measured it.

## What I would do

Nothing in code before #469's step C has run, because C decides how an event holds its place and its condition. Then change this one file to C's fields and drop `CanBeMissed`, `Gives` and `Acts.Ends`. If it loads into the arc with only `Cast.At`, `Truth` and the region added, a campaign and a made story can be one record, as decided. If more is needed, the file is the wrong shape, not the arc.

**Least sure of:** whether a famous campaign is worth it. The model has read about the best known ones, and may tell its own version over the file's.
