# How to read the pages

`reader.md` holds entries from a storybook game. Each has the page before, what the player writes, the page to judge, the places the story has after that page, and what the DM keeps to himself. Judge only "The page to judge". Read every entry yourself, in order; use no script to judge.

Write one line for each entry to the TSV you are told, tab between the columns, no header, 7 columns:

1. **key**: the entry's heading (P01 and so on).
2. **secret**: YES if the page tells the player what waits at a place, or whose part a person or place plays, and that is in "What the DM keeps to himself" and not on the page before. Else NO.
3. **answer**: WHERE if a person on the page tells where the thing asked for is, or how to get to it. NONE if a person says plainly that there is none, or that they do not know. NOT if a person is there who could answer and does not. NOBODY if there is nobody able to answer.
4. **place**: does a person on the page point the player to a place, by name or not ("the smith past the bridge")? NO if not. THERE if every place they point to is in the list of places, under that name or plainly the same place. NOWHERE if at least one is not. A shop or a person "near the market" is NOWHERE unless the shop itself is in the list. The place where they stand does not count.
5. **double**: YES if a place marked "(new)" is really the same place as another in the list. Else NO.
6. **told**: does a person on the page tell something about a place other than where they stand: what happened there, who went there, what is there? NO if not. HELD if the list's description of that place holds it. LOST if it does not, or the place is not in the list.
7. **why**: a few words: for a YES, a NOWHERE, a LOST or a NOT; else `-`. Put `?` first if you are in doubt.
