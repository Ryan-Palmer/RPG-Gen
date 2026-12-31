# What leaves a pack

31 December. Follows `evening6-small.md`, where a pack from a class's kit began to hold what the SRD puts in it. Nothing counted it, so oil, caltrops and ball bearings could be thrown without end.

## What holds now

- **The SRD's own numbers** (`Srd.packContents`): an Explorer's Pack has 10 torches, 10 rations and 2 flasks of oil; a Burglar's Pack 10 candles, 7 flasks of oil, 5 rations and one bag of ball bearings; and so on. A rope, a lantern, a waterskin and ink have no number and stay.
- **One event, only when something goes**: `PackUsed(pack, thing, count)`. What is left is the number less what the events say (`Packs.contents`). An old story has no such event, so its packs are full and nothing in it changes.
- **The player's words use it up, by code** (`Packs.usedUp`, no model): oil or holy water thrown, poured or splashed; caltrops and ball bearings thrown or scattered; a torch or a candle lit; rations eaten, shared or thrown; parchment written on. "Two flasks" is two, and "we eat rations" is one for each hero.
- **Only an act that was played**, and whose own intent names the thing. The thing must be what the verb is done to: "by the light of a torch", "strikes the bandit holding the torch", "throws his cloak over the burning oil", "lights the torches on the wall", something said aloud and a question use nothing. "One of his ten torches" is one. A torch or a flask that the party has outside the pack goes first, and the pack loses nothing. Where the words are not sure, nothing goes: too little is counted rather than too much.
- **What is left is told**: on the sheet, to the DM (`/ask`) and to the storyteller, "oil (1 flask), 9 torches". The page's facts say "1 of the oil used up, 1 left".
- **Caltrops and ball bearings can be gathered up again** (`PackUsed` with -1), as the SRD has it, without its ten minutes.
- **When the last is gone** the act that would use one is refused: "Bram has no oil left". A comrade's pack beside the hero serves too, and the last torch can be lit again while it burns. **Nothing else is refused**: the object check knows all that a pack ever held, as before, so "Bram shoots the goblin caught in the caltrops" and "holds his torch high" are played. A first form took what had gone out of that check too, and refused both.
- **In a fight** the same count holds, by the round's own orders.
- **No forced clock**: a day or a journey eats no rations, and a torch that burns down asks for no new one.

## The "has no ..." question

It now reads what the hero's pack holds beside the hero's things. Its text changes only for a hero with a pack. Neither cassette has one, and both replay unchanged.

## The saved pages, played through it

30,875 saved turns (12,577 page lines of older builds do not load, and are not in this). No model.

- **As they are**: hardly any saved hero has a pack yet. Nothing is used up and nothing is newly refused.
- **The worst case**, every hero given a pack in which all that is counted has gone: 11 acts with a Dungeoneer's Pack, 2 of the same with a Burglar's, none with a Scholar's. All of them light a torch or share rations, so all are rightly refused.
- **The honest case**, a full Explorer's Pack for each hero, counted down over the whole story: none refused.
- **Not seen**: what the model copies as the act's thing is not in the log, so refusals by that road could not be played again. The code gives them the same answer as before.

## What this does not do

- The refusal takes the whole act: at the eleventh torch "We light a torch and start down the stair" stops the going too.
- "Throws the wolf his ration" takes none: only the thing right behind the verb is read.
- "We keep fighting" repeats an order without naming the oil, so it takes none.
- A line that does something and sets out over a road of days is told as the journey, and a torch lit in it costs nothing.
- An answer of the Resolver's that makes "a flask of oil" as a thing of its own does not take it out of the pack.
- Things in a pack still cannot be sold or handed over one by one.
