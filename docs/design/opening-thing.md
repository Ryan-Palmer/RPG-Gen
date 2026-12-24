# The thing in the opening's event (#434)

24 Dec. Offline count and reading of saved stories; nothing is built. **Advice: leave it.** The state seldom gets the crate, but the player who goes for it
is answered all the same.

## What was counted

`spikes/opening-thing-434/wanted.fsx <runs folder> <out.jsonl>` (no model; a rough word list finds the things, so the counts are rough):

- 882 saved stories with an arc. In 799 the first line is a set's own line, written before the opening was: it cannot go for the opening's thing. (Lines that
  share a word with it, such as "Fenn tries to steal a gondola", are chance.)
- **83 were played by a player bot that had read the opening.** In 60 of them the event has a thing that is nowhere in the state after page 0.
- In 41 of the 60 the player's words name it on pages 1 to 3, mostly on page 1: 48 cases (one for each kind of thing).

Two blind readers judged all 48 (`reader.md`) with the pages after. They differ on 2 of 192 answers. **In 44 cases (39 stories) the player goes for the thing.**

| Those 44 | Cases |
|---|---|
| The page answers the try (it is reached, opened, moved, or fails for a reason in the story) | 38 (39 by reader B) |
| The page has the thing but passes over the try | 5 (4) |
| The page says nothing of it | 1 |
| The page says there is no such thing | 0 |
| An op was refused | 0 |
| The party holds something from it that the state does not have | 0 |

What the party finds in the crate does go into the state (a pouch, a ledger). The crate itself seldom does:

| When the state gets the thing | Cases | With a fault that either reader names |
|---|---|---|
| Before the player's words | 2 | 2 |
| On that page | 8 | 3 |
| Later, by page 6 | 4 | 2 |
| Not in that time | 30 | 10 |

So the Resolver does **not** nearly always make it: 14 of 44. But stories that have it in the state do no better (7 of 14 with a fault, against 10 of 30). The groups
are small and were not dealt by chance, so this only fails to show a gain.

**The 17 with a fault:** 6 where a page passes over the try; 4 where only the record has two of the thing and the pages tell of one; 7 where a later page has another
crate, has lost it, or tells it another way. The last 7 and the 6 are what a player could notice: 13 of 44.

## Limits

- All 48 are from 17 to 22 Dec. Since 24 Dec the Resolver is told of the event on pages 1 and 2 (#386), and a thing lying there is taken and not made again (#424). Neither can be
  seen here. No saved story since has a player who read the opening: the 48 stories of 24 Dec that #386 read have fixed lines, and none goes for the thing. Both changes should help.
- The players are bots. They look, open and lift; few try to carry the thing far.

## Why not mend it now

- The harm on the ticket (the player cannot open the crate except by luck) is not there.
- A fix changes the arc writer's request, so both cassettes, an arc check and a dev run. It could mend a part of 13 in 44, and could make more doubles: 5 of the 14 stories
  that had the thing in the state held it twice.
- It works against #433, which keeps an event off page 0's record when the event names something of the cast that page 0 does not: 48 of 901 today, by its author's count, and more
  if every crate is cast.

## If it is wanted after all

First measure today's build: the next run with a player bot, read with the same `reader.md`. If the page passes over the try, or the thing is lost, told twice or told
another way, in more than 13 of 44, the smallest fix is:

1. The arc writer's Present line also asks for the thing the event is about, if there is one. It is then in the cast by the rule that is there.
2. `StoryArc.ofSpine` keeps things in Present; `ArcStep.openingPeople` makes them, as it does the people.

Marks to set before the run: the event's thing is in the state after page 0 in at least 9 of 10; tries answered no fewer than 38 of 44; visible faults at most half of today's
build's; doubles in the record no more than today's build's; events kept off page 0's record (`spikes/story-bugs/opening-names.fsx`, after #433) no more than 72 of 901.
The 48 openings whose thing is in the cast already need no prompt change: code could make a cast thing that the event names. That mends about 1 in 12 of the 590.
