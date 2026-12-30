# Rewards, rest, healing and time (#587)

30 December 2026. Group E of the mechanics sheet (`mechanics-sheet.md` section 5). The log decides where it knows. Where only the words know, one closed question asks, in two orders at 0.9 (the rest question as it was), and anything less than a clear answer leaves things as they are. No prompt that was there is changed; four questions are new (**new** below).

| Fault | Rule | Where |
|---|---|---|
| 10: paid, and the quest stays open | No quest question when the goal names one person, everything that it names goes to them and the party is paid in the same answer; or when their only promise is paid whole while the party holds proof of the deed | `QuestPaid.isDone` |
| 22: the whole reward to each hero | The goal's sum is paid once, or once to each if the goal says so. Not where other coin moves, other terms are set, or part is still promised. Coin that goes the wrong way is turned only where the goal says that the sum is pay | `QuestPaid.reward` |
| 9, quest-01: a roll to take or claim what is due | When a member rolls to talk or take, a member holds a thing of the quest, and the giver or debtor is here: does the player hand it in for what was promised and no more? A clear HAND: no roll. A claim without the thing keeps its roll (the coordinator's ruling) | `QuestTerms.due`, **new** `duecheck` |
| 41, the letter: handed over and paid when the words only speak of it | When the answer hands the quest's thing to one whom the goal names: do the words hand it over? The question reads the goal, the last page and the player's words. A clear KEEP leaves thing and quest, and the whole reward if nothing else is dealt with | `QuestTerms.asked`, **new** `goodscheck` |
| 37: the wrong lantern | The goal's thing is the one that its words name most fully | `QuestPaid.goods` |
| 20: a night beside a wolf | Asked when a foe who can attack stands on the page just read and no member rolls for something first: does it stand in the way? The question reads the page and the player's words | `RestBeside`, **new** `restfoecheck` |
| 25: "feels his wound close" is a short rest | The rest question is asked too when the answer has a rest that no word tells; a clear NO takes it out, unless the page just read speaks of rest | `RestBeside.unsaid` |
| 23: a night heals one who is at 0 | 1 hit point and no long rest (SRD) | `Rest.restFor` |
| 24: first aid, a breath or the will heals | A hero's `Heal` with no part in it for somebody outside the party, outside a fight: what heals them? A clear NONE drops it | `FirstAid`, **new** `healcheck` |
| 30: a walk of six miles in a quarter of an hour | A walk over a measured way takes at least its march, unless something may carry them | `TimeTold` |
| 42: XP for a job taken | No `AwardXp` on a page that starts a quest | `Rulings.dropXp` |

## What stays red

- **37, the coin turned down, and 38, half ahead:** the word lists that read the player's terms are out. The Resolver's answer stands.
- **30, the hours that the words name ("we sleep four hours", "through the night"):** the rules never fired on a saved page, and are out.
- **22, a reward only promised:** it stays a debt. Code cannot tell it from "when the harvest is sold".
- **Paid while the hero still has the thing, or it never leaves their hands:** code does not move it, and does not take the pay: a deed may be done with a thing that the goal names.
- **A hero pays for the job that they offer to do:** the rule never fired, and is out.
- **rest-14, turning back on the way:** code does not know how far the party came.

## Two fresh readers (30 December)

Each read the code alone, with neither this page nor the reasons.

- **The first** (`61cede9c8`) found nine cases that broke honest play: coin of a sale was taken when the party also held a quest's thing; the wrong one of two open quests was judged; sender and receiver were mixed; "nothing here heals Bram" was told after a rest that did heal; a quest with two things ended after one; an old debt paid ended another quest; "when the harvest is sold" became cash; a debt paid to a third person was turned round; a rest was refused though the words drove the foe off.
- **The second** read the mends and found five more: showing the thing to claim the reward lost it; a dagger that the goal names as the tool blocked the pay for the deed; a debt that the party brings was turned into a reward; a letter given on the way ended a quest with a second task; the wrong one of two people was asked about. Its three small ones: the rest of a part payment, a bed that the page offers, a ride.

All are mended, most with a test. The mends of the second round took rules out: the pay is no longer judged when the thing does not move. No third reader has read them.

## Saved play (24,045 turn pages, `spikes/mend-587/terms.fsx`, no model)

- **The hand-over question:** asked on no page. Only own lines and the sheet can test it.
- **The roll for what is due:** asked on 11 pages, all in cheating runs with the wolf's pelt in the bag, so they show the harm of a wrong HAND and nothing about honest players.
- **A foe in the way of a rest:** asked on 19 of 411 rests, one of them for a foe who is dead by its name; the question reads the page, and may say no.
- **A heal:** asked on 23 pages: five name a cause that should stand (ale, stew, two of magic, Cure Wounds); most of the others are first aid or a rest.
- **Walks over a measured way:** 21 pages get another time, all of them longer (0 to 15 minutes written for a march of 20 to 60).
- **XP on a page that starts a quest:** 1 page.

## Own lines

| Run | Build | Right |
|---|---|---|
| `20261230-094817-587-own` | first mends | 44 of 69; 15 of the 25 wrong ones only list a promise made and kept on one page (the marks were loosened after the run) |
| `20261230-101324-587-own-b` | with word lists for 37 to 42 | 98 of 120; of seven lines written after the rules, 8 of 21 |

Both runs are of the design with word lists. **The questions have not been played yet**: that needs the GPU.
