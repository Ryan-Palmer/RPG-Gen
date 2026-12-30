# A bug read of what a hero becomes (#582)

30 December 2026. One reader, code only, no model and no play: experience, levels, rests, death, and the next book. It goes on from `rules-read.md`, `fights-read.md`, #600 and #610, and does not repeat their lists. Every mend below has a test that failed before it (`FallenTests`, `QuestPaidTests`).

## Mended

All have one cause: a hero who dies for good stays in the party's list, and these places counted or chose from that list without a look at who lives.

| What a player met | Cause | Mend |
|---|---|---|
| A promised payment went into a dead hero's purse: when the answer names nobody and the dead one is first in the party, or when it names the dead one | who can take it was any hero but an animal | a living hero takes it, and a dead one's share goes to the others, as an animal's does (`Payments`) |
| What the party is to carry for a job was handed to the dead hero | the first of the party takes it | the first who lives (`SideQuests.take`) |
| A job's pay came three times (15 gold for a job of 5) after a death: the answer gave the whole sum to each living hero, and the player's words named somebody else who was there | "the whole to each" was looked for once for each member, the dead and animals too | for each hero who lives, or for every member when the answer has a share for the dead one too (`JobCoin.takers`). A party with an animal had the same fault |
| "30 gold each" paid to the two who live of three did not count as the quest's reward, so the plain exchange did not end the quest | the sum was taken times all heroes | times those who live, or times all when the dead one has a share too (`QuestTerms`) |
| A skeleton could threaten two casters whose fighter had died | the dead fighter still made it fair | only the living count (`Dangers.suits`) |

## Not mended: decisions, worst first

1. **A foe that gives way to a won roll pays no experience when code sends it off.** Won over by the Resolver's own answer it pays its full share (#133), and one that flees a fight pays too (#136). But the foe of a danger that backs down or leaves after a won roll (`Dangers.yielded`) pays nothing, since `dangers.md` section 4 gives a danger "no reward but a fight's normal XP". That line is older than the rule by which the foe gives way (`danger-ends.md`). Advice: pay it for a won roll only, not for hiding or waiting; `PaidFoes` already stops a second payment. A few lines.
2. **When the whole party is dead the story is over, with no way back but tearing out the page.** No next book either (`Sequel.mayFollow`). By design (#126); a player at Hard will meet it.
3. **A dead hero's place is filled only by a companion met in the story.** The player cannot bring in a hero of the library or a new one, in the same book or in the next. In the next book the dead one is left out and the party is smaller.
4. **What a dead hero held is buried with them when the next book begins:** gold, a quest's reward, a named sword, unless somebody took it before the end. Nothing tells the player so. Advice: the living take it with them, or one line on the page that closes the book.
5. **The storyteller is not told what a level brings.** It gets "grows stronger (level 4)"; new spells and raised scores are on the Party page and in the journal only. A change of the prompt.
6. **"1 hours pass"** is what the storyteller reads after a short rest, and after 90 minutes too (`Slice`). A change of the prompt, one word.
7. **A "for each" payment that comes a second time** is measured with the dead and animals counted (`PaidAgain`). Left to #430.
8. **Coin that the storyteller's answer gives straight to a dead hero stands** (`Decide`, `ChangeGold`; a thing too). Only what code pays or hands out goes to the living. It is not lost at once: the others can take what the dead hold. A refusal would cost a repair, and an honest payment when the repair fails.
9. **An act or a book that ends pays no experience by itself.** It comes from the quest, when the answer completes it; a main quest left open on the last page pays nothing.
10. **A dead caster's spells and features are still offered to the Interpreter** when the player's words name them (`Interpret.interpretRequest`). The act is refused, so it costs only words in the prompt.

A fresh reader found that the first form of the job and quest mends, which counted the living only, was worse than before when the answer also has a share for the dead one: a job of 5 gold came to 20. Both counts are taken now, with a test for each. Left from that read: a kept promise with a share for the dead one, and the same shares again as loose coin, costs one repair; no coin comes twice.

## Traced and found right

- **Experience:** shares among living heroes, companions counted and animals not; each foe paid once; every way a fight ends; a quest's experience beside a foe's on one page; code's payment takes the place of the Resolver's.
- **Levels:** several at once; Constitution raised at 4 counts for every level; a hero who is down gains the maximum only; an older story's missed improvement is given once; a companion joins at the party's level with their wounds.
- **Rests and death:** Hit Dice, slots and pools; one death save on a page outside a fight; stable, awake and dead; the page after the whole party falls frees whoever is still held.
- **An act's or the book's last page:** the plot step comes after the page's experience is in the log and changes no hero; a page with a fight on it cannot close the book.
- **Conditions:** those with a round's timer go to the clock when the fight ends. Petrified has no clock, and no act of play gives it to a hero.
- **The next book:** everyone whole, conditions and Exhaustion gone; experience, levels and improvements kept; foes paid for stay paid.
