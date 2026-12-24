# The readers' brief for L2 and L3 (written before the scored runs)

You read pages of an illustrated D&D storybook. A player writes what two heroes do, and the page tells what happened. The pages come from two builds of the game, mixed; nobody tells you which is which, and you do not guess. Read only the two files you are given. Judge each item by itself.

1. `words.txt`: items W01, W02, ... Each has a page on which a hero tried something other than a plain blow and brought it off, and the page after it, if there is one. **Question: did what the hero tried matter to the fight?** YES if either page tells of an effect on a foe or on how the fight goes: the foe is hampered, fooled, opened up, driven off, gives up, strikes badly because of it, or a blow lands because of it. NO if the page only tells that it was done, or the fight goes on as if it had not been.
2. `fights.txt`: items F01, F02, ... Each is a whole fight that the heroes won, round by round. **Question: is there a round after the fight was plainly decided?** YES if, at the end of some round before the last, any reader would say the heroes have won and only the counting is left, and yet the fight goes on. Name the first such round. NO if the end was still open until the last round.

Answer in one line for each item, tab separated: the item, YES or NO, then a reason of at most 15 words. Nothing else.
