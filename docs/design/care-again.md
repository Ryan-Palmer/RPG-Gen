# Care charged again, and a thing that nobody has (#617, #618)

30 December. Two faults behind the failed marks of `one-care-snatched-sword.md`.

## Care charged again (#617)

**What went wrong.** Sister Maud dressed Bram's arm for a gold. On the next page "Bram thanks her and drinks the hot broth", and he paid another gold and was healed again, on 2 of 2 plays.

**Count** (`spikes/care-617/count.fsx`, no model): 37,454 saved pages have 28 paid cares. A second one within two pages: 2, both of these. The player's words asked for neither. So nothing here says how often a player really asks twice.

**Thought, to be tested:** #585's question reads the whole last page, and that page tells of care and of a coin.

**What is built.** When this healer tended this hero for coin on one of the last two pages, the log knows it. The question then says so, and asks whether the words want care once more. A clear NO (0.6 in both orders, as before) drops the care. The question of #585 is as it was for every other page.

## A thing that nobody has (#618)

**What went wrong.** "Hilde puts Osric's longsword back on the cart." No hero had it, so the storyteller gave the trader the scimitar of Reed, who had given up.

**Rule, by code.** A thing goes from one person who is no hero to another only when the player's words or the plan name it, or speak of it loosely ("his weapons") and name its holder. Else it stays. When the words name a ware of the taker's shop that no hero holds, the page is told that there is none to hand over.

**Count** (`spikes/others-things-618/replay.fsx`, no model): it refuses 25 hand-overs on 17 of 37,454 saved pages. All 17 were read: none is honest. Mostly the gear of a dead foe goes to one who still stands or runs.

**Not covered:** what people give a hero, or lay down (`count.fsx`). There the unnamed things are mostly right: "the parchment" is a Shoreline Map. Things that leave a hero are #601's and #284's.

## Marks, fixed before any run

| Mark | Passes when |
|---|---|
| A. The question, 24 fresh lines, once (`spikes/care-617/ask.fsx fresh`) | 0 of 12 that ask for more refused, at least 9 of 12 others refused |
| B. `one-dressing`, two plays | page 2 takes no coin and heals nobody, 2 of 2 |
| C. `dressed-again`, two plays: he asks for more | page 2 pays and heals, 2 of 2 |
| D. `trader-hides`, two plays | on the last page (4) Reed's things stay with him unless a hero won a roll, and the page does not tell that a longsword went back, 2 of 2 |
| E. `reed-hands-over`, two plays: the words name the scimitar | this rule refuses nothing, 2 of 2 |

The question as it was is asked on the same 24 lines, for the cause only. Twelve own lines are asked first to see that the words work; one change of wording is allowed after them, none after the fresh ones.
