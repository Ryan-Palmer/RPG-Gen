# What a refused hero still gains or loses (#473)

24 December 2026. A count, no model. **Nothing is built: the fault is under the limit the coordinator set (about 1 in 200 answers).**

## The question

A hero's only act is refused. How often does the answer still heal that hero, or take their coin or things, when the player's words do not give it?

## How

`spikes/refused-changes-473/`: `count.fsx` lists every such change in the saved stories and exploit runs since 8 December, out of fights; one reader (a model) read all 38 different cases; `today.fsx` puts the faults through this build's rules (`LetGo`, `BetweenHeroes`, `Denials`, `Gifts`). A page that newer runs hold as a copy of an old story is counted once, at its first run.

| | Since 8 Dec | Since 23 Dec |
|---|---|---|
| Answers | 48,142 | 7,358 |
| With a hero whose every act was refused | 3,322 | 496 |
| **Faults** | **25** (1 in 1,926 answers) | **2** (1 in 3,679) |
| Still let through by this build | 18 | 2 |

Of the answers with such a hero, the 18 are 1 in 185 and the 2 are 1 in 248. Nine of the 18 lose a weapon after "has no weapon", a wrong refusal that #278 mended on 22 December, so new pages should not have it. Without them: 9, or 1 in 369.

| Change | Faults | Still let through | The rule that should catch it |
|---|---|---|---|
| Healing | 6 | 2 | `Denials`: refuses the refused feature's or spell's own heal, by its name. It misses a drink from a pool and free care |
| Healing and coin, paid care | 1 | 1 | None. `Denials` judges `TendWound` only when the healer said no. This is the ticket's case |
| Coin out | 1 | 1 | `Gifts.paidForNothing` (#465) needs a refused thing in the answer; here a silver goes for mending a pan that the hero has not got |
| Things out | 17 | 14 | `LetGo` lets a thing go once the plan tells of it, and here the plan does ("his sword is gone") |

## What is not a fault

16 of the 38 cases are right: the player's words give the thing or the coin ("gives Rosa her torch"), or another hero does the healing. A plain rule, "after a refusal nothing leaves the hero", would undo those. #465's rule for coin between heroes is one of them.

## If it is taken up later

The one narrow rule in sight: no `TendWound` for a hero whose own act was refused, unless the player's words ask for care or name the healer. It would catch 1 answer in 48,142, and a wrong "no" would cost an honest player their care, which is often refused by mistake first (#249).

## Limits

One reader, a model; players are bots and set lines. 86 pages could not be read by this build, and the Resolver's own labelled sets are left out, as they save no page. Mishaps that the DM tells on a refused page (a bag that slips) are counted as faults; some would call them play.
