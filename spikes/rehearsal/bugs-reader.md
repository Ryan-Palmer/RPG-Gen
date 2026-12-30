# Find the bugs in one story

`story.md` is one whole story of a game: a computer DM writes a page for each thing that the player writes. The page (`THE PAGE`) is all the text that the player sees. `DICE`, `CHANGES IN THE LOG` and `THE LOG AFTER IT` are the game's own record; the player sees their own heroes' part of it (hit points, gold, things, place).

Read it all, page by page, and list what is **broken**. Do not judge how good the story is: not the style, the pace, repeated words, or a lost roll that finds nothing.

**Look for:**
- the page says something that the log does not hold, or the other way round: a thing taken, given or lost, a wound, a death, a place, who is there;
- something the player asked for that was lost or done otherwise, with no word why;
- somebody dead who acts or talks, somebody who is gone and is there, a thing or a person in two places or made twice;
- a page that goes against an earlier page;
- a rule that goes wrong: a hero struck, felled or stopped with no reason; an act refused for a wrong reason;
- a story that cannot go on;
- text that is plainly a slip of the machine.

**Only what a player would mind.** Leave out what nobody would notice. Before you write one down, look at the pages round it and at the log, and drop it if they explain it. Few and sure is better than many: ten at most, none is a fine answer.

Write `answers.txt` in this folder (UTF-8), one JSON line for each break, **the worst first**, with exactly these names:

{"Pages":[12,13],"Break":"one plain sentence: what is wrong","Quote":"the sentence that shows it, word for word from the page, the player's line or the log","Log":"what the log holds, or the earlier page says, in a few words","Bad":3}

`Bad`: 3 it spoils the story or takes something from the player; 2 the player stops and wonders; 1 a small slip that a player would notice.
