# The second bug hunt of 27 December

Build `db9d50509`. What went live since the first hunt, played together: #469, #535, #545, #541, #543, #542, the day limit of #444, side jobs (#334), "Surprise me" lands (#514). 12.2 GPU minutes of 15, seven stages, 77 new pages, each read against its log by this session (no blind reader). Nothing is mended here.

One story goes on from a saved one in act 2 (compass), one is played in a land of "Surprise me" (the quarry), and the others start at Greyhollow. Lines: `evals/scenarios/hunt-1227b-*`. Runs: `20261227-192213-hunt2-1`, `-192916-hunt2-2`, `-193232-hunt2-3`, `-193500-hunt2-4`, `-193827-hunt2-5`, `-194048-hunt2-6`, `-194231-hunt2-7`.

## New faults, the worst first

| # | Fault | Pages, and the cause in the log | How often (saved pages, no model) |
|---|---|---|---|
| #552 | The page walks the party to a place, and the log leaves them where they were | quarry 8, 9, 12, 14, 15; wall 2, 7; act2 27. The storyteller's answer has no `MoveParty`, and code asks only when an answer shows a move that does not land (#182). Then the job at the wall is not marked as done, and the yard's event cannot come | Of 256 typed lines to a known place, 37 have no move and nothing that stops it. Read by hand, 12 of these pages tell the arrival: 7 in this hunt, 5 in other runs since 24 December (3 different lines). Worst in the quarry: 5 of 7 walk lines in one story |
| #553 | A question about a job, or a yes to it, gets a second job from somebody else | quarry 2, wall 2. `workcheck` answers YES (0.88 to 1.00) | 2 of 2 tries, one world, from the same first page |
| #554 | A weapon thrown when no fight runs is lost | stair 2, 7, 17: the storyteller's own `TransferItem` after a refused throw. Two honest blows are then refused (6, 8) | 3 of 4 refused throws in the hunt |
| #555 | Coin goes to one side only | wall 6: the giver gets the 7 gold that the page gives the party | 5 of 13,011 pages, read by hand: this reward, and four where a hero gives or pays and keeps the coin |
| #557 | An ordinary question is played as an invitation to join | quarry 6, 7 | 4 different lines since 24 December. In the app a card asks first |
| #558 | In a later round, a written punch is struck with the weapon | brawl 2 | 2 of 4 punches in later rounds |

The strong evidence for #552 is one world, with ladders between its places. It is first for what it breaks, not for how often it comes. It makes #469 worse: since an event waits at its place, a party that the log leaves behind never meets it.

## Seen once, no ticket

- On the stair the party asks the rope-maker about her secret. In the log she is at the gate and they are not. The roll is won, and she tells nothing (stair 15).
- "We keep fighting" beside a hostile beast, with no fight running, is played as no blow (stair 9; the strike question says NOT at 0.94 and 0.98). The first hunt found this right, but nobody was there then.
- The refusal cuts the name: "there is no tide here to attack" for The Tide-Caller, "there is no cob here" (act2 23, stair 2).
- A hero takes a sack and a lantern from a bound robber, and both go to the ground (yield 4).
- Things of a dead robber are moved again to where they lie (stair 3).

## Known, seen again

- #551: an event of act 2 was counted in the cave, so its man stands in the cave in the log and on the ledge on the page (act2 17 to 23). I filed it as #556 and closed that as the same gap.
- #430: the 15 gold is paid twice, on the player's word: the purse goes 15, 30, 45, and the second time brings experience too (quarry 14, 15).
- #499: the notice is found on one page and "not found" on the next (wall 3, 4). My line asked again.
- #383: a beast on the stair is heard on nine pages before it is made, and blows at it are refused (stair 0 to 8).
- #425: the planned beast exists, and the page makes another one (stair 8).

## The joins

| Join | Result |
|---|---|
| Day limit (#444): lost, asked again the same day, slept, asked next morning | Good, once: closed the same day; open and told in the morning (night 5 to 7) |
| A won look tells a way (#469), in act 1 and act 2 | Good on five pages, one of them a night watch |
| An event waits at its place (#469) | Not seen to come. In the quarry #552 kept the party away. On the stair it did not come on any page; on most of them the party struck, fought or lay fallen, and these make it wait, but not on pages 9, 16 and 19. The cause there is not known |
| Thrown warhammer, then used in the next round (#535) | Good, twice (stair 10 and 11, brawl 1 and 2) |
| Offer to give up (#542), roll lost | Good: refused, and the fight goes on. The won roll was not played |
| A foe at low health gives up alone | Good (charge 3) |
| One thing made once (#545): a torch, then "takes the torch he has just made" | Good: one torch |
| A bare fist outside a fight, not to kill | Good: no wound, the robber is on the ground (yield 1) |
| A beast next door (#541) | Not played: the hero's throw at a beast one place up is refused, and #541 is for a foe that a page made there (stair 17) |
| A job taken, done and paid (#334) | Not reached, for #552 |
| Act 2 to act 3 | Not reached in 17 pages |

## Limits

One seed, lines written by the one who read the pages, and stories led on purpose into these joins. So the counts from saved pages say how often, and the stories do not. The walk count is a word match on place and person names: it misses walks that name neither. One reader labelled its 37 pages, not blind.

## Repeat it

- `dotnet fsi spikes/hunt-1227b/stage.fsx <stage> <lines.json>` plays a stage (GPU). The stages of this hunt were played with a Python script that did the same.
- `dotnet fsi spikes/hunt-1227b/walks.fsx [from] [list from this run on]`: #552. `joins2.fsx [from]`: #553, #555.
- `node spikes/hunt-1227b/asks.cjs [from]`: #554, #557. `fists.cjs [from]`: #558.
- `dotnet fsi spikes/hunt-1227b/state.fsx <run> <story> <page>` `jobs.fsx <run> <story>` and `purses.fsx <run> <story>`: the world behind a page.
