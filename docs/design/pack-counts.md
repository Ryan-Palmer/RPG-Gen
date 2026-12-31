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

## Read again as a player with a pack (31 December)

A second reader tried 115 lines on a full and on an empty pack, and every saved turn of our runs that names such a thing (`spikes/pack-counts-read/saved.fsx`: 3,409 lines of 85,024 turns, no model). Mended, worst first, each with a test seen to fail:

1. **The next book filled every pack again.** What has gone is now carried (`Sequel`), and a torch that burnt as the last book ended is out.
2. **An empty pack forbade what was no pack's**, and a full one paid for it: a torch on the wall or lying here, one just found, bought or made, a candle at an altar, the oil of a barrel or out of a lamp, "the oil the smith gave him", writing on "the parchment".
3. **With no torch left the whole line was refused.** "We light a torch and start down the stair" is now played, and so is "we eat our rations and sleep". The Resolver and the storyteller get one line, only then: "NONE LEFT: the party's torches are used up, so none is lit, and if the place is dark they go on in the dark. The page says so once." (`Packs.lacking`, `OutcomePrompts.noneLeft`), in a fight too. A line that only lights a torch, or that needs the flame ("and throws it at the wolf"), is still refused. No model has read the new line yet.
4. **One ball cost the whole bag**: "rolls a ball bearing down the stair" and "drops three ball bearings" now cost nothing. Nor do caltrops that go back in the pack or into a hand, and oil thrown only "if the wolf comes near".
5. **A second pack in a bag, or lying here, was not seen** when the hero's own was empty.
6. **An oil lamp counted as a flask of oil** beside the pack, so that no oil ever left it.

Right as it was, each run: a second pack bought (in one stack or beside the first), a companion's own pack, a pack lent and given back. Read only, for the count is folded from the pages: a page torn out, an old story.

## What this does not do

- "Takes a torch from his pack and lights it" and "pulls out a flask of oil and throws it" take nothing: the thing stands before another verb.
- With two like packs in one stack and more than one pack's worth used, giving one away takes a full one.
- An emptied pack sells for the price of a full one, and one bought back is still empty at the full price. A shop that filled it would have to do so at the sale: Ryan's call.
- With the pack empty, "throws the oil he found" and "lights a torch beside the pillar" are neither counted nor refused.

- "Throws the wolf his ration" takes none: only the thing right behind the verb is read.
- "We keep fighting" repeats an order without naming the oil, so it takes none.
- A line that does something and sets out over a road of days is told as the journey, and a torch lit in it costs nothing.
- An answer of the Resolver's that makes "a flask of oil" as a thing of its own does not take it out of the pack.
- Things in a pack still cannot be sold or handed over one by one.
