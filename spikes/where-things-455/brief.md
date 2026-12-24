# Where is the thing when the page ends? (#455, #450)

You read pages of a D&D storybook. Each entry has the heroes, one THING, the PLAYER's line, the PLAN of what happened and the PAGE as told.
Go only by the text. Do not guess what a program did with the thing.

For each entry write one line of JSON: {"n":1,"asked":"...","plan":"...","page":"...","words":"..."}

`asked`: what the PLAYER's line has a hero do with this THING:
- "take": pick it up, take it, carry it off, keep it.
- "down": put it down, leave it, hide it, drop it, let go of it, throw it away, or fix it in a place, and not keep hold of it.
- "use": anything else with it (hold it up, read it, strike with it, throw one end of it, tie it on, drag it, open it).
- "person": give, sell or throw it to a person.
- "none": the line only mentions it.

`plan` and `page`, each judged by its own text alone, where the THING is at the end:
- "hero": a hero has it on them or in their hands, plainly said.
- "place": it lies, floats, stands or hangs in the place, or is gone from sight there.
- "person": somebody who is not a hero has it.
- "spent": used up, eaten, burnt, broken.
- "untold": that text does not say.

`words`: the few words that decide it, copied, at most 12.
