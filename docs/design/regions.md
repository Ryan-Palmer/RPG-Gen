# Regions and openings to begin a story from (#514)

25 December 2026. **A table of 40 lands, one of 20 rows, and a loader. Nothing in play reads them yet**, and no model was asked anything. #469 (an act as a region) is the reader, and agreed the shape on 25 December.

## Two sources, one shape

| | Ours | Known worlds |
|---|---|---|
| Where | `Core/data/Tables/Regions.fs` | `worlds/<name>.json` in the main checkout, beside `stories/`. Git ignores it |
| Names | only kinds of place ("salt town"), for the naming call to name | proper names, which stay as they are (`World` is filled in) |
| Published | yes | never: no name in the repo, issues, tests or eval files, and no story, picture or run made with them (`world-first.md`, section 8) |

`RegionStore.all <folder>` gives our rows and then the files. Without the folder it gives ours alone. A file that does not read, breaks a rule or has an Id already taken is reported with the reason and left alone. Nothing is ever written.

## A region

| Field | What | Rule |
|---|---|---|
| `Id` | saved stories may keep it | small letters and hyphens, never renamed |
| `Name`, `World` | the name; the known world, or left out | |
| `Land`, `Tone` | one or two sentences each | 40 words |
| `Settings`, `Needs` | as in the other tables | at least one setting |
| `Places` | name, map kind, open or rough, safe, hub, `Here` or `Below`, who is there, one thing to see, one to ask about | 8 to 14, at least 1 hub, at least 2 `Below` in our own rows (a file needs none), at least 3 not safe (code puts the big event at one of them) |
| `BelowShut` | what the player sees when the way down is shut, or left out | code decides whether it is shut, and what opens it |
| `Ways` | how one comes in and goes out, the Id of the region there if there is one (`To`), and what the player sees when it is shut (`Shut`) | 2 to 4 |
| `Dangers` | what, a stat block if one fits, and from which party level | 3 or 4 |

What lies **below** is a part of the region. What lies **beside** it is another region, reached by a way. `Atlas.faults` checks a file and our rows by the same rules.

**Sample of ours: salt town** (10 places, 4 of them below). *A white flat plain of dried ponds round one crowded town, which has dug salt from under its own streets for so long that the houses lean.*

- **Plumb line square.** A weight on a long wire hangs from the town hall roof, over a brass ring in the paving that it no longer meets. *The surveyor chalks where the weight points each week, and somebody has been moving the chalk back.*
- **Old galleries** (below). Pillars of salt as thick as cottages hold up the roof. *Six pillars have been shaved thin, neatly and from the back, and salt that good fetches double.*
- **A danger:** white crabs as big as handcarts round the brine lake, drawn to any light.

## An opening (`Tables/Openings.fs`)

| Field | What |
|---|---|
| `Id`, `Settings`, `Needs` | as above |
| `Place`, `Map` | where the book opens |
| `Happens` | what goes on there |
| `Ends` | the way out: one thing that happens, and the party can go |
| `Leads` | what points the party to a region. It cannot name the region, because that is picked apart |

**Sample.** *A night ferry.* **Happens:** two passengers have been sold the same bunk, and each has a stamped ticket. **Ends:** the ferry ties up at the quay and lowers its ramp. **Leads:** both tickets were bought by a third person, who gave a town as the address.

## Whole adventures (Ryan, 25 December)

> "they describe whole adventures which we can directly use / cop as well as take as inspiration for our generated stories and maps"

Published adventures are retold in our own words in the private `worlds/adventures.md` and `worlds/adventures-table.md`. Each fits the shape of #469: an opening, an aim, what is really so, one to three regions in order with a big event at a place,
and an end. **Proposed:** a private file that is a chain of regions, which a story follows as it would follow regions that code picked. It needs no second way to play. Our public rows take none of its plots, names or words.

**What ten of them have in common** (for #469; read from outlines, and in part from memory, so the counts are rough):

- **The aim.** It fits in one line at the start and is small: find somebody, get out, get something back. In 8 of the 10 what they learn makes it larger or turns it round. The first aim is never a trick: doing it is still right.
- **The opening** happens to them, in one place, and takes one scene. In half of them the way back shuts behind them, or the job is already broken when they come to it.
- **Regions.** Three have one, one has a hub with a small place for each story, the others have three to five. The first is the smallest and safest, with one town that people come back to. The widest is the second.
- **What leads on** is mostly a person who knows or wants something. Next come a thing that points somewhere, and an invitation. It is hardly ever only the enemy's defeat.
- **What is shut.** The commonest lock is that nobody knows where the place is. Then come a thing to fetch, a guide who must be won over, and a danger too great for now. The players hear of the place, or see it, long before they can go in.
- **The big event waits at a place.** Inside a region the order is free, and the pieces of the way there lie in several places. Any two or three of them are enough.
- **How a part ends.** Something visible changes: a town is safe, a door opens, a person is free. The next region follows from it within a scene.
- **What can be missed** is most of the middle: half of the places or more. What is missed costs help, not the story.
- **The enemy** wants one thing that explains several small troubles, and is heard of early.

**For our rolls:** one safe hub, one big place seen early and shut, three pieces of the way in at three other places with any two enough, and everything else free to miss.

## A whole campaign as a file (a sample only; no code reads it)

How close it sits to #469, field by field: `campaign-file.md`.

It uses the arc's own fields (`Throughline`, `Ending`, `Opening`, `Acts`, `Cast`, `Beats`). The arc cannot hold these yet: the aim that the heroes believe and the truth; the opening's way out; an act's region, part, end and lock ("any N of these beats open it"); that a beat can be missed, and which lock it helps to open; where a person is.

One sample fills three acts from one region and its part below, so "one act, one region" is too strict.

**Decided on 25 December, with #469:**

- **A story that the game makes:** the plan comes first, and a region is chosen that fits it. So a row has troubles of its own, but no plot for a book and no fixed event.
- **A campaign:** no plan is made. The file gives the aim, the truth, the regions in order and the events, and the model only fits the party in. After the opening both are one record, run by the same code.
- **One turn in an act:** only the beat that ends it is marked `Turn`. Acts may share a region; each names a region and `Here` or `Below`.
- **The aim and the truth are the DM's.** The players' card says only what the heroes know, and `Leads` names nothing that they have not heard of.
- **Names:** code skips the naming call for places that have names. The model is not asked to leave them alone.

## Ties: how the land serves the story

Ryan, 25 December: "trying to get an ice sword from the fires of [a known land of fire] would be weird, and you want the landscape and locations to support the story, not sit alongside it." So a region may have `Ties`. Everything in it is a closed choice but the troubles.

| Field | What | Rule |
|---|---|---|
| `Aims` | the aims it serves well: find somebody, get a thing, stop a thing, get out, win somebody over, find out | 1 to 3 |
| `Has`, `Never` | heat, cold, dark, sea, fresh water, dry, heights, crowds, empty | `Never` is for code's own choice only: a campaign may break it where somebody can tell why |
| `Troubles` | who wants what, with one slot for the story's `{person}` or `{thing}` | 2 or 3 |
| `Uses` | what a place does for a story: hides, guards, bars, betrays, gathers, shelters, shows | a place that is not safe guards or bars (the big event); 3 hide, show or gather (clues) |

**Written for all 20 of ours and all 20 private files** (25 December). No event has been tried at a place yet (#469), so the fields may still change. The plan's own kinds (its aim, the nature of its thing) come from closed questions after the plan (#469).

## A lore store (private)

`spikes/lore-514/lore.fsx` turns a wiki's own backup into files of entries, one file for each kind (people, places, creatures, gods, items, magic, organizations, history, adventures and more), and searches them: `build`, `find` with kinds and a word that the facts must hold, `show`. The backup and the files stay in the ignored `worlds/lore/`; a note there gives the credit that its licence asks for. The first one holds 61,713 entries. 98.8% of the words of the pages came through. Nothing in play reads it, and the text is not ours: a row or a file made from it is written in our own words.

**The private region files were checked against it** (16 of the 20; the other four are other worlds, which it does not hold). They gained fields that `RegionStore.all` does not read. For a story from a campaign file, `RegionStore.residents` reads `Year` and the people, but never `Wants` or `Secret` (#516, `lore-in-play.md`):

| Field | What |
|---|---|
| `Year` | the year the file is true for; the store covers thousands of years |
| `Page` of a place | the exact title of its own entry |
| `Near` of a place | the closest entry, when it has none of its own |
| `People` of a place or region | real people, by exact title, with a role in our words; nobody who has a file in the character library |
| `Opening` (#516) | how a story of the game begins there: world, start, three places near it, weather, hour, two heroes. Its title is the land's `Name` (`known-lands.md`, section 7) |
| `Wants` of a person | what they want now. `WantsIsOurs` where the store does not say. For the DM only: a want often gives a secret away |
| `Secret` of a person | what the heroes cannot know. For the DM only. `Role` and `Name` are what anybody can see or hear |
| `Sex`, `Race`, `Known` of a person | from the store. `Race` is what anybody sees: for a person in disguise the true one stands only in `Secret`, and it is left out where the store does not tell what the disguise is. `Known` is the first and last year it tells of them |
| `Foes` of a place | people as above who are plainly foes at a safe place; no code reads them |
| `Past` | a few dated facts, in our words |

A second batch of seven lands (25 December) makes 27 files. 24 of them, 243 places: 180 have an entry of their own, 56 a near one and 7 neither. 218 people are named, each with a want (62 of them ours) and 56 with a secret; 205 have years, most of them a decade and not a year. The other three files are of worlds that the store hardly knows. A script refuses a title that the store lacks, an entry about our own world's books, a person who died by the file's year, and six words in a row that stand in an entry the file points to.

## Open

1. Do the ties make a better story? Nobody has measured it.
2. Nobody reads `Dangers` yet.

## Limits

- One model wrote all of it and nobody has read it yet. Known worlds were checked against web pages, whose addresses are in each file; the rest is from memory, and `unsure.txt` says what.
- The rules know no devil, demon or dark elf, so such dangers have no stat block.
- **Nobody has tested whether a story from a region is better.**
