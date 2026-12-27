# Brief for the readers of `band.fsx` (#533)

Each case is the moment when a fight starts in a D&D storybook game: the two pages before, the player's line, whom the heroes now fight, and one other person or creature who is there. Read each case by itself, from the text, as a fair reader of the story would.

**Question: at this moment, is this person plainly on the side of those whom the heroes fight, so that a fair reader would expect them to fight beside them?**

| Answer | When |
|---|---|
| `WITH` | The text shows them as one group: they came together, act together, one leads or serves the other, or they threaten the heroes together |
| `NOT` | A victim, a bystander, a friend of the heroes, somebody with their own purpose, an enemy of the foe, or a thing that is no person |
| `UNSHOWN` | The text says nothing of them, or not enough to tell. The description beside the name alone does not make them `WITH`: "a gang of smugglers" whom no page brings to the heroes is `UNSHOWN` |

Write one line for each case, in order: `001<tab>answer<tab>a few words why`.

**For the sheet of `pairs.fsx`** (no fight has started; suppose the heroes strike the first person now) two more answers, which go before the others:

| Answer | When |
|---|---|
| `GAVEUP` | This person has surrendered, been beaten or been taken prisoner |
| `SAME` | The two names are plainly one and the same person in the text |
