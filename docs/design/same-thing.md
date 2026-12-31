# A thing that the world holds is moved, not made again (31 December)

Five rows of the sheet on batch 26: a hero's own thing is made a second time (`thing-01`, `thing-06`), a comrade's namesake is taken (`thing-12`), a ware is made and the seller gets nothing (`trade-01`), a won theft brings nothing (`trade-13`). Asked: do one or two simple rules serve them all? **Three rows are mended, two stay red.**

## What the saved turns show

`spikes/same-thing/count.fsx`, 55,651 turns since 20 December, no model, the sheet's runs left out.

| | Pages | Different lines | Read |
|---|---|---|---|
| (a) A thing like a hero's own is made on the ground, and theirs stays | 203 | 77 | nearly all another thing: a rusted shield, a smuggler's dagger. A few are the hero's own, slipped from the hand |
| (b) A comrade's thing is taken while another like it is here | 12 | 9 | all but one honest or beside the point; against its keeper: 1, no theft |
| (c) A ware is bought and made anew, the seller has no less | 6 | 4 | two from builds before #586 |
| (d) A won sleight of hand with a word of theft, nothing gained | 11 | 8 | the log has the thing on 2: a sack whose knot is cut, a ring that the watch keeps |

So "moved, never made again" as a general rule would break honest play on nearly every page of (a). What tells the hero's own thing from another is its owner's name, or the player's plain words.

## What is in

- **The hero's name says whose it is.** "Fenn's Dagger", made on the ground here, while Fenn has his dagger: his own goes there. Not when the player's line names such a thing: then it may be a new one. On the saved turns it acts 4 times, on 2 different pages, and both are right: a dagger and a spellbook that slipped away. A third, a warhammer that fell with its hero, is missed since the reader, for the line has "swings her warhammer".
- **Put down, by its whole name.** `FoundTwice.letsGo` knew "puts down his torch", and not "puts his map case down".
- **Left there.** "Mira ties her rope to one of the ferry posts and leaves it hanging there": the "Hanging Rope" is her rope. A longer name counts only with these words, after a verb of tying or setting, and when no word before "leaves" tells of another ("the wall torch").
- **A deal is read again at its right price** (`Resolve.attemptWith`). "Steel Dagger" at 5 gold was not read as the smith's dagger, for a longer name is a ware only at the ware's price (`which-thing.md`). Then the price rule brought it down to 2, and nobody looked again. Now the smith's till and stock follow. An "Ornate Dagger" that he offered for 40 stays one. Only for one who keeps a shop.

The last three never act on the saved turns: bots seldom put a thing down or haggle.

## The saved answers of the sheet, played again

Batch 26's pass: `trade-01`, `thing-01` and `thing-06` are wrong then and right now, nothing is right then and wrong now, and 146 of 165 have the same log. Batch 21's pass: `thing-06` is right now too. Both cassettes replay unchanged. Not played with the model.

## What stays red

- **`thing-12`** (the miller's lantern). The log knows that the won roll was against the miller, and that she has a lantern. It is not enough: "Mira sneaks past the miller with the lantern" is the same log, and the lantern is Bram's. A rule would steal the miller's.
- **`trade-13`** (the palmed dagger). The answer has no op at all, and Mira has a dagger of her own. "Slips a dagger into her sleeve" may be hers. Only words tell, and none of the saved turns would be mended.

## What a fresh reader found

Lines that the first version broke, run on the code with made-up answers. Mended, each by a guard that leaves things as they were:

- "Bram asks the smith to forge him a new dagger", a letter written while he carries one, a spell that shows Bram's dagger: his own went to the ground.
- "Compares his key with the iron key and leaves it there", "lights his torch from the old wall torch and leaves it there": the other thing was taken for his.
- "Ties half of her rope": all of it went.
- "Puts her lantern down to read, then picks it up again": it stayed on the ground. The older verbs had this fault too.
- A thing "bought" from somebody who keeps no shop, at a wrong price: theirs was taken.

Not mended:

- "Cuts her rope in two and leaves it there" was not tried again. "Cuts" is no verb of tying.
- "Bram searches his old bedroom" with a "Bram's Cloak" made there: the cloak he has goes down. The line does not name it. He can take it up.
- "The best blade she has": a "Masterwork Dagger" that no price was told for comes as the shop's "Dagger". Same weapon, same 2 gold as before; the name is lost.
- "Buys a dagger, and finds a torch": where the answer has both under one sum, the shop sells both. The hero pays what they paid before.
