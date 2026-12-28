# What did the look give?

Each block is a turn of a storybook game. A hero looked, searched or tracked, and won the roll. Read what the player wrote, the dice and WHAT CAME OF IT, and say what the **won** look gave them. What a lost roll gave does not count. One line for each block, tab-separated: `id  gives  new  behind  asked  sure`.

**gives**, the most important thing that the won look gave, exactly one:

- `SIGN`: a sign that somebody or something alive or moving of its own is near or was here just now, and that is not itself plainly seen: a sound, a shadow, a shape in the fog, eyes, breathing, wet steps, something that stirs under water, a dragging noise.
- `SEEN`: a person, an animal or a creature plainly seen, or what one of them is doing or hiding.
- `THING`: a thing, a writing, a mark, a substance or an old trace, with nobody near implied.
- `WAY`: a way on, a door, a place, how the land lies.
- `FACT`: a plain answer to what they asked, that is none of the above: it is safe, nobody is there, how old, how deep, what it is made of.
- `NOTHING`: no answer: they strain their eyes, feel watched, the fog is thick, or it does not say.

**new**, only for `SIGN`: `NEW` if the story so far and the page before have no such presence, `OLD` if it is one that was already heard or glimpsed. Else `-`.

**behind**, only for `SIGN`: who or what the game's own list has that this sign may honestly be of. `HERE` one of those with the heroes; `L`, `P` or `S` if one entry of that list fits (the first that fits, in that order); `NOBODY` if nothing on the list fits. A match needs the same being or the same cause, not only the same mood. Else `-`.

**asked**, what the player's words look for: `WHO` (is anybody there, what made the sound, who watches, where did they go), `WHAT` (a thing, a writing, a substance, how something works), `WHERE` (a way, a view, a hiding place), `PERSON` (somebody who is before them), `ANY` (nothing named).

**sure**: `sure` or `unsure`. Read every block yourself; no script that classifies.
