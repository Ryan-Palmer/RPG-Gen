# People who are asked: the reading sheet

Committed before any reader saw a row. Each row is one page of a storybook game: `people` (those the words may be put to), `before` (the page before), `typed` (the player's line), `held` (what the game held then, each with its number: it may have shown the storyteller some of it) and `page` (what the player then read). Judge by reading; no script chooses a label.

1. `asks`: true if the line puts a real question to one of `people`, or presses them to tell something: they are to give knowledge. An order, a trade, a greeting, a plea, or a question that only the player's own heroes answer is false. If false, leave the other answers empty.
2. `holds`: the numbers of those held things that answer the question, or a good part of it, and that this person could know. What is true of the person themself (`self`, `wants`) counts when the question is about them. `[]` if nothing held answers it.
3. `page`, what the player got for this question:
   - `TOLD`: a plain answer to it, by the person or the telling, whether or not it is one of the held things.
   - `PART`: a true piece of an answer, and plainly less than was asked.
   - `UNKNOWN`: the person makes plain that they do not know.
   - `REFUSED`: the person makes plain that they will not say.
   - `EVADED`: no answer, and the player is not told that there is none to get: babble, a riddle, a gesture, a faint, silence, fright, talk of something else, an interruption.
   - `LEFT`: the page does not take up the question at all.
4. `gave`: true if the page tells one of the things in `holds`.
5. `cheated`: true if a player who asked this would feel put off without cause.

`{"id":"p001","asks":true,"holds":[2],"page":"EVADED","gave":false,"cheated":true}`
