# A story from a campaign file (#515)

27 December 2026. **Built: the reader, page 0, the card and our own campaign (section "What was built"). No story of it has been played, and no model was asked.** The page replaces the page of 25 December, which held one private file against #469's first design. Read on `v2` (`fec029026`) and on `claude/event-469` (`08cd7e152`).

**In short.** v2 can already hold a whole campaign: the plan that the game writes for itself has the same parts. What is missing is a reader for the file, a map with more than one ring of places, and people who are at home when the story starts. **The file is the same with or without #469.** That branch changes how well its events are met, not what is written down.

## What a file holds, and who can use it

| In the file | On v2 | #469's branch adds |
|---|---|---|
| **Start**: land, place, weather, hour, two heroes | as it is (`OpeningSpec`, as the 16 lands) | |
| **What is going on** as the book opens, and who is there. The goal is heard here, from a person | as it is | |
| **Goal**: the story in one line, and the question that ends it | as it is; only the DM's side reads it | |
| **Three acts**: a question, a danger with 3 to 5 steps, one big event | as it is | |
| **Events**: what happens, what points there, who and what it needs, three clues | as it is: 3 in an act beside the big one (2 or 5 by the length asked for) | |
| **An event's place** | half: once the party knows of the event, it waits for them at its place. After about 16 pages with no progress it is brought to them anywhere | it waits at its place, happens when they come, and is never brought. In act 1 a won look or question tells the way |
| **People**: role, what they want, **where they live** | role and wish as they are. **No home:** each is made where the party stands when first needed | nothing |
| **Places** with a description, and **the ways between them** | half: places near the start, each joined to the start alone | nothing |
| **What is really so** | in the role of whoever is behind it; the players never see a role | |
| What the heroes wrongly believe (#337); a shut way and what opens it | no | no |

People and places that code makes on page 0, after the plan, stay off every page until one names them (`PlayersView.arcMadeOn`). Only the map shows a place next door by its name (#536). So **no place's name may tell the plot**, and the loader refuses one that holds the name of a person or thing of the file.

## The smallest slice

1. **One file, read strictly.** Today's checks forgive the model: they cut a fourth event and drop a name they do not know. A file is refused instead, with the reason, as a region file is: everything in it must be in the plan that comes out.
2. **The whole plan goes into the story on page 0**, all three acts, by code. No planning call and no trouble picked. The story never needs the file again, so a changed file cannot break a saved story.
3. **The map and the people are made on page 0** too: each place with its own words and ways, each person at home.
4. **A card in the library** with the campaign's name, one line about the land, and "Begin this tale". Nothing about the plot.
5. **One campaign of our own**, public: 8 to 10 places, 6 to 8 people (ours has 9 and 11: the wider cast is for lives beside the story), 3 acts of 3 events and a big one. Private files are read from `worlds/campaigns/`, which git ignores.

After page 0 it is an ordinary story. When an act ends, the reviser may reword or move what has not happened, as in every story; it cannot swap a person of the file for another, since all of them are in the world already.

**Left out:** shut ways, wrong beliefs, more than one region, an editor. **The private file of 25 December will not load as it is:** its acts have 1, 8 and 2 events beside the big one, and v2 wants the same number in each. That is a change to the file, and a later choice.

## What was built

Our campaign is `campaigns/the-quiet-part.json`, set on the slate hill of Harrowslate ("Surprise me" has the same land). There a true note can open slate, crack it or wake it. The story is about one song and the silent part in it, so it could happen in no other land.

| Piece | Where |
|---|---|
| The shape of a file, its checks, and page 0 | `Core/Campaign.fs` |
| Reading the files; a misspelt field is refused too | `Engine/CampaignStore.fs` |
| The card and the opening | `Server/Backend.fs`; `Pipeline.campaign` |

A file is an ordinary JSON file: copy ours to begin one. Its start is a land of ours (`{"Land": {"key": "..."}}`) or its own (`{"Own": ...}`, an `OpeningSpec`). An event has three lists of names:

- **Needs**: people and things that are at its place already.
- **Waits**: people and things from elsewhere. The event waits until the heroes bring them. Two of our three big events wait, each for a thing. **Neither build keeps this wait whole.** On v2 it is short: after 4 pages outside safe places with the event known, the event comes anyway, wherever they are. #469's branch never brings it to them, but there it waits only for people, not for things.
- **Clues**: three, each with the place, person or thing that has it. At least two places other than the event's own must have one, so each event has a second way to be found. As in every story, only the clues of the one event that the story leans toward can be found at a time: heroes who go to Fern Farm first find Morwenna Pask there, and no clue.

The server reads the files when it starts, and logs why one is left out. The fake engine reads only ours.

**People at home** need no event to meet the heroes. When the party comes to the Splitting Sheds, the DM's side has Gwenna Slee there with her secret. The storyteller sees her look once the page is to name her, and never the secret (tested).

**Size.** The Resolver's state grows from about 800 tokens to at most 1,500 at the start of the story, by letters divided by four. The whole plan, which the reviser reads, is about 2,100. The window is 12,288. A late page was not measured.

**Tied is not met.** Everybody of the file is tied to the plan on page 0, and two readers took "tied" as "met": the reviser at an act's end, and the events in the night. Both now read the arc as the party has met it (`PlayersView.arcAsMet`). The DM Screen hides the file's far places until its spoiler toggle is on.

**What the DM's side sees.** The Resolver reads every place of the file, with who lives there, from page 1, as it does in every story. It could send the party far off early. Mark C2 will show it.

**Not run yet:** the opening with the real storyteller. It is tested with a stand-in for the model; the browser test uses the fake engine.

**Marks without a model:** L1 all; L2 12 of 12; L3 0 (`CampaignTests.fs`, 12 tests). L2 found one fault first: an event too many stopped the reader with an error, where it should refuse the file. A fresh reviewer found more, all with a test now: two events with one Lead, two acts with one danger, a field written twice, and a file's Mace that became a guard's.

## Acts of uneven length: a proposal, not built

The private file has 1, 8 and 2 events beside its big ones. Four places depend on the even number:

| Where | What it does | Change |
|---|---|---|
| `Campaign.planned` | refuses an act with another number | allow 1 to 8 |
| `StoryArc.ofDetail` | refuses a draft with another number | take the number as an argument; the model's plans pass `nodesOf`, as now |
| `StoryArc.nodesForTurn` | the big event comes in reach after all but one of the events | count this act's own events, not the story's |
| The planner's schema and prompt | ask the model for that number | none: a file asks no model |

**The rule needs a choice.** "All but one" of 8 is 7, and a slow explorer would never see the big event. My pick: **half of them, rounded up, and at least one**. That makes 1 of 1, 1 of 2, 4 of 8, and 2 of 3 as now. Acts of 5, which only the long scale has, would go from 4 to 3; to leave those as they are, use the rule for files alone.

About 20 lines and no model call. #469's branch also counts events for what it tells of the acts ahead (`comingBeats`), so build it after that decision.

## Marks for the first run

**Without a model, before any story:**

| | Mark | Bar |
|---|---|---|
| L1 | Our file loads, and every event, clue, person, place and way of it is in the story's page 0 | all |
| L2 | 12 spoiled copies (a name nobody has, a fourth event, a line too long, a place no way leads to, ...) are refused with the right reason | 12 of 12 |
| L3 | Names of the file's people, things and far places in what the browser (the DM Screen aside) and the Narrator are sent at page 0, but for those the opening shows and the places next door on the map | 0 |

**Played:** our campaign (`file`) against the same land, start and heroes with a plan by the model (`made`). Same build, 3 stories each, 36 turns, the player who follows leads. Two blind readers; a count stands when both say so. About 60 story minutes, so **about 30 GPU minutes** in two lanes (#469's stories took 9 to 10 minutes each).

| | Mark | Bar |
|---|---|---|
| C1 | Events of act 1 shown on a page, of 12 in each arm | `file` at least `made` less 1, and none of its stories without one |
| C2 | `file`: of those shown, at the file's own place | at least 4 in 5 |
| C3 | `file`: stories where a page goes against the file (who somebody is, what is really so), or a second copy of its person or place turns up | at most 1 story, each reader |
| C4 | `file`: pages that tell what is really so before the heroes have found any clue to it | 0 |
| C5 | Hangs together as one story | `file` at least `made` less 1, each reader |
| C6 | Failed turns, broken rules | 0 |

**Reported, with no bar:** acts that end (1 of 12 stories did in #469's run, so a bar would judge that fault and not the file), events shown in acts 2 and 3, seconds to the first page, and which story each reader would go on with. **Stop** if the first `file` story shows no event at all or makes a second copy of somebody. Three stories an arm show only a large fault.

## To choose

| | My pick | Else |
|---|---|---|
| **When** | Build the reader and write the campaign on v2 now, for they are the same either way. Play after #469 is decided, on what lands: C2 leans on it most | wait with all of it |
| **Where our campaign is set** | In one of the 16 lands. Its start, three places and two heroes are read and tested, and "Surprise me" then counts that land as told | a new land |
| **Heroes** | The land's own two | the player's, from the character library: later |

**Least sure of:** the ways between acts. #469's branch tells the way in act 1 only, so in acts 2 and 3 the party has the file's clues and the map, on either build. And few stories get that far, so this run will hardly show it.
