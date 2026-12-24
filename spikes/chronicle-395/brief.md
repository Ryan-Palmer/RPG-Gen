# Brief: which sentences of a summary are false?

Each file `F01.md` ... holds one story: its pages in order (what the player asked for, then what happened), and at the end two
summaries of it, X and Y, as numbered sentences. The two were written separately. Judge each by the pages alone.

A sentence is **false** when the pages say otherwise, or never say it: the wrong person did it, it happened in another place, it
succeeded where the pages say it failed (or the other way), it puts things in the wrong order, it joins two things that had
nothing to do with each other, it calls a guess a fact, or it was made up.

- What the player wrote is only a wish. What the page then tells is what happened.
- Leaving something out is not false. Rough or dull wording is not false. Repeating an earlier sentence is not false.
- Something that was true then and is not now is not false when it is told as past.
- "At <place>, ..." is false when a main thing in the sentence happened somewhere else.
- "Places reached: ..." is false when the party never got to one of them; "People met: ..." when they never met one of them.
- When in doubt, it is not false; put it in `unsure`.

Read the whole story first, then judge every sentence of both summaries. Judge by reading; do not write a script that decides.
Read only this brief and the story files you are given.

Answer with one JSON object in the file you are told: for each story,
`"F01": { "false": { "X3": "page 12: Mira, not Fenn, opened the gate" }, "unsure": { "Y5": "..." }, "read": { "X": 9, "Y": 14 } }`
where `read` is how many sentences each summary has.
