# What to do

`lines.txt` holds lines that players typed in a storybook played as D&D, one a line: an id, a tab, the words. They are shuffled and come from many
stories; the heroes are always two. Say for each line whether the heroes, as the words have it, **go to another place or go further on**:

- `party`: both heroes set off, go in, go down, go back, follow, flee or go on to somewhere else ("they head for the market", "she leads the way
  down and he follows").
- `one`: only one of them goes somewhere else, and the other stays, or the words do not say that the other comes.
- `no`: nobody goes to another place. A step nearer to something or somebody in the same place, taking cover, circling a foe, reaching, looking,
  or only planning or getting ready to go, is `no`.

Take the words as they stand. Judge each line alone, by reading it; do not use a script or word search to decide. If you hesitate, take the first
reading that a careful reader would have.

Write one line for each id: the id, a space, and `party`, `one` or `no`. Nothing else in the file.
