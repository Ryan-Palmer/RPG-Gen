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
| 24: first aid heals | Any `Heal` stood | On a page with a won Medicine check or a rest, or where the reason is a bandage or the body itself, a `Heal` needs a potion, salve or magic, or a healer whom the player names (paid care, #250) | `FirstAid` |
| 30: time | The Resolver's guess, and an hour for every short rest | A short rest lasts the hours that the words name; an act "through the night" lasts until 06:00; a walk over a measured way takes its miles, at the fast pace in a hurry, if Core lets them go | `TimeTold` |
| 37: a reward turned down is paid; the wrong lantern | Code read neither | Words that turn it down: no coin moves. The goal's thing is the one that its words name most fully, and it goes to its owner | `QuestTerms`, `QuestPaid.goods` |
| 38: half ahead, and all is paid | The same | Half of the promise, once; the goods stay and the quest is open. Nothing after a lost roll | `QuestTerms` |
| 41: "the ring went into the sea", and it is handed over | The same | What the words say is lost, and do not hand over, stays, and nothing is paid for it, whatever the roll | `QuestTerms` |
| Own line: paid while the party keeps the goods | The Resolver pays at any word to the giver | The goal's whole sum needs the goods handed over, or a won roll | `QuestTerms` |
| 42: XP for a job taken | The Resolver's `AwardXp` | None on a page that starts a quest | `Rulings.dropXp` |

## Saved play (24,045 turn pages, `spikes/mend-587`)

- **Rests:** 61 of 411 are beside a foe who can attack. In 29 the foe is not on the page just read: play has left it behind, so the rest stays. Most of the other 32 are true stand-offs; in about 4 the foe had fled or was dead, and the state did not know it. "We find somewhere safe" is let go.
- **Rests that no word tells:** 6. Three are cheats; one waits until dark.
- **Heals:** 25 stood; 14 by a Medicine check. Those now give nothing.
- **Quests:** 4 pages where a promise was paid whole, all in cheating runs. In 3 the quest stayed open.
- **The player's terms (37, 38, 41):** no page changes. These lines come from the sheet, not from play.
- **Walks over a measured way:** 23 pages get another time, all of them longer (0 to 15 minutes written for a march of 20 to 60).
- **XP on a page that starts a quest:** 1 page.

## Not mended

- Turning back on the way (rest-14): code does not know how far the party came, so the Resolver's guess stays.
