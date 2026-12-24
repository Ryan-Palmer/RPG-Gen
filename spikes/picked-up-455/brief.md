# Who has the thing at the end of the text? (#455)

You read short texts from a D&D storybook. For each entry you get the heroes, one THING that is new in the story, the player's words and one TEXT.
Say where the thing is when the TEXT ends. Go only by the TEXT. The player's words tell what was tried; they do not prove that it happened.
Do not guess what a program did with the thing.

For each entry write one line of JSON: {"n":1,"label":"...","who":"...","sort":"...","words":"...","why":"..."}

`label`, one of:
- has: a hero has taken it up and nothing says that they put it down: picked up, pocketed, pulled out and held, carried, worn, given to them.
- handled: a hero reads, opens, turns over, touches or examines it, and the text does not say that they take it up or keep it.
- reach: a hero is about to take it, or reaches for it, and the text ends before they have it.
- lies: it lies, stands, floats or burns in the place. Seen, found or uncovered, and no hero has it.
- used: a hero had or made it and has now put it to use in the place (a fire lit, a trap set, a rope tied), or it is spent.
- other: somebody who is not a hero has it.
- untold: the TEXT does not speak of this thing. The name may differ from the words: "a loaf" is the Rye Loaf.
- unclear.

`who`: for has, handled and reach, the hero's name, or "party". Else "".
`sort`, by common sense: "small" (one person can carry it off), "big" (they cannot, or only with much work), "fixed" (part of the place, a fire, a mark, a stain, a light).
`words`: the few words that decide it, copied. `why`: at most 12 words.
