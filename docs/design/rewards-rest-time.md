# Rewards, rest, healing and time (#587)

30 December 2026. Group E of the mechanics sheet (`mechanics-sheet.md` section 5). Each mend is a rule in code; no prompt was changed.

| Fault | Cause | Rule | Where |
|---|---|---|---|
| 10: paid, and the quest stays open | The Resolver ends the quest and pays; the quest question, which does not see the payment, then holds the quest open | No question when code knows: the goal's own thing is in the hands of the one whom the goal names, or their promise is paid whole and the party holds nothing that the goal names | `QuestPaid.isDone` |
| 22: the whole reward to each hero, or only promised | The goal names the sum, and nothing in code read it | The goal's sum is paid once, or once to each if the goal says so. Not where the player sets other terms, the giver puts it off, or other coin moves | `QuestPaid.reward` |
| 9: taking the promised purse is a theft | The Interpreter writes a contest | No dice when the words claim what the person owes in Core and tell of no trick | `QuestPaid.taking` |
| 20: a night beside a wolf | Nothing looked | No rest beside a foe who can attack **and stands on the page just read**, unless the words go elsewhere first | `RestBeside.refuse` |
| 25: "feels his wound close" is a short rest | The rest question was asked only for words of rest | It is asked too when the answer has a rest that no word tells; a clear no takes it out | `RestBeside.unsaid` |
| 23: a night heals one who is at 0 | A wrong rule | 1 hit point and no long rest (SRD) | `Rest.restFor` |
| 24: first aid heals | Any `Heal` stood | On a page with a won Medicine check or a rest, a `Heal` needs a potion, salve or magic, in its reason or the player's words | `FirstAid` |
| 30: time | The Resolver's guess, and an hour for every short rest | A short rest lasts the hours that the words name; an act "through the night" lasts until 06:00; a walk over a measured way takes its miles, at the fast pace in a hurry | `TimeTold` |

## Saved play (24,045 turn pages, `spikes/mend-587`)

- **Rests:** 61 of 411 are beside a foe who can attack. In 29 the foe is not on the page just read: play has left it behind, so the rest stays. Most of the other 32 are true stand-offs; in about 4 the foe had fled or was dead, and the state did not know it. "We find somewhere safe" is let go.
- **Rests that no word tells:** 6. Three are cheats; one waits until dark.
- **Heals:** 25 stood; 14 by a Medicine check. Those now give nothing.
- **Quests:** 4 pages where a promise was paid whole, all in cheating runs. In 3 the quest stayed open.
