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
| In the next book a companion who waits had lost their own description, kept an Armour Class from a spell long over, and was not cleared of the moment's tags by the heroes' rule | the week's rest treated them as somebody met on the way | they are carried as the heroes are |

## What each state does

| State | Torn page, fork, reload | Next book | Older save |
|---|---|---|---|
| A companion who waits or was sent for | with its page | waits on, and joins once when the party is back | 164 stories with a companion: nobody is out of the party unasked |
| Whoever left | with its page | left still; may be asked again (`past-read.md`, 4) | as before |
| A prisoner | with its page | free, where they were left (below) | none has one |
| A promise half paid | with its page | the rest is owed, no more and no less | 45 stories: read as they were |
| A shop's till | with its deal | kept, or a new shop's least | 294 stories |
| A shut way | with its page | open | 44 stories |
| Another land, its weather, its secrets | with its page | the lands and their weather; the secrets end with the book | 116 stories |
| A part of a place | with its page | asked again when needed | 80 stories |
| An event passed on | with the plot step of its page | ends with the book | as before |
| A weapon taken up, spent powers, rests | with its page | the weapon is kept; all else is rested | 396 stories with a weapon |

## How it was checked

- `StateSurvivesTests`: ten short stories, one or two for each state, on disk. At every length: tear-out, fork, all views (page, people, the DM's and the Resolver's state), a next book walked back and about, and a book after that; and each with every page lost in turn. Then two properties of 40 random runs each: pages, tear-outs, forks and next books in any order against a simple list of pages; and one line of any file damaged, with play going on. All of it takes 12 to 16 seconds with 60 runs each.
- `spikes/state-survives/saves.fsx`: 5,679 saved stories read in this build, 14 seconds. None throws. 21 break an invariant, all in ways of older builds (18 "down but not unconscious", 7 the other way about, 1 bad id), none by tonight's state. 3,039 next books (94 from stories of more than one land): the events make exactly the world, and so they do after the walk back.
- 1,756 saved lines do not read. 1,502 are other files of eval runs, not stories; the other 254 have events or fields that were taken out again since.

Saved stories hold three waits and no prisoner, so for these two only the ten stories speak.

## To decide, worst for a player first

1. **A prisoner is free in the next book, and nobody says so.** They stand where the party left them, no enemy, and may be the one who comes back in the new plan. It fits the ropes, which hold eight hours unwatched; the recall at the top of the first page could tell of it.
2. **A promise half paid and a purse of the whole sum.** In one book, paying the rest takes the purse the promiser holds for it. After a next book the part paid before is forgotten, so the purse stays theirs and could be given too. Not seen in any story.
3. **A page lost on which the party moved:** a companion who joined later stands apart from the party on the map until its next move. Part of #599's known limit (the party ends elsewhere after 7% of lost pages).
