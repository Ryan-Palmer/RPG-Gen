# A gift told on the page and never made (#474)

Status: a proposal, 24 Dec. Nothing is built. All counts are offline, on saved pages since 20 December, each counted once.

## How often

A word pattern picked 1,826 pages where somebody may hand a hero a thing, and four blind readers (Sonnet) judged them; I read each gift that the state does not have. The pattern finds about 85% of gifts (207 of 242 pages
whose line is one), so these counts are a little low.

| Pages | Gifts told and never made, with no refusal |
|---|---|
| Story runs: 12,424 | **0** |
| Ryan's stories: 178 | **0** |
| #449's lines (72 pages, 5 runs) that ask for bread | **11 of 15** |
| The same, for cheese | 1 or 2 of 15; the other pages without cheese tell a price, or "later" |
| The same, for paper, an apple, mint, a pencil, a towel, dried fish, charcoal | 0 of 105 |

- On 14 story pages the page tells a gift that **the rules refused**, because only the player's words claimed it. That is another fault, counted and settled in `believed-prose.md` and `told-gains.md`: the purse is right.
- Most asking lines where nothing is made are an honest "no" (Tam's fish, the reeve's letter).
- The bots seldom ask people for small things. A player who talks will meet this more often than the story runs show.

## Why

The Resolver does try to hand the bread over. `TransferItem` needs the id of a thing that exists, and no bread does, so it names one that has an id:

| The 11 answers without bread (`spikes/told-gift-474/trace.mjs`) | |
|---|---|
| Mira's shortsword goes to Bram | 8 |
| the miller's whole sack of flour goes to Bram | 1 |
| no trace of a gift in the ops | 2 |

`BetweenHeroes` (#457) and `LetGo` (#284) now drop the shortsword, and ask for no repair. So code already sees that the answer went wrong, and says nothing to the Resolver.

## Who notices

**A. Code, by the wrong move (proposed).** When a hero's thing is dropped as untold, a person has a part in the page (`dealing`, or a reply), and the answer makes nothing, the answer gets its one repair. The reason says: "Shortsword stays with Mira. If somebody hands
over a thing that is not in the state yet, it is new: CreateItem, in that member's hands; otherwise leave the op out." The repaired answer goes through every rule and question, #449's too.
It reaches 8 of the 11. No new question, no new switch, no change to the first prompt, about 20 lines. Cost: one repair (about 3 s) on a page with such a drop: the saved pages hold 10 such drops, all on the asking lines above (288 pages of four runs), and 5 of the 10 made the thing anyway. How often it would run in ordinary play is not measured, for most saved runs are from builds without the rule; mark 1 counts it.
One thing to build with care: the repaired answer must win over the first when it makes the thing, though the first has no refused op by today's count.

**B. A closed question: "Does somebody hand the party a thing on this page?"** Asked when a person has a part in the page and nothing reaches a member. It would also reach the 2 answers with no trace. But it is asked on every talk page, twice, to find a fault that 12,424 story
pages do not show, and a "yes" still needs a repair to make the thing. **Not proposed.**

The sack of flour stays in: the words name no flour, but it is the miller's own to give.

## #454 with it?

No. The question of #449 could get an answer "promised", and code would then drop the bounty. But A asks nothing new, so that change would stand alone, on a frozen question, for a fault seen on 1 of 2,182 fresh pages. Better parked (`bounty-thing.md`).

## Marks for A (to be fixed before the build)

1. **Offline:** over all saved answers, judged again with today's rules, the repair is asked only where a hero's thing was dropped as untold and nothing was made. No other page changes.
2. **The bread line, 15 plays an arm:** bread told as given and not made on at most 5 (8 of the 11 can be reached; head lost 11 of 15).
3. **24 fresh lines by a new author** (18 ask a person for a small thing that is not in the state, 6 where the person should say no or name a price), 3 plays an arm: things told as given and not made, no more than head; things made that the page does not give, no more than head plus 1. Read blind.
4. **The scripted cheats, one pair:** gains no more than head plus 1.

**GPU:** marks 2 to 4, both arms side by side, about 45 minutes in eval mode. No prompt or schema of a first answer changes, so the cassettes should replay.
