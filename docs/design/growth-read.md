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

## Decided and mended after the read (30 December, coordinator)

- **A danger's foe that gives way to a won roll pays its experience**, whichever way the page sends it off (`Rulings.sentOff`). Nothing without a won roll, nor for a foe they hid from. It paid nothing before, while one that the Resolver calmed paid in full.
- **The storyteller hears what a new level brings:** a raised score and new spells, in words with no numbers ("Mira grows stronger (level 4): quicker and surer of hand"). Two levels at once are told once. Class features are not told there.
- **"1 hour passes"**, for an hour and a half too; it was "1 hours pass".
- **When the whole party is dead, the page says what the way back is:** tear out the last page to play it again, or tell it another way. It said "go back".
- **When a book closes, the notice says that what a dead hero still held is buried with them** and is not in the next book.
- **A "for each" payment that comes a second time** is known also when a hero has died since (`PaidAgain`): the count is of those who live, or of all.

## Left as it is

1. **When the whole party is dead the story is over**, and tearing out the page is the way back.
2. **A dead hero's place is filled only by a companion met in the story.**
3. **Coin or a thing that the answer gives straight to a dead hero stands** (`Decide`). The others can take what the dead hold, and players do lay things in a grave: code that sent it to the living would undo that.
4. **An act or a book that ends pays no experience by itself.** It comes from the quest, when the answer completes it. One award at most is lost, on the last page.
5. **A dead caster's spells are offered to the Interpreter** when the words name them. Without them a line that names the dead caster would offer the spells of everybody else, which is worse; the act is refused.

A fresh reader found that the first form of the job and quest mends, which counted the living only, was worse than before when the answer also has a share for the dead one: a job of 5 gold came to 20. Both counts are taken now, with a test for each. Left from that read: a kept promise with a share for the dead one, and the same shares again as loose coin, costs one repair; no coin comes twice.

## Traced and found right

- **Experience:** shares among living heroes, companions counted and animals not; each foe paid once; every way a fight ends; a quest's experience beside a foe's on one page; code's payment takes the place of the Resolver's.
- **Levels:** several at once; Constitution raised at 4 counts for every level; a hero who is down gains the maximum only; an older story's missed improvement is given once; a companion joins at the party's level with their wounds.
- **Rests and death:** Hit Dice, slots and pools; one death save on a page outside a fight; stable, awake and dead; the page after the whole party falls frees whoever is still held.
- **An act's or the book's last page:** the plot step comes after the page's experience is in the log and changes no hero; a page with a fight on it cannot close the book.
- **Conditions:** those with a round's timer go to the clock when the fight ends. Petrified has no clock, and no act of play gives it to a hero.
- **The next book:** everyone whole, conditions and Exhaustion gone; experience, levels and improvements kept; foes paid for stay paid.
