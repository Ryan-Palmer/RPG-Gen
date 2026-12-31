# Tonight's state, and what is done with a book (#582)

31 December 2026. Batches 13 to 21 gave a story more to remember. This checks that it survives a torn page, another telling, a reload, an older save, a damaged page, the next book and a walk back to an old land. Code and saved eval stories only: no model, no play.

## Why most of it cannot go wrong

A world is the fold of its pages' events, and nothing of it is stored beside them. Tonight added five kinds of event or edit (`WaitSet`, `BoundSet`, `PartJudged`, `HandBeat`, a `WayFound` over the far road) and three fields of the world (`Waiting`, `Bound`, `Parts`); no field of a saved record is new and needed. So a tear-out, a fork and a reload keep or lose a state with its page. What can fail is what lists the state by hand: **the next book** (`Sequel.carried`), and **a page that is lost** (`LostPages`), where a later page speaks of what nothing made.

## Mended

Each has a test that failed before it.

| What a player met | Cause | Mend |
|---|---|---|
| A story did not open at all: a damaged page had brought somebody whom the party tied up later and then left | the party's move looks up each prisoner, and this one was never made | the move passes over them, and a stand-in is made as for a trader or a foe (#599) |
| The next book's plan could have a companion who waits elsewhere as "someone the party knows from an earlier book", there on the first page, though they stay where they were told to | only those in the party were left out of the pick, and a friend is picked first | a companion who waits is of the party here too |
| In the next book a companion who waits had lost their own description, kept an Armour Class from a spell long over, and could still be tagged as hidden where a hero no longer is | the week's rest treated them as somebody met on the way | they are carried as the heroes are |

## What each state does

| State | Torn page, fork, reload | Next book | Older save |
|---|---|---|---|
| A companion who waits or was sent for | with its page | waits on, and joins once when the party is back | 164 stories with a companion: nobody is out of the party unasked |
| Whoever left, or went home | with its page | left still, where they are; may be asked again (`past-read.md`, 4) | 20 stories |
| A prisoner | with its page | free, where they were left (below) | none has one |
| A promise half paid | with its page | the rest is owed, no more and no less | 45 stories: read as they were |
| A shop's till | with its deal | kept, or a new shop's least | 294 stories |
| A shut way | with its page | open | 44 stories |
| Another land and its weather | with its page | kept | 116 stories |
| A secret of a land that the party left | waits or not as the page left it | ends with the book | worked out anew, nothing saved |
| A part of a place | with its page | asked again when needed | 80 stories |
| A lost event passed on (read in code only) | with the plot step of its page | ends with the book | none has one |
| A weapon taken up, spent powers, rests | with its page | the weapon is kept; all else is rested | 396 stories with a weapon |

## How it was checked

- `StateSurvivesTests`: twelve short stories, on disk, for every state in the table but the event passed on. At every length: tear-out, fork, all views (page, people, the DM's and the Resolver's state), a next book walked back and about, and a book after that; and each with every page lost in turn. Then two properties of 40 random runs each: pages, tear-outs, forks and next books in any order against a simple list of pages; and one line of any file damaged, with play going on. All of it takes 13 to 22 seconds.
- `spikes/state-survives/saves.fsx`: 5,679 saved stories read in this build, 14 seconds. None throws. 21 break an invariant, all in ways of older builds (18 "down but not unconscious", 7 the other way about, 1 bad id), none by tonight's state. 3,039 next books (94 from stories of more than one land): the events make exactly the world, and so they do after the walk back.
- 1,756 saved lines do not read. 1,502 name no scenario, so they are no pages of a story run; the other 254 have events or fields that were taken out again since.

Saved stories hold three waits and no prisoner, so for these two only the twelve stories speak.

Such pages closed their stories until 31 December. Now all of them open (next section).

## A story of another build always opens

Until 31 December a page with one event that this build does not know closed the whole story, and a line of the notebook with one stopped every new page (#240). Three of the 38 stories on the shelf were closed so. Now:

- **What is not known is stepped over, the rest is read** (`OtherBuilds.fs`, by the types themselves). An element of a list goes (an event, a roll, an op), or an entry of a map, or the value of a field that may be missing. An event without one of its own words or numbers would say something else, so it goes as a whole. The page keeps its words.
- **The file keeps all of it.** Every page, picture line and note is written after the lines that are there, and a tear-out or another telling copies lines as they were written. So a build that knows the event has it again.
- **The server's log says which:** the story, the line, and the names ("Events: PurseTaken"), never the story's words. The reader is not told.
- **The order:** as it is, then one turned bit (`TurnedBit.fs`, #599), then this. The turned bit is now sought only in names that no build of ours has, among names that a line may have: 0.05 to 0.3 seconds, where it took up to 10.
- **A page of which not even the words read** is shown as lost, as a damaged one is.
- **No picture, portrait or voice is deleted** at a tear-out of such a story: whose they are may be in what is not known.
- **Closed still:** a story whose `story.json` has a newer log version, on purpose, and one whose `story.json` is damaged.

Counted on copies (`spikes/state-survives/old-stories.fsx`): each story is opened, its world and page view made, one page written, and opened again, with the old lines the same to the letter.

| | Before | Now |
|---|---|---|
| The shelf, 38 stories | 35 open | 38 |
| Saved stories of eval runs with such a page | 0 of 111 | 111 |
| Saved pages that did not read | 0 of 279 | 279, in part |

Then a real turn on each through the server, with a stand-in for the model (`old-turns.mjs`): 38 of 38 and 111 of 111 gave a page, the old lines unchanged. A page that the reader tears out goes with all that was in it, as any page does.

On the shelf nothing of the world was lost: only the record of orders and asked-for ops did not read, which the DM screen alone shows. In the eval runs events went too: a danger settled (47 pages), an alarm (23), a foe's aim (16), a purse taken or given back (18), a ransom met (4), a fighter gone (5), a part met (7), and the plan's `TakenAsked` (88). So such a world is without them: a robber who left with a purse is still in the fight, and the purse is still the hero's. In 3 of the 111 a foe "fights from elsewhere" for this reason.

**Joined on the evening of 31 December** with the bands, the spells and the strangers of that day, and all of it counted again: the numbers above are these. Nothing else moved: 171 stories that both builds open (35 of the shelf, 136 saved on that day) give the same world and the same page view to the letter. Two things came of the join, each with a test:

- The first page of the next book named a prisoner whom no page had named. It calls them by their look now (`Strangers`).
- A band was several in the next book's world, but its first page did not write so, and it was forgotten from then on. Not of this work, but the same kind of fault.

**Why more pages than in the morning (279, not 254; 111 stories, not 97):** two trial runs of that day wrote `MenaceJudged` and `MenaceRisen` (24 pages and 1), which `v2` does not have. No event was taken out since.

**The other way round: does batch 20 open a story of this build?** Mostly not, once there was a fight. Batch 20 has the old rule: a page with one event that it does not know closes the story. It lacks `BoundSet` (batch 21), `BandGathered` (26), and `TwoDice` and `ConcentrationTried` (after 26). `TwoDice` comes with every attack of two dice, so few stories with a fight will be without it. Tried:

- All 8 saved stories with a band and all 4 with somebody tied stay closed.
- The 35 of the shelf, after one quiet turn of this build, open and take a page. So do 132 others saved that day, but builds older than the newest spells wrote those.
- An edit of the plan that it lacks (`HandBeat`, in the notebook) lets the story open and be read, but no new page is written.

Nothing is deleted, and this build opens all of them again. Going back to this build, or to any later one, closes no story.

## To decide, worst for a player first

Decided on 31 December: a prisoner is free in the next book, and code says so in one sentence at the top of its first page. A promise half paid keeps the part paid, so the rest still takes the purse of the whole sum (#354).

1. **A page lost on which the party moved:** a companion who joined later stands apart from the party on the map until its next move. Part of #599's known limit (the party ends elsewhere after 7% of lost pages).
2. **Back in an old land and out again to the new book's first town,** the old land's weather comes along: the town is in no land and has none of its own. Read in code only.
