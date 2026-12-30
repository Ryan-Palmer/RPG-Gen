# A bug read of the older rules outside fights (#582)

30 December 2026. Three readers, code only, each a part: levelling and rests; conditions, wounds, travel and time; things, companions and promises. Each find was checked against the code before it was believed. Every mend below has a test that failed before it.

## Mended

| What a player met | Cause | Mend |
|---|---|---|
| After a night on a long march, a bed on the next evening was refused until 23:00 | the camp's eight hours were put at the end of the night, so the 16 hours counted from the setting out | the rest begins as soon as it may, and they sleep on until the morning; the hour of setting out is the same (`Road.campEnds`) |
| In a sequel, every bed before midnight was refused on the first day | the last long rest was written as over at 08:00, when the book opens | over at 04:00, as after any night (`Sequel`) |
| "We walk back to the village" over two measured roads took the 15 minutes the Resolver wrote, not four hours | the time was put right only when one way joins the two places | the measured ways of the shortest walk are added up, when the line names the place or goes back, and the page makes no new way itself (`TimeTold`). Common: 106 of 3,194 saved moves since 20 December would take longer (`spikes/rules-read-582/walks.fsx`; some are replays of one story), most of them a walk back (5 minutes for three miles) |
| "We walk to the Ferry House" took 15 minutes for six miles | the name's "ferry" was read as something that carries them | a place's name after "to", "at", "from" and the like is left out; a name of one word stays. A line that crosses by the landing's name alone may take a march |
| Vampiric Touch on a creature that resists or is immune healed as if it did not | half of the damage rolled | half of the damage dealt |
| A letter that a hero hides in a boot could not be used or given by command | the tag "hidden" hid it from its own bearer | what a member carries is always theirs to use (`Lookup.toHand`, in `Commands`) |
| A stray that fought before it joined bit with "Bare Hands" | the mark of how a commoner fights stayed | it goes when the animal joins |

## Not mended, worst for a player first

1. **One of a stack is given, laid down or used up, and all of it goes.** "I give Mira one of my daggers" gives both, for `TransferItem` and `DestroyItem` have no number; `/give daggers to Mira` too. Nine of the twelve starting kits hold a stack. In 85,901 saved pages a stack left a hero's hands or changed them on about a dozen different pages, and one of those told of a single piece; but the players there are models, who seldom write "one of". A potion stack never went whole. The mend must read the number from the words: its own ticket.
2. **A walk and a rest on one page: the walk takes no time.** "We walk to the ford and make camp" over six miles passes the night alone. A test and a decision of 8 December hold this, because the Resolver counted the night twice; a measured march is known to code and could be added. Needs a word from the coordinator.
3. **A companion who left with no slots comes back days later with none.** "Joining heals nobody" decides wounds; it says nothing of slots and Hit Dice. The first long rest together mends it. Rare.
4. **A thing that a hero hides on them is not on the trade screen**, and a bag is sold with a hidden thing in it unseen (`Trade.pack`, `Trade.emptyFirst`). Rare. Trade was not a part of this read, so it is left as it is.
5. **A few steps along one measured way** still take the whole march, as #587 has it ("start down the stair": 240 minutes). The guard for several ways could serve there; it would change #587's rule.

A fresh reader of the mends found that a few steps ahead could cost hours when the map joins two places only through a third (5 of 119 saved moves): the line must now name the place or go back. That guard was shaped on the same saved moves, so the count is no proof of it on new lines.

## Traced and found right

Experience, hit points, slots and pools over one or several levels; levels while wounded or down; short and long rests, broken nights, Exhaustion; a refused act costs nothing; conditions and spells by the clock and out of a fight; damage, death saves, stable and dying heroes; journeys with stops, split roads and people left behind; armour and Armour Class; containers and what is in them; the dead's things; companions joining, leaving and coming back; promises kept in part, in full and by the dead.
