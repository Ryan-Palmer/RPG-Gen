# A bug read of everything but typed prose (#582)

30 December 2026. Three readers, code only, each a part: the commands, the trade counter and the map; the library, the next book and undo; the ribbons, invitations and controls. Each find was checked against the code before it was believed. Every mend below has a test that failed before it. No coin or thing is made or lost by any button, and no state was found that a player cannot leave.

## Mended

| What a player met | Cause | Mend |
|---|---|---|
| A job just taken was not under the Quests ribbon until the next page or a reload. The map did not tell how far a new way is, so "Go there" could begin a long march with no warning | the steps after a page make the job and measure the way when the page is already shown, and the page then took only the people from the new state | it takes the party, the quests and the map too (`refreshAfter`) |
| A blow on somebody who resists it, or a raging hero, showed the dice's damage: "9 damage", and 4 hit points gone. Double or no harm was shown wrong too | the roll held the dice | the roll holds the harm done (`Harm.dealtTo`), for weapons, foes and spells |
| `/flee` by a shut way: the whole party lost its round and the foes struck. The quill itself offered the way | the refusal came only in the round | refused before the page, and not offered |
| Heroes chosen for one tale were gone once another tale's form was opened. The heroes' lines before a next book likewise | one place for all forms | kept for each tale and each book, over a reload too |
| "Make a Stealth check" from the DM's answer stayed under later pages, and wrote its old check over the words in the quill | nothing took it away | it goes when a page is written or torn out |
| `/use` and `/give` could not reach a thing in the hero's own bag, though the Party page shows it and a trader buys it | only what is held directly counted | what is named is looked for in the hand first, then in their own bags, never in a locked one. A healing potion drunk from a bag is used up (`Potions.heldBy`), in typed prose too. A weapon for `/attack ... with` must still be in the hand |
| A foe beaten in one book could pay XP again in the next | who has paid was not carried | carried for those who go on (`Sequel`) |
| "The way there leaves from ." on the map | no way on the map leads there | "We cannot set out for it now." |

A fresh reader found that the first mend for bags made a like thing in the hand ambiguous, left a drunk potion whole and reached under a lock; all three are in the table's mend. Also from that read, left: the DM screen says "XP paid for" on a next book's page 0, and the map's redraw after the last steps moves the keyboard's focus from "Go there" to the place's mark.

### The second part, the same day

| What a player met | Cause | Mend |
|---|---|---|
| Buy A, buy B with a won bargain, take B back: A could not be taken back any more | B's roll stayed as the last entry at the counter | what stays of a deal taken back is no longer in the way (`CounterEntry.lastDeal`). The next entry holds the shop as it was before both deals, with the day's bargaining spent, so no coin is made; the property tests of random deals and undos cover it |
| `bram: /dodge` alone, in a fight, was read as prose, and a wrong one turned a page | only a line that starts with "/" was a command | in a fight a line that starts with a party member's name, a colon and a slash is one, and the quill checks it. Old pages are read as before |
| A trader kept no shop in the next book | the shop was not carried; and a trader's role may be out of their description by then, so the question could say NOTHING | the shop goes on with its stock, goods and mood, and a week's trade in the till: at least what a new shop has. Sold-out stock stays sold out, as `trade-1b.md` has it |
| A rest beside a foe who threatens the party was not asked about when the page calls the foe by another word | only a foe named on the page counted | the danger in play is asked about when the page names no foe (`RestBeside`). The question and its bar are the same |

The harm in a roll is also what the Resolver and the Narrator's facts are given. No prompt's words changed.

## Not mended, worst for a player first

1. **"Keep in the library" pressed twice makes two files.** So documented; the button could remember.
2. **A companion who went their own way is "fled" in the Bestiary**, as DECISIONS defines the word. "Parted" would be kinder.
3. **The counter compares the number of pages and deals, not the page's words.** A page written again in another tab passes, but the offer is judged on the new state all the same.

## Traced and found right

Commands: no argument, wrong case, ids and shared names; people dead, down, hidden or absent; two orders for one member; fight-only and peace-only commands; a story that has ended. Trade: a double press; leaving while an offer waits; a trader who left, died, turned hostile or joined; part stacks, full bags, a quest's things, limits of purse and till; no profit from buying and selling back. The map: the button and the server use one rule; already there, in a fight, all down, two tabs. The library: bring, save back, export and delete while in a story. Beside a danger, outside a fight: `/rest` as a command gets the same question as a rest in words, a refused rest lets the foe strike as warned, and no night event comes; a deal takes no time, does not count as an answer to the foe, and a hostile trader does not trade.
