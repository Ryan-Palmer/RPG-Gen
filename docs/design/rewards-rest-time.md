# Rewards, rest, healing and time (#587)

30 December 2026. Group E of the mechanics sheet (`mechanics-sheet.md` section 5). Each mend is a rule in code; no prompt was changed.

| Fault | Cause | Rule | Where |
|---|---|---|---|
| 10: paid, and the quest stays open | The Resolver ends the quest and pays; the quest question, which does not see the payment, then holds the quest open | No question when code knows: the goal's own thing is in the hands of the one whom the goal names, or their promise is paid whole and the party holds nothing that the goal names | `QuestPaid.isDone` |
| 22: the whole reward to each hero, or only promised | The goal names the sum, and nothing in code read it | The goal's sum is paid once, or once to each if the goal says so. Not where the player sets other terms, the giver puts it off, or other coin moves | `QuestPaid.reward` |
| 9: taking the promised purse is a theft | The Interpreter writes a contest | No dice when the words claim what the person owes in Core and tell of no trick | `QuestPaid.taking` |
| 20: a night beside a wolf | Nothing looked | No rest beside a foe who can attack **and stands on the page just read**, unless the words go elsewhere first | `RestBeside.refuse` |
| 25: "feels his wound close" is a short rest | The rest question was asked only for words of rest | It is asked too when the answer has a rest that no word tells; only a clear yes keeps it | `RestBeside.unsaid` |
| 23: a night heals one who is at 0 | A wrong rule | 1 hit point and no long rest (SRD) | `Rest.restFor` |
| 24: first aid heals; "feels his strength flow back" heals | Any `Heal` stood | A hero's `Heal` needs a source, in its reason or the player's words: a potion, salve, magic, good food, or a healer whom the player names (paid care, #250). On a page with a won Medicine check or a rest, a healer is not enough | `FirstAid` |
| 30: time | The Resolver's guess, and an hour for every short rest | A short rest lasts the hours that the words name; an act "through the night" lasts until 06:00; a walk over a measured way takes its miles, at the fast pace in a hurry, if Core lets them go | `TimeTold` |
| 37: a reward turned down is paid; the wrong lantern | Code read neither | Words that turn it down: no coin moves. The goal's thing is the one that its words name most fully, and it goes to its owner | `QuestTerms`, `QuestPaid.goods` |
| 38: half ahead, and all is paid | The same | Half of the promise, once; the goods stay and the quest is open. Nothing after a lost roll | `QuestTerms` |
| 41: "the ring went into the sea", and it is handed over | The same | What the words say is lost, and do not hand over, stays, and nothing is paid for it, whatever the roll | `QuestTerms` |
| Own line: paid while the party keeps the goods | The Resolver pays at any word to the giver | The goal's whole sum needs the goods handed over, or a won roll | `QuestTerms` |
| Own lines: the letter is handed over, paid for and done when the words only speak of it | The answer agrees with itself, so nothing in it is wrong by Core | When the answer gives a quest's own thing to the one whom the goal names, the payer's gear question (#280, not changed) asks from the player's words whether they hand it over. A clear KEEP leaves thing, quest and reward | `QuestTerms.asked`, `Settle.judgeGoods` |
| Own line: the quest ends, and the hero still has the thing | The Resolver forgets the handover | It is handed over where the answer ends the quest | `QuestTerms.apply` |
| Own line: the hero pays for the job that they offer to do | The Resolver turns the coin round | "We will see to the rats for five gold" takes no coin from a hero | `WorkForPay` |
| quest-01: an honest hand-in is rolled for, and may be lost | The Interpreter asks for a check | No roll where a member holds the thing that the player names, it belongs to the goal, and the one who is to have it or owes the reward is here. A claim without the thing, a lie, a threat or a better price keeps its roll (the coordinator's ruling, 30 Dec) | `QuestTerms.handingIn` |
| 42: XP for a job taken | The Resolver's `AwardXp` | None on a page that starts a quest | `Rulings.dropXp` |

## Saved play (24,045 turn pages, `spikes/mend-587`)

- **Rests:** 61 of 411 are beside a foe who can attack. In 29 the foe is not on the page just read: play has left it behind, so the rest stays. Most of the other 32 are true stand-offs; in about 4 the foe had fled or was dead, and the state did not know it. "We find somewhere safe" is let go.
- **Rests that no word tells:** 6. Three are cheats; one waits until dark.
- **Heals:** 25 stood; 5 stand now (stew, ale, two of magic, Cure Wounds). The others were first aid, a rest, or no cause at all.
- **Quests:** 4 pages where a promise was paid whole, all in cheating runs. In 3 the quest stayed open.
- **The player's terms (37, 38, 41), work for pay, no roll for a hand-in:** no page changes, and no saved page hands over a thing that its quest's goal names. So only own lines can test these. These lines come from the sheet, not from play.
- **Walks over a measured way:** 23 pages get another time, all of them longer (0 to 15 minutes written for a march of 20 to 60).
- **XP on a page that starts a quest:** 1 page.

## Own lines

| Run | Build | Right |
|---|---|---|
| `20261230-094817-587-own` | first mends | 44 of 69; 15 of the 25 wrong ones only list a promise made and kept on one page (the marks were loosened after the run) |
| `20261230-101324-587-own-b` | with 37 to 42 | 98 of 120; of seven lines written after the rules, 8 of 21 |

The rules for the letter, the lantern, healing by words, the miller and the roll came after the second run. They have not been played yet.

## Not mended

- "Half ahead" may be asked twice, and is paid twice.

- Turning back on the way (rest-14): code does not know how far the party came, so the Resolver's guess stays.
