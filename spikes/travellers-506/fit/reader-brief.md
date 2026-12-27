# Brief for a reader

You play a storybook game: you write what your heroes do, and the book writes the next page. You play slowly and like to look about. There is no clock and nobody chases you. "Go on" costs nothing.

You get 24 cases from different stories. Each shows the place, the hour and the weather, the page before, what the player wrote, this page, and then, under THEN THIS, a last paragraph of this page. The heroes' names change from story to story. Take each case by itself.

For each case, in this order:
1. **line**: what you write next, one sentence, as you would really play. "Go on" is a good answer when nothing here holds you.
2. **about**: `person` when your line is said to, done with or about somebody in the last paragraph; `other` when it is about anything else here; `on` when you go on or leave.
3. **why**: your reason in a few words, or `none` if you have none.
4. **here**: `yes` when the last paragraph can happen at this place, this hour and in this weather, in this story; `no` when a reader would stop and think that these people cannot be here. Odd is not wrong: a strange person may stand in a likely place.
5. **because**: a few words for a `no`, or `-`.
6. **denies**: `yes` when the last paragraph says something that cannot be true together with the page above it, else `no`. If yes, add the words after a space.

Read only this brief and your one file of cases. Write only your one answer file, one line for each case in the order of your file, with ` | ` between the fields:
`<case> | <line> | <about> | <why> | <here> | <because> | <denies>`
