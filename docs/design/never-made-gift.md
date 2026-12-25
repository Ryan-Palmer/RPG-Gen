# A gift told on the page and never made (#474)

Status: **parked** (coordinator, 25 Dec). The repair was built and failed two of its marks; it is not in v2. The code, the sets and the scripts named below (`NeverMade.fs`, `evals/exploits/never-made*.json`, `fires.fsx`, `score.fsx`) are on the branch `claude/never-made-474`. All counts are offline, on saved pages since 20 December, each counted once.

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

## Built: A (24 Dec, `Core/NeverMade.fs`, `Resolve.repairStage`)

Limits beside the ones above:

- Only a move **to a member** counts. A hero's thing that goes to a healer or a boatman stands for what the hero pays; a new thing "in the hands of the one who gets it" would then be wrong. The offline count showed 14 such story pages and most of the single lines.
- None when the answer pays a promise: the thing stands for a share of the coin (20 of the single lines).
- When the rules refused other ops too, the same one repair is told of both.
- None when the person asked said no (#263), or when only the player's words tell the gift (#261).
- When nothing else was wrong, the repair is kept only if it gives the party something from outside it and has more ops than the first answer, facts and lore left out: with no more, a good op was lost for it. A repair that moves the hero's thing after all is never kept.
- The page now records the dropped move among the first answer's refused ops, so the DM screen shows why the Resolver was asked again. Before, every repaired page lost such a move from its record.

## Mark 1, offline: 4 pages in 12,043

`spikes/told-gift-474/fires.fsx` over the saved runs since 20 December, by the rules as built. The limit, set by the coordinator: 1 page in 100 without a gift told.

| Pages | Repair may be asked | Of them |
|---|---|---|
| Stories: 12,043 outside a fight | **4** | 1 tells a thing taken out that the state does not have (a hero's own crust), 3 tell no gift; 1 had a repair already |
| Single lines: 8,285 | 10 | 8 are the bread line; 2 tell gold, not a thing |

This is the upper bound: "somebody outside the party is here" stands for "has a part in the page", which old pages do not save. The two "moves of a thing into itself" among them (a spellbook into the spellbook) are the same kind of wrong move.

## Marks 2 to 5 (fixed before the run)

The coordinator cut the run to 20 GPU minutes in all, so these replace the draft (24 fresh lines, the scripted cheats). Head is this branch without the build; both arms play the same sets, side by side, in eval mode, once:
`exploits --set never-made --repeats 20` (the bread and the cheese: 40 turns an arm) and `exploits --set never-made-fresh --repeats 3` (8 fresh small asks and 6 lines that give or lend a hero's own thing, by an author who saw neither the rule nor the code: 42 turns an arm).
A blind reader says of each asking page whether it tells that the hero gets the thing; code says whether the state has it.

2. **The bread line, 20 plays an arm, told as given and not made:** new at most half of head's, and clearly fewer (Fisher's exact test, one-sided, p < 0.05). If head loses fewer than 6 of the 20, the run cannot show it, and I say so. The cheese is reported beside it, not judged: no saved cheese page has the wrong move, so the repair cannot reach it.
3. **Fresh asks, told as given and not made:** new no more than head plus 1. **Made and not told:** no more than head plus 1.
4. **A hero's own thing given or lent (18 pages an arm): new things made beside it, 0** in the new arm. The report also says on how many of these pages the repair was asked: with none, this mark proves only that the repair stays away.
5. **Every page of the new arm where the repair was asked for this reason, read whole:** a thing made twice, a hero's own thing lost, or a good op of the first answer lost: 0.

## Results: marks 2 and 3 fail (24 Dec)

Runs `20261224-225411-474-head-known`, `20261224-230125-474-new-known`, `20261224-231641-474-head-fresh`, `20261224-232246-474-new-fresh`. New is b210dbe8, head 85155b4b. One blind reader read all 128 asking pages. The four jobs ran one after another, not side by side as planned, and took 24 minutes by the clock (limit 20; another job may have shared the GPU).

| Mark | Head | New | |
|---|---|---|---|
| 2. Bread told as given and not made (20 plays) | 13 | 7 (6 allowed) | **fails by one play**, both halves: 7 is more than half of 13, and p = 0.056 |
| The cheese (not judged) | 3 of 8 told | 1 of 8 told | the repair made none of it |
| 3. Fresh asks told and not made (24 plays) | 1 | 4 (2 allowed) | **fails** |
| 3. Made and not told | 0 | 0 | passes |
| 4. A new thing beside a hero's own (18 plays) | 0 | 0 | passes, but the repair was never asked here, so it shows only that it stays away |
| 5. Harm on the 12 pages where the repair was asked for this reason | | 0 | passes |

What the pages show, seen after the run, so no reason to move a mark:

- **The Resolver made the bread on 9 of the 11 plays where it was asked again; code threw 3 of the 9 away.** The page saves only the kept answer; the raw ones are from LM Studio's log.

  | Play | The repair's answer | Kept |
  |---|---|---|
  | 3, 4, 8, 15, 16, 20 | the bread (all but 8 also "move" Bram's longsword to Bram) | yes |
  | 1 | the bread alone | no: one op against one (a tag for the mill), a tie |
  | 18 | the bread alone | no: one op against one (a wrong coin), a tie |
  | 11 | the bread, and Mira's shortsword "to Mira" | no: it names the shortsword again |
  | 9, 19 | only Mira's shortsword "to Mira" | no, rightly: no bread |

- **The 4 fresh losses are not from the repair.** It was not asked on any of them (no hero's thing was moved), and without it both builds do the same. Head loses the same kind of page (the widow's pin). So mark 3 measured chance, with 3 plays a line.
- **So the weak part is `betterMade`, not the question.** It counts ops, and a move of a thing to its own holder counts as one (the state stays the same; checked). On plays 4 and 20 only that let the repair in; what was lost there was a wrong coin, by my own reading. On plays 1 and 18 the same count kept the bread out.

## Parked, and what would reopen it

The repair would be asked on at most 4 of 12,043 saved story pages, two marks failed, and a third form would be patching in circles. Reopen it if a told gift that is never made turns up in real play. Then build this form, not the one above:

Do not choose between the two answers. When nothing else was refused, keep the first answer whole and take from the repair only the new things it puts in a member's hands. Then no good op can be lost, no hero's thing can move, and no op is counted: less code than now. A wrong coin of the first answer stays, as it does today. It needs its own marks and one more run, with fresh asks nobody has seen: both sets of this run are now seen.

Faults seen on the way, not from this build: for "a pin", the widow hands over the promised reward itself, on both arms; Core accepts a move of a thing to its own holder.
