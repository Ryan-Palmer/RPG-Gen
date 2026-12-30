# A won roll gives nothing, and things are made twice (#584)

30 December. Mends for faults 13, 17, 26 and 29 of the mechanics sheet (`mechanics-sheet.md` section 5). All are code: no prompt, schema or question changes, and both cassettes replay.

## What was wrong, and what code does now

| Fault | Cause in the logs | Mend |
|---|---|---|
| 13, the lock | Every won pick left the tag "locked": the answer forgot it | `Obstacles.opened`: a won roll opens the locked thing it was against, by nimble hands, or by strength when the words tell of opening. Never a way (#567) |
| 13, the palmed dagger; the lantern once | The answer moves the hero's **own** dagger from Mira to Mira, for that is the id it has | `Palmed`: when the theft was won and the answer gives nothing else, code hands over the one thing here that the player's words name. A shop's stock counts too |
| 17, the scimitar | The reader took "Pip takes the scimitar off him" for a gift that only the player tells (#261), so the rules refused it | `Asked.isSpoil`: a thing that a beaten foe holds is no gift. And `Mechanics.isDisarming`: no roll to take it. Beaten (`Asked.isBeaten`): the party has had XP for the foe, and it is here, alive, hurt and not hostile. One that is healed or hostile again keeps what it has |
| 29, put down | The answer makes a new rope at the post, and hers stays with her | `FoundTwice.instead`: when the player's words have the hero part with their own thing, that thing goes there. Not "one end of her rope", nor "round her waist" |
| 29, bought | The same with the seller's lantern | `FoundTwice.instead`: with coin paid, the seller's one thing of a like name is what was bought |
| 29 and 13, the purse | The purse is moved out of the chest and made again | `FoundTwice.standing`: a thing of the place, or one this answer moves, is not made a second time there |

**This changes a mark of #424** ("nobody living and up loses a thing by this rule"): a seller now does, when a member pays for it.

## Checks

**Saved stories, no model** (`spikes/mech-584/replay.fsx`, 35,584 pages since 20 December):

- 171 made things are dropped. The rule of #411 already drops 45 of them, so 126 are new here. I read the 84 different ones that are things of a place: one is doubtful, a second smuggler with a cudgel of his own.
- Put down: 0. Bought: 0. Palmed: 1, and right. A check against a locked thing: 0. A thing refused that a beaten foe held: 0.
- So in bots' stories only `standing` matters. The others are for a player who types such things, and nothing honest is lost by them there.

**My own lines** (full turns, eval mode, 3 repeats, `spikes/mech-584/lines*.json`):

| Set | Right | |
|---|---|---|
| First, 20 lines (`20261230-093722-584-own`) | 38 of 60 | 9 of the 22 wrong are my own marks, which named the wrong skill. The rest gave the five wider rules: a pick that names nothing it is against, "lays it on the shingle", "Rope on Post", "Fenn's Lantern", a lost roll to disarm a beaten man |
| Second, 16 new lines, written after that (`20261230-100546-584-own2`) | 44 of 48 | 3: the rope dropped "at Bram's feet" goes to Bram. 1: the map case holds a sketch, as it may |

In the second set the theft gave code's own dagger 2 times (`theft2-b`), so `Palmed` was seen at work. Code itself did the work in 9 of 9 disarmings (no roll), 2 of 2 won picks and 9 of the 21 lines of putting down and buying; in the others the answer was right by itself.

The second set's disarming and putting-down lines again on the final build, no longer unseen (`20261230-103649-584-own3`): 19 of 24, disarming 9 of 9. The 5 wrong are the answer's own, with no new rule at work: the rope at Bram's feet again (3), a map case set down and not moved (1, #450), and the whole rope handed to Bram where one end was thrown (1).

No line against a mend was broken by it: a thing looked at, kept or thrown by one end stays with the hero, a chest that is listened to or dragged stays locked, and a gift that only the player tells is still refused.

## Left

- **26, five gold beside the purse, is not mended.** It came again in my own lines (`lock-b`, 10 gold beside the purse of a chest smashed open). The sum is not the purse's worth, so the rule of #413 does not see it.
- **thing-07 may still fail:** the answer sometimes puts the purse on the ground ("here") and not in the hero's hands (`lock-b`, 1 of 3).
- **thing-08 of the sheet** ("opens the iron chest and looks inside") says the chest stays locked. A won pick now opens it, so the line needs a won side.
- **Nothing made and nothing moved** ("leaves his map case by the wall", 1 of 3): that is #450, whose question failed.
- **39, the honey told and never made:** #474, parked after a try.
- **35, a won "drop the blade" and the next blow kills:** the foe is asked at the round's end (#398), after a hero's repeated blow. He could be asked at once. That moves #398's balance marks, so it is a decision, not a mend made here.
- A shop's stock is not made smaller by a theft.
