# One of many (#582)

"I give Mira one of my daggers" gave her both. `TransferItem` and `DestroyItem` have no number, so either takes the whole pile
(`Quantity`), and the hero has none left. Found by reading the rules (`rules-read.md`), not in a story: of 86,248 saved pages, a hero's
pile was moved whole on 26, about a dozen of them different, and one of those told of a single piece.

## How it works

- **When:** an op of the answer takes a hero's pile (two or more). Not armour, not a pile with something in it, and not on a page
  where coin moves: a deal counts its own things (`TypedDeal`). Somebody else's pile and one that lies there are not asked about: 15 such
  moves in the same pages, all rightly whole.
- **The question** (`ManyPrompts`): how many of the N go? One, each other number that the player's line or the plan names below N, all of
  them, or some with no number said. Asked in two orders. A number needs 0.9 in both. Anything else: the whole pile goes, as before.
- **What code does** (`OneOfMany.divide`): once the rules have judged the answer, what goes keeps the pile's id,
  because the answer's later ops mean it ("and she readies it"). What stays with the hero is a new thing, in the hand if the pile was. The op itself and the model's schema are unchanged.
- **It joins again** (`OneOfMany.join`): a thing that comes into a hero's hands beside a pile just like it is part of that pile again.
  Else lent arrows come back as 17 and 3, and no merchant buys them, for they buy by the twenty. Two single things stay two.
- **A companion's pile:** what stays when a part of it goes is theirs as well, and goes with them when they leave (`BroughtToo`).
- **The page is told** both: "Fenn keeps 1 of the Daggers", "1 of the Daggers: now with Ysolde".

## Marks, frozen before the new build ran

`spikes/stacks-582/lines.json` (own, 10 lines that take a part and 5 that take all, written before the question) and `blind.json` (a blind
author's, 12 and 12), each line as a full turn three times.

1. Turns of a part-line whose answer moves the pile: at least 90% right, in each set.
2. Turns of an all-line: none divided.
3. The question on the saved pages where a hero's pile moved whole: divided only where the page tells of a part.
4. Both cassettes replay unchanged.

## State

The code passed all offline tests and both cassettes (mark 4). Marks 1 to 3 need the model and wait in its queue (30 December).

Two outside readers of the code found, before any run: the piece must keep the pile's id ("and she readies it"), a second order may mean the
same piece ("and puts it in her pack"), what stays must not take an id that the answer makes, and piles must join again. Each has its test.
