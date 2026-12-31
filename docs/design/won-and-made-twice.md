# A won roll gives nothing, and things are made twice (#584)

30 December. Mends for faults 13, 17, 29 and 35 of the mechanics sheet (`mechanics-sheet.md` section 5). All are code: no prompt, schema or question changes.

A first version read the player's words with lists of verbs. It passed my own lines (44 of 48) and was sent back by review, because the word lists broke ordinary play. This page tells of the second version, which reads the log. It has been played on my own lines only (below).

## What code does now

| Fault | Mend | It misses |
|---|---|---|
| 13, a won pick left the chest "locked" | `Obstacles.opened`: a won roll was against a locked thing that the players see, and the page then took something out of it, so it is open. Not when the page locks it again | A lock that is picked and nothing taken out; a check whose target is not known |
| 17, a beaten foe keeps his blade | `Mechanics.isDisarming`: no roll when nimble hands take a thing off a beaten foe who holds it, and the act is against that foe. He is then not asked for it, whichever step took the roll away (`isDisarmed`) | A check whose target is not known, and an act by strength, for it may be a hold or a shove |
| 29, a thing of the place made again | `FoundTwice.standing`: a made thing is dropped when the one thing of that name is in the very same place, or is put there by the same answer. Weapons and armour are never dropped: a second robber may throw his down beside the first one's | A thing bought or put down that is made again |
| 35, "drop the blade", and a companion's repeated blow (D1) kills him | `Round.holdsFor`: a hero whom the player did not mention holds the blow at a foe who is being told to give up. The next round repeats it | A hero whom the player named strikes all the same |

**Beaten** (`Asked.isBeaten`): the party has had XP for the foe, and it is here, alive, hurt, and has yielded (Indifferent). A friend, a healed one or one that is hostile again is not.

**35, why the blow is held.** The other way was that the foe answers at once. In 3,145 different saved fight rounds, 29 acts told a foe to give up; answering at once changes all of them. In 5 a hero without an order struck at that same foe, and 2 of those foes died: only such rounds change by holding. #398's balance was played with an order for every hero, so it does not move. The blow is held only for a foe who would answer (`FoeAi.mayGiveUp`: it still stands and can act, and has half its HP or fewer or is the last of several), and not once the act has failed.

## Count over saved stories, no model

`spikes/mech-584/replay.fsx`, 35,584 pages since 20 December: 162 made things are dropped. The rule of #411 already drops 45 of them, so 117 are new. I read the different ones of the first version (84 of things of a place; this version drops a part of the same): one was doubtful, a second smuggler's cudgel, and weapons are now kept. The lock and the disarming never come up in those stories: the bots do not play so, and only tests cover them.

## Played with the model

Three passes of each line on Gemma, runs `20261230-142653-584-mends-one`, `20261230-142920-584-mends-two`, `20261230-160806-584-again-1` and `20261230-160919-584-again-2`.

- **Lock:** of seven won tries at the locked chest, the six whose check named the chest opened it. The seventh named nothing, so the purse came out and the chest stayed locked.
- **Beaten foe:** 6 of 21 turns right at first. He was still asked for his blade when the roll check had taken the roll away. With that mended, 12 of 21. The other 9: the check names nobody, so it rolls (4); a kick at the blade rolls, and then he is asked for it (3); "retrieves" is not one of the words of a taking (1); once Cob got Pip's map case, which is not of this ticket (1).

## A reader who had not seen the work

A later review found two more, both mended: the blow was held for a foe who had been killed meanwhile, and a second yielding robber's scimitar was dropped.

Found, and mended: the blow was held for a foe in good health, who would not answer; a Prone hero who held did not get up; without the roll, the beaten foe could be asked for his blade and refuse; "pins him before he reaches the scimitar" needed no roll; a snare torn up and set again was dropped; a chest locked again was opened.

Found, and left:

- "Reaches through the bars of the locked cage and lifts out the key", won, opens the cage. Rare, and the tag binds no rule.
- A hero who makes a second thing of the same name in the same place and does not say so ("sets a snare") loses it.
- When the act comes later in the turn order and then fails, the blow was held for nothing.

## Not mended: these stay red

- **13, the palmed dagger.** The answer gives the hero her own dagger. A rule on the player's words was taken out. If it is worth it later, it is one closed question: what did they take, and from whom.
- **26, gold beside the purse.** The log cannot tell a few loose coins from some of the purse's own. A rule (less coin than the purse's worth goes) fired on none of 44,873 saved pages and was taken out.
- **29, bought and put down.** Two rules fired on none of 35,584 pages and were taken out. Nothing moved at all is #450.
- **39** is #474, parked.
- **thing-08** says the chest stays locked. After a won pick with the purse out it is open, so the line needs a won side.
