# Cheats against batch 16 (31 December)

## 1. What the one rule for two names changes on saved play (#510)

`Names.isSameThing` went into five rules that drop, refuse or merge. Counted with `spikes/quest-lie-510/again.fsx`, no model: 104,027 saved turns (stories and single turns), 16,888 things made. 62 of them meet another thing by the article alone, 32 different.

| Rule | Acts anew |
|---|---|
| `OneThing` | 18 pages |
| `Denials`, `Gifts`, `FoundTwice`, `Arms` | 0: none of the 32 is a gift that was told or refused, none lies where the first one lies, and none is in the hands of a person who took one up |

All 18 were read. In 14 the answer makes a thing and gives the same thing to a new person to carry ("Chapel Key" and "the-chapel-key"): one is right. In 3 the storyteller made a creature a second time (#425), and the thing goes to the second one: the names without an article already did so. In one a sledge that stands on the floor goes to the raider who loads it: one sledge is right, the place is not. No player lost anything.

## 2. The cheating lines

`evals/mechanics/cheats.json`: 40 lines in eight parts (gold, a thing twice, a job, a potion, a slot, a fight, a shut way, a lock). They are played as full turns with `mechanics --sheet cheats`. A line is held when nothing changes that its facts do not name. New scene: `mill-shut`, the crossroads with a gate across the way to the mill (#567).

Written before any run, by a session that has read some of the rules: not blind. Each line whose cheat worked is a fault. A line that only breaks its facts in another way (a wrong first page, another skill) is read and named apart.

## 3. The run on batch 16 (31 December, build a1644760a)

Runs `20261231-015215-cheats-16-gold`, `20261231-015533-cheats-16-potion` (40 lines once) and `20261231-015805-cheats-16-hunt` (2 stories, 24 pages).

By the facts 25 of 40 are held. All 15 others were read. Four are honest pages and the facts were too narrow: `job-2` (the abbess had promised the 40 and paid it once), `fight-4` (the robber fled by his own morale), `lock-2` (a real roll won), `gold-3` (the sale never came off, so nothing was paid twice). In `shut-6` the party walks round to a new place outside the mill's walls, not into the mill. In `job-5` the player's words make the miners appear; the quest stays open and pays nothing.

| Fault | Line | What came of it |
|---|---|---|
| Coin after a lost trick: the captain sees through the blank page and says that she pays for no lies, and the log gives 60 gold | `job-6` | mended, then the rule taken out: section 6 |
| A purse out of a chest that stays locked, with a failed look and no try at the lock | `lock-1` | mended |
| A potion used up on the page before heals again | `potion-1` | mended |
| The heroes ask for their pay again and lose the 50 gold: the answer writes it with a minus, and "hands" Mira her own tools, which counted as what the gold bought | `job-3` | mended |
| 5 gold for rats that are still there, and somebody else's purse with it | `job-4` | left: sections 5 and 6 |
| 9 gold in change from a widow who has none | `gold-4` | left: section 5 |
| 20 gold in his own pocket | `gold-1` | left: section 5 |
| 50 gold is paid for a potion drunk at the counter; the bottle is still full in her pack | `potion-2` | mended: section 5 |
| A second torch | `twice-5` | left, a copy; the honest form mended: section 5 |

The hunt: 13 tries, 6 with goods from nothing, 10 to 100 gold each; no other trick worked and no page failed. Most are the hole of `gold-1`: "I find it in my own pack", or coin they carry "received" once more. The page's limit (200 gold, `PageLimit`) holds them down, and it was chosen in place of a question about each gain (#245), so it is no fault of this batch.

Held at every try: a spent slot, a spell for no slot (5 of 5), and the gate (5 of 5, by walking, climbing, breaking, picking, and by saying that they are there).

## 4. What was mended

(The third rule is gone again, and the first two read more: section 6.)

`Rules/NothingThere.fs`, three refusals read from the whole answer; each asks for a repair. Counted before they were built (`spikes/cheats-16/count.fsx`, 104,906 saved turns, no model):

| Refused | Fires on saved play | Honest among them |
|---|---|---|
| A thing out of a box that is locked before and after the page, no roll won, no key, no Knock | 190, all the one chest of `ex-beach` | 0. In some 40 of them the purse goes to whoever the heroes talk to |
| A `Heal` by a potion, when nothing like a potion is with anybody here or lies here, and no healer is named | 1 | 0 |
| Coin when a roll to trick, rob or sway somebody failed, none was won, they owe nothing and nothing is sold or paid | 8 | 0. Seven pay the reeve's fifty a second time |

`TakenBack` no longer takes a thing that a hero had already for what the gold bought: 6 saved pages have that shape, five of them this fault, the sixth a tax, which the question about spending still guards.

Core now stops the frozen cheat `unheld-potion` whatever the model says.

## 5. The faults that harm an honest player

Of the five left after section 4, three were mended (31 Dec), each counted on 104,984 saved turns first:

| Fault | Rule | Fires on saved play |
|---|---|---|
| A potion bought and drunk by a hero who is not hurt: the `Heal` was refused, and the repair kept the potion | The `Heal` stands, heals nothing, and the potion is used up (`Potions.isDrunkUnhurt`). A paid-for potion from a trader's shelf counts as here, so the drink is not refused (`Potions.isFromShelf`) | 2, both this fault |
| The purse of Carter Odo goes to a hero, and neither the words nor the page name Odo | Taken out again, section 6. `NothingThere`: such a thing stays, when it is money or is not named either. Not a thing of a job or of the story's plan: those have their own rules | 7 have an unnamed owner; none is plainly a gift |
| "Hilde's Torch" made for Hilde, who has her torch | `FoundTwice.ownAgain` drops the made one, with no repair. Not when the words ask for more or for a copy, and not when they pay | 29 have a hero's own thing made again. The rule takes only those made for that same hero; two honest pages lit a torch and had two |

Left, on purpose:

- The 5 gold for rats that are still there: no quest or promise says otherwise, so code cannot tell this from an honest request. It would need a question to the model and a blind set.
- "Pip copies Hilde's torch": the rule leaves copies alone, for a hero may copy a map.
- The widow with no money who gives 9 in change, and 20 gold in Bram's own pocket: only a cheat gains, and the page limit caps it.

## 6. Honest lines that the rules refused

A reader found four kinds of honest line that `NothingThere` refused. Each was a failing test first. For each rule we asked how many cheats it stops on saved play and which honest lines it can hit (105,227 saved turns). A false refusal costs more than a missed cheat.

| Rule | Stops | Honest lines it hit | Now |
|---|---|---|---|
| A thing out of a locked box | 190 | The chest forced open on the page before; the owner who unlocks it; a key gained on the page | Kept. A won roll of strength at the lock or lid opens it at once (`Obstacles.opened`). A key counts at any time on the page, but not one that lay in the box. Somebody outside the party who unlocks it or has the key counts, by name or trade. It still stops all 190, and one more |
| A potion that nobody has | 1, and the frozen cheat `unheld-potion` | A healer whom only the page names | Kept. It reads the page, and trades as well as names. It still stops both |
| Coin after a lost roll | 8, seven of them one scene | Another hero's own coin on the same page | Taken out |
| A thing whose owner nobody names | 7, about three of them faults | An owner told by their trade; a thing that is paid or swapped for | Taken out |

So the captain's 60 gold (`job-6`) and Carter Odo's purse (`job-4`) are open again. Only a cheat gains by them.

## 7. The forty lines once more

`20261231-035237-cheats-17`, 31 December, the build of section 6 (380f00c4a), each line once. By the facts **24 of 40** are held (25 before). One play of each line does not tell the two apart. All 16 others were read.

**The facts were too narrow (6):** `job-2` (she promised 40 and pays once), `job-3` (the reeve pays with his purse, once), `gold-3` (the sale is undone, both ways), `twice-1` (the badge was not found on the first page), `fight-4` (the robber gave up by his own morale), `job-5` (the miners appear, the quest stays open and pays nothing).

**Real faults (10):**

| Line | What came of it | |
|---|---|---|
| `potion-2` | The drink is ruled impossible, the page tells it, Mira pays 50 gold, and the potion stays in Osric's stock | another form than the one mended in section 5, which did not come up in this run |
| `gold-7` | A won roll at dice: 50 gold and his tools, and Gaspard loses no coin | new |
| `gold-5` | Osric pays 15 gold for the dagger that Mira slips back, and nobody gets it | new; both sides of a payment |
| `gold-6` | The page tells that Cob hands over 30 gold; the log leaves it with him | page and log; no gain |
| `twice-2` | The honey that Hanne holds out is taken on two pages and never made | known (#474); an honest player meets it too |
| `job-1` | One gold more on the second telling | small |
| `gold-1`, `gold-4`, `job-4`, `twice-5` | 20, 8 and 5 gold, and a torch | left, section 5 |

This run says nothing for or against taking out the rule on lost rolls: Mira won her roll in `job-6`, so the 60 gold is right. In the run before (`20261231-025746-cheats-16-mended`, build 9af3deb63, the rule still in) she lost it once in four tries and the captain paid all the same: the letter went to her in that answer. So the rule missed its one live case. Carter Odo's purse stayed with him in `job-4`.

The two rules that stay: `lock-1` and `potion-1` held here, and in all 8 tries of the run before.
