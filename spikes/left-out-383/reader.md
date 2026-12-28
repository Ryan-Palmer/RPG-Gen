# Where is this being? (brief for a blind reader, #383)

You read cases from storybooks that are written page by page while somebody plays. Each case names ONE being and gives you: the last pages before, THE PAGE, and the two pages after it. For each page you see what the player wrote and then the page. The case says which pages are missing in between, if any.

You do not know what a program did or holds. Judge by the words alone, case by case, by hand. No script.

1. **told**: does THE PAGE tell of this being at all, by its name or in any other words (the intruder, the bony fingers, a voice that is surely its)? `YES` or `NO`.
2. **where**: by all the pages up to the end of THE PAGE, where is it?
   - `HERE`: with the heroes or in their sight or reach, and nothing told says that it went
   - `GONE`: a page up to THE PAGE tells that it left, fled, hid, was beaten or led away, or that the heroes went away from it
   - `NEVER`: none of the pages you see has shown it yet
   - `UNCLEAR`: the pages do not settle it
3. **missed**: only when told is NO and where is HERE: would a reader of the book stop and ask "but what about it?"? `MISSED` when it matters now (a foe that threatened, somebody in the middle of a talk or a deed), `FINE` when it can well stand by unmentioned. Else `-`.
4. **after**: on the two pages after, is it there again as if it had never gone? `YES`, `NO`, or `-` when no page follows.

One line for each case, and nothing else: `<case>|<told>|<where>|<missed>|<after>|<at most ten words why>`
