# The book as regions (#365, #337, #288)

25 December. **Ryan said go**: A, then C on the three sample worlds, then B. No model was run for the outline. Ryan:

> "I don't want to choose a 'kind of story', no, it's an adventure to be discovered. ... What is a 'kind of story' anyway really? Surely being like 'we have to defeat an elder brain to get the worms out of our head' and
> 'in the upper city' (like bg 3) is trackable and adaptable? And 'starts on a ship for the intro, then into a glade for act 1 which also has the underdark, then act 2 when you go over the mountains, then act 3 in the city.
> The assortment of characters, the beats and clues etc, is trackable and adaptable?"

So no question is ever asked about what kind of story it is, not of the player and not of the model.

Ryan's go, with one change to the first draft:

> "Sounds good, but the 'visible' bit I'm not sure of - we should only know what our characters know. Again, think BG3 - you end up in Act 3 fighting the Elder brain, but everything was open whilst leading you there the whole time."

## 0. The four rules that follow

1. **The players know only what the heroes know.** No map mark, journal line or message says that an event waits, that a condition exists, or which is missing. A shut way is met in the story: they stand at the gate, or somebody tells them. If nobody has been there or heard of it, nothing shows.
2. **The world leads and does not lock in.** The land is open. People, rumours, side jobs and finds lean towards the act's event, so that the player can look back and see that it led there. A shut way or a condition is the exception, with a reason in the world.
3. **The aim is what the heroes believe**, in their words, and it changes when they learn better. It tells no truth they do not have and names no event or place before they have heard of it. No aim yet on page 0: it waits.
4. **Never a dead end**, and the rescue happens in the world (somebody else knows, another way is found), never as a hint from the game.

## 1. The shape

An **aim** the heroes believe. A short **intro**. Then each act is a **region** (many places, people, side jobs, a part below or beside) with one big event waiting at one of its places. The next region follows from what they learned and did.

## 2. Does act 1 end on today's v2? (#288)

**No: 0 of 6 stories.** Three hand samples, the cooperative bot, 24 turns, v2 of 25 December. All six stopped before the big event could come: two of the act's three smaller events must happen first, and at most one did. The full count: `act-end-count.md` (branch `claude/act-count-288`).

There are two faults, and neither is mended by a region: **a page asked to tell an event often does not** (of 46 such pages, 27 had nothing of it and 7 only a part), and **a page that does tell it may not be counted**. Events are offered one at a time, so either one stops the next. In one story a fight destroyed what the turning point was about and no new one was made. Six stories are a description, not a rate.

## 3. What we track today, and what is missing

| Point | In v2 today | Missing |
|---|---|---|
| **1. Aim** | A throughline, an ending question and a question for each act, all hidden. The journal shows only quests that play happened to start: and there may be none | `Aim`, `Why` (which hero, what they lose), shown. `Truth` beside it, hidden, so the belief can change (#337, built on a branch, not in v2) |
| **2. Region** | `World.Regions` with a name and places, the event `RegionOpened`, the sheet, the road out and the leaf before crossing (#365): **built, and nothing writes them**. 151 hand-written place rows with something to see and to ask about (#364). Jobs that start at a place (#272, samples passed, not in play) | Somebody to roll a region. An act that has one. A part below or beside |
| **3. Intro** | `Opening`: a place, a situation, who is there | The intro has no end, and nothing leads from it into a region |
| **4. Event at a place** | A turning point is one sentence and the cast it needs. It has no place. It opens only after enough of the act's discoveries, then comes to the party | A place. A condition the player can see. Clues that lie in the region |
| **5. Adapting** | When an act ends the reviser may make 6 edits: reword or move events, add them, change people nobody has met, the villain of a front, the throughline and the ending. It reads the world as it is: the summaries, quests and how they ended, promises, lore, what was reached, who was met. The next act's smaller events are written when it begins | It cannot change an act's question, what its villain wants, or its steps. Acts 2 and 3 have their big event from page 0. Nothing hands it what was left undone, and the dead are marked only where the party stands: elsewhere they are listed like anyone |

**Point 3, checked against the shut-in worlds** (20 that two readers had called shut in; one fresh reader, `shut/worlds.json`): 10 have an outside to get out to (a gaol, a mine, a barn), so the shut-in part is an intro.
10 are the whole premise (a deep-sea station, a besieged city, a museum, a whale), and the reader found all 10 big enough for eight or more places and a part below: there the region is inside. Two were marginal
(a night ferry, a wrecked airship). So shut-in needs no special case: the region is rolled around whatever the party can reach.

## 4. The steps

| Step | What the player sees | What it takes | Does it end acts? |
|---|---|---|---|
| **A. The aim** | What the heroes believe they are about, once they have something to believe | A call that reads only what the players have seen. No change to the plan | No |
| **C. The big event waits at a place** | They go there; if its condition is met, it happens | A place on the turning point, at most one condition (4b); its own call tells it and records it | The aim of the design; not yet shown |
| **B. Act 1 is a region** | About ten places, a part below, much of it open, things that lean towards the event | Code rolls, one call names; `RegionOpened` | No |

**C was tried before, and parked (#335, 23 and 24 December).** A call that told the event on arrival wrote it on 21 of 23 pages and records it itself, so it has neither fault of section 2. It failed because in 5 cases the party was moved in the game
while the words still had them on the way (#435), so the event followed a party that had left. That fault is **still open**. By the kind of move (136 saved moves, two blind readers, `region-arrival.md`): through a door or down a stair the party is there as the page ends on 33 of 34; setting out to a named place, on 8 of 45; one page later, about 1 in 4 is still not there. A journey from the map's button is safe; typed travel is not (#348). C's design and marks must answer this.

The count of discoveries goes. A condition, where there is one, takes its place. Discoveries are how the heroes learn of the place and of ways in; when the last way to learn of it is lost, somebody else or something found in the world tells of it (moving a lost clue to a new holder reads badly: 9 of 23 good, #486).

## 4a. Step B: the story and its land work together

Ryan, on "plan first, then a region that fits it": "hopefully they can work together? Like, trying to get an ice sword from the fires of Avernus would be weird, and you want the landscape and locations to support the story, not sit alongside it."

1. **Two passes.** The aim and the ending first, loose, as today. Then the region is a closed choice for how well it **serves** them ("where would this be hardest, or mean the most?"), not only whether it could lie nearby. Then the act's event, clues and people are written with the region in hand: its places, people and own trouble carry them. An act's detail is already written when the act begins, so that is the natural moment.
2. **The land pushes back.** The region's own trouble is tied to the aim (same cause, same person, or the same thing wanted), or it is a side job. Nothing important stands there with no link.
3. **Things and foes suit the land, or the misfit is the story,** with a reason somebody can tell (the ice blade is the one thing that does not melt there, so it was hidden there). Never by chance.
4. **Mark:** a blind reader gets the plan with its land, and the same plan with another land swapped in. Can they tell the right one, and say what the swap loses? If it costs nothing, the land only sits beside the story.

Care: planning over places that were rolled first was worse in #327 (36 of 48 plans held, against 48). So the aim and ending come before the land, and "plans hang together" is measured as before.

## 4b. The condition

Ryan: "it might not trigger until conditions are met, just like in all games".

- **A fact that code checks**, never "a page told it".
- **Met in the story, never announced** (rule 1): the guard asks for a pass when they stand before him. No line in the journal or on the screen.
- **Two ways, and one can always still be met.** When a way is lost, code opens another, and the heroes learn of it in the world. No story locks.
- **The exception, not the rule** (rule 2): one for an act at most, many acts none. Which one is a closed choice of the model, "none" among them.

| Condition | v2 can hold it | Who sets it |
|---|---|---|
| A hero holds a thing | yes | play: a gift, a sale, a find, checked by the rules |
| A person won over | yes | the Resolver's judgement, then code's record |
| Coin paid | yes | code |
| Time of day ("after dark") | yes | code's clock; a plain "we wait until dark" would be new code |
| A foe beaten or gone | yes | code |
| A job done | yes | the quest question, then code |
| Something learned | only as "a clue was found", which the player may never have been told (#507): not used | code |
| A way opened | not yet: see 4c | would be new code |

**Shapes for the sample worlds** (their real places; the event differs with each story):

| World | At | Condition | The other way |
|---|---|---|---|
| Compass | the cave at Cliff Ledge | the old hand at the Old Ferry Landing won over, who knows the safe way up | climb after dark |
| Bell | the Customs House | a customs pass, had at the Fish Market for coin or a favour | cross after dark by the water gate |
| Greyhollow | below The Stair Down | the guard of the stair won over or beaten | pay its toll |

## 4c. A shut way

Ryan: "Or an area might not be reachable until conditions are met". A pass under snow, a bridge that is up, a city that lets nobody in, the door to what lies below.

**Core's locked and hidden ways cannot carry this as they are.**

| | Today |
|---|---|
| Who makes a shut way | nobody: every way is made open |
| Who opens one | nothing: no rule or event removes the mark |
| A journey (the map's button), foes | do not go through a locked way |
| **A move the player types** | **goes straight through it** (`decideMoveParty` follows every way) |
| The models | see "[locked]" beside the way in their state |

**What a shut way needs:** the way holds its condition (why, and how it opens); a move through it is refused; code opens it when the condition is met; the page shows why, when the heroes are there to see it. The same code serves a way inside a region and the road to the next.
No new model call, and no change to the plan. **It is the exception** (rule 2): C uses it where the world has a reason.

- **Make it a door rather than a road.** A step through a door ended at the place on 33 of 34 moves (section 4), so #435 hardly touches it. After any shut way opens, the move through it is an ordinary move.
- **The risk:** the state holds them outside and the words may still take them in. A refused gain was still told on 37 of 87 pages (#309). The first mark: of 20 tries at a shut door, pages that show the party through it (two readers).
- **Never a dead end** (a code test): each shut way has two ways to open, one of which can always be met (after dark, or a price), and with all of them met every place is reachable.
- **Alone it ends no act.**

## 5. How code picks a region and what the model writes

The plan's request stays exactly as it is. Two tries at adding a field to it broke plans (#469), and so did planning over rolled places (#327: 36 of 48 hang together, today 48). So **the plan comes first and the region is fitted round it**.

| Part | Code | Model, as a choice |
|---|---|---|
| Which places | Keeps the plan's own places. For each free slot draws 4 rows from the table, by seed | "Which of these could lie near here?" one of 4, or none, read from the odds with the order turned about. No question about the world's kind |
| Shape | Ways and miles; one branch of under-ground rows off one place; a way on at the edge | none |
| Names | Checks they are new | One call names the region and its places (the only free words) |
| The event's place | Offers the plan's places and the region's, never the start | "Where does this happen?" one of the list |
| Side jobs | Rolls them at places of the region (#272) | words them, as built |
| Next region | Draws 3 rows of land at the act's end | "Which follows from what they learned?" one of 3 |

**Least sure of:** whether the choice is a real one (in #327 the model took the first of three in 30 of 48 plans); whether a rolled place suits a world when only the place is judged (the tables carry settings, and code does not know a story's settings without asking), and whether the plan's event still reads true at a region's place (#335: it fitted the story 18 of 24).

## 6. Marks, judged against v2

New worlds of all sorts, by an author that sees no code. **Noise is measured in the same reading:** v2 is run twice, and both go to the same two readers, mixed with the new plans. Readers alone moved 18 to 19 of 24 last time, and 13 to 17 of 20 between readings, so only one reading can be compared. 24 worlds can show a fall of about 4 plans. A pass therefore does not prove the new plans as good: one that is 2 or 3 plans worse in 24 would pass.

| Mark | Pass (of 24) |
|---|---|
| Each plan alone hangs together | new no more than 3 below the lower v2 |
| The region suits the world | at least 22 |
| Code: the event's place is not the start, is in the region and has a way | 24 |
| Readers: the event can happen at that place | at least 20 |
| **A blind reader: does anything shown to the player tell what the heroes cannot know?** | none (lines with a planted hidden name are mixed in, to measure the reader) |
| **Play, from the log** (the bot is given only what a player sees): the party moved to another place and the event was told there | act 1: at least 5 of 6 stories of 24 turns |
| Play: pages that answer and give something; failed turns | no worse than v2; none |

Acts 2 and 3 cannot be reached often enough to count: they are played from a saved act end.

## 7. GPU time (estimates)

| | Minutes |
|---|---|
| A: 24 worlds, one short call each, readers need no GPU | 5 |
| B and C, plans: 24 worlds, v2 twice (about 27 s a start) and new (guess 45 s) | 40 |
| Wording of the choices, on seen worlds | 15 |
| Play: 6 stories of 24 turns (5 to 6 minutes each, as in today's count) | 35 |
| **All** | **about 95** |

## 8. Answered

The aim is what the heroes believe and may prove wrong. Missed things may stay missed. The big event waits for its condition where it has one. The players know only what the heroes know.

## 9. What is left of #337 (27 December, read in the code, no model)

| The ticket asks | In v2 |
|---|---|
| The map shows only what the party knows | yes, by other work: a place the plan made and no page has named is not on it, and no mark says that an event waits (`PlayersView.seenOn`, `Chart`) |
| The journal shows a goal the party believes | **no**: it shows the pages' summaries, and no goal. The aim card (step A) is parked: with its last wording, a line in 6 of 21 cuts where the heroes had no aim |
| Events correct a wrong belief | **no**: v2 holds no belief to correct |
| A wrong belief is never a dead end | nothing to check yet |

- **No code for it is in v2,** so there is nothing to take out.
- **`claude/belief-337` cannot land as it is.** It stands on `claude/events-336` and `act-one-arrival-288`, which #469 replaced, and its belief points at their events.
- **Its first use is served another way:** the way to an act's event is now told by a find or a person (#469), not by a goal in the journal.
- **Still waiting for it:** `Truth` in a campaign file (`campaign-file.md`).
