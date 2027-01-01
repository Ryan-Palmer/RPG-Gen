# There is one of a job's thing (1 January)

Evening 10, pages 69 to 75: the third evening with a job's thing in two places.

**Why.** It began on 69. A hero promised the helper a slice, and the answer gave her the whole thing. The storyteller is shown what lies here with its id, but what a person carries **by its name alone** (`Slice.npcLine`). So from then on it had no id to write. On 73 it wrote the id of another thing, far away, three times, and made a new thing. On 74 and 75 it wrote that wrong id again.

And the coin of 69: the answer had one op, the helper's +5. `CoinKept.oneSided` looks for just that, but not when the taker also gets a thing. The whole thing that she got hid it.

## The rule

Of the thing of an open job there is one. The party gets it, or somebody else does, by what the player's line and the page tell. In `Rules/JobEnd.fs`:

1. **A part or a promise does not move it** (`partly`). The line promises, or speaks of a slice, a piece or a half: an answer that gives the whole thing to somebody who did not ask for it leaves it where it is.
2. **Taken is taken** (`oneThing`). The page says that a hero has it, or the line says that a hero takes it and that hero's roll for it is won: it goes to that hero, whoever here has it. What the answer makes beside that under the thing's main word is the same thing, and is not made.
3. **A wrong id.** The answer hands a hero a thing that is somewhere else and that neither the line nor the page names, while they name the job's thing, which is here: that is the one.

Not where somebody stands in the way, where the roll is lost, or where the rules refuse it.

**The coin** (`CoinKept.isPlainlyPaid`): where the answer gives somebody coin that nobody pays, and the line itself pays that sum to them, the hero pays. No question is asked. Any other such answer is asked about as before.

## The marks, before the count

Every saved page that this build can read, no model (`spikes/one-job-thing/count.fsx`). Every different page that a rule changes is read.

| | Mark |
|---|---|
| Evening 10, page 69: the thing stays, the payer has 5 less | yes |
| Evening 10, page 73: the hero has the thing, and there is one | yes |
| A different thing taken for the job's | 0 |
| An honest gift of a job's thing that is lost | 0 |
| A hero charged for coin that the line does not pay | 0 |
| The mechanics runs: right then, wrong now | 0 |

A rule that misses a mark goes, or gets narrower once.
