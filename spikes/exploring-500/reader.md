# Reading task

`pages.md` has pages of a storybook written by playing D&D. Each block has the page before, what the player wrote, and the page that
answered it. Judge each block alone, as the player who wrote that line. Dice were rolled for some lines; you are not told which.

For every block write one line to your output file: the id, then three codes, separated by spaces, then ` - ` and at most 8 words why.

1. **GOT**: what the page gives for the player's line.
   G = an answer to it, or a definite new thing the player can use (a thing, a person, a place, a fact).
   V = only something vague: a mood, a shape, a sound, a sign that says nothing to act on.
   N = nothing: the page says that nothing is found, seen or learned, or does not answer the line.
2. **PLAIN**: is there something about this place that any hero standing there would see or know with no skill, and that a good DM would
   simply tell for this line (how a tower looks, what kind of room it is, whether a wall is cut or natural)? Y or N. It asks what a
   good DM could tell, not what the page told.
3. **RISK**: would failing at this line cost the heroes something or put them in danger, in this scene? Y or N. Finding nothing is no cost.

Do not guess what the results should show. Read the blocks; do not write a program that judges them.
