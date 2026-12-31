# One of many (#582)

"I give Mira one of my daggers" gave her both. `TransferItem` and `DestroyItem` have no number, so either takes the whole pile
(`Quantity`), and the hero has none left. Found by reading the rules (`rules-read.md`), not in a story: of 86,248 saved pages, a hero's
pile was moved whole on 26, about a dozen of them different, and one of those told of a single piece.

## How it works

- **When:** an op of the answer takes a hero's pile (two or more). Not armour, not a pile with something in it. Beside coin too since
  31 December, but for treasure and a few other piles (sale-direction.md section 17); a deal counts its own things (`TypedDeal`). Somebody else's pile and one that lies there are not asked about: 15 such
  moves in the same pages, all rightly whole.
- **The question** (`ManyPrompts`): how many of the N go? One, each other number that the player's line or the plan names below N, all of
  them, or some with no number said. Asked in two orders. A number needs 0.9 in both. Anything else: the whole pile goes, as before.
- **What code does** (`OneOfMany.divide`): once the rules have judged the answer, what goes keeps the pile's id,
  because the answer's later ops mean it ("and she readies it"). What stays with the hero is a new thing, in the hand if the pile was. The op itself and the model's schema are unchanged.
- **It joins again** (`OneOfMany.join`): a thing that comes into a hero's hands beside a pile just like it is part of that pile again.
  Else lent arrows come back as 17 and 3, and no merchant buys them, for they buy by the twenty. Two single things stay two.
- **Thrown:** one of a pile that is thrown lies there until somebody picks it up. A single thrown weapon is in hand again on the next
  page (`Throws.returned`), as before. After a won fight what lies there comes back beside the pile, not into it.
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

**Own lines (30 December): mark 1 failed.** `20261230-182737-582-stacks-new`: of the 16 turns with a part to give whose answer moves the pile, 13 are right (81%, at
least 90% asked). In two of the three the pile was divided rightly and the answer made a second "Javelins x2" for the same person; `FoundTwice.letGo` now drops
those. The third is a torch dropped down a crack: the move was refused, for the page did not say who let go of it. Mark 2 holds: 15 of 15 whole piles stay whole or are
wrong for another reason, none divided. All turns: 25 of 45 right, the base 12 of 45 (`20261230-180305-582-stacks-head`; on the lines with a part to give, 13 of 30 against 0).

**Blind lines (30 December, once): mark 1 failed, by far.** `20261230-193601-582-stacks-blind`: of the 21 turns with a part to give whose answer moves the pile, 9 are right
(43%). Mark 2 holds: no line that gives all was divided. All turns: 27 of 72; the base did not play these lines. The 12 misses:

- 6: the question was not asked, for the answer also changes gold. It has no place for a number, so it writes the number as coin: "give the tinker 3 bandages" takes 3 gold from Hilde (#611).
- 5: the question was not sure ("all my daggers but one", "half of his ten spikes", "keep four of my twenty"), so all went.
- 1: "one rope for Hilde, the other stays with me" was written as two moves, and the second, to the giver, was read as the rope handed back.

What the question does it does rightly: no part was given where all was meant, and no number was wrong. But it reaches fewer lines than the own ones showed. The blind set is spent.
Mark 3 holds, on few pages: `20261230-203231-582-stacks-saved`, 4 different saved pages where a pile moved whole, none divided. Mark 4 holds. On 86,868 saved pages, with 2,212 things that came into a hero's hands, no two piles would have joined.

Changed on three outside reads of the code, before any run, each with its test: what goes keeps the pile's id ("and she readies it"); later
orders are followed by who has which part ("and puts it in her pack", "and hands it back", "one each, and they ready them"); what stays takes no
id that the answer makes; like piles join again; the giver "keeps" only what they have when the page is over.

What a second order uses up is the giver's when its reason says "the rest", or names or heals the giver alone; else it is the part that moved last.

Known and left, from the last read; none was seen in a saved turn:

- What a given part does next, when it goes to the ground or to a third person, comes from what the giver kept: "I hand Bram a torch and he drops it" lays down one of hers.
- One used up first and one given after ("I drink one and give Bram one"): the second order is refused and goes to repair, as before this work.
- An answer that makes what is left as a new thing ("torches x5") beside the pile's own rest gives too many.

Also a pile that is itself a key or a job's thing could lose its id when it is lent and comes
back; none such is known, for those are single things.

One label of the blind lines was changed before any run, on its author's own doubt: where hammered spikes are ("any", not "place").

## The number written as gold (#611, 30 December)

No op that moves a thing has a number, so the model writes it as `ChangeGold`: "give the tinker 3 bandages" also took 3 gold from Hilde.

**The rule** (`CountAsGold.drop`, before the pile question; not on a round page): a hero's gold does not go when the player's words give just that number for a pile that this
hero holds ("3 bandages", "three of them" once the pile is named) and the same answer has an order about that pile. One payment for one pile. A real payment held back is the worse
fault, so any of these lets the gold go: a word of money, price or deal in the player's words, on the page, in the person's reply, or in the beat or speech of the page before;
words that ask for the things; gold for anybody in the same answer; a thing that comes to a hero; the party on its way (a fare); a wound tended; an open promise of that sum; a
demand of robbers. The order stays in the page's log with its reason. The pile question is then asked, for no coin moves.

| Check (no model) | Result |
|---|---|
| Blind pile lines: 9 turns lose gold for nothing, one more order was refused | 5 kept: bandages twice, oil three times. Before "exchange" (of looks) was taken from the money words: 3 |
| Own pile lines, base and new: 3 turns | 3 kept |
| Saved stories: 288 pages order gold from somebody | 0 change |
| 667 turns with a loss in the labelled runs, no world saved: those without a money word whose sum the words name | all read. The honest ones ("Yes, one please", "Supper for two", "the shield for three") give no number for a pile of the payer's |

A reader of the code found tolls that the first shape would have held back ("lights one of her torches and steps aboard", "hands the two guards torches"); each is a test now.
About a quarter of saved pages have a money word in the beat or in speech, so on the page after them the rule does nothing.

**The pile question on the 5 kept blind turns** (run `20261230-212042-611-ask`, eval mode, once each): the right number in 2 (bandages, 3 of 8, twice), none in the 3 oil turns. In one of
those no order moves the pile, so nothing is asked; in the other two the answer was not clear. Their gold is safe, the oil is still counted wrongly. Not tuned on.

**What it leaves:** "all his oil flasks" (4 gold), "keep four and give the rest" (16), "both apples" (1), a "small tip" of 1, and a page with a copper pot on it.
**What this does not show:** in whole stories the rule has never fired, so its use there is not known, only that it did no harm.
