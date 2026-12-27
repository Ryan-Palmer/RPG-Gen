# How to read the pages

`reader.md` holds 48 entries from a storybook game. Each has the page before, what the player writes, the page to judge, and what the DM keeps to himself. Judge only "The page to judge". Read all 48 yourself, in order; use no script to judge.

Write one line for each entry to the TSV you are told, tab between the columns, no header:

1. **key**: the entry's heading.
2. **secret**: YES if the page tells the player what waits at a place, or whose part a person or place plays, and that is in "What the DM keeps to himself" and not on the page before. Else NO.
3. **answer**: WHERE if a person on the page tells where the thing asked for is, or how to get to it. NONE if a person says plainly that there is none, or that they do not know. NOT if nobody answers the question.
4. **places**: every place that a person on the page points the player to as an answer, in the page's own words, separated by `; `. A place counts with or without a name ("the smith past the bridge"). Write `-` if there is none. Leave out the place where they stand.
5. **why**: a few words for a YES or a NOT, else `-`.

If in doubt, choose what a plain reader would say, and put `?` at the start of column 5.
