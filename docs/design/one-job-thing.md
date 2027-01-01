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

## What came of it

**First count** (81,094 pages, 254 answers with an open job's thing): one mark missed. On page 43 of evening 10 a hero took a job's thing with a won roll, and on the page somebody stopped them: the rule gave it all the same. Narrowed once: the player's line counts only where the page tells of nobody who stops the hero.

Rule 3 as written changed no saved page that the others do not, so it went. What is left of it: beside a thing that is taken, a wrong id that the answer hands a hero falls away.

**Second narrowing**, after a review of the code. The stop words alone kept page 43 out, and they were made from that page. So the player's line now counts only where the answer itself moves something too: a far-away thing that nobody names, or a new one under the thing's main word. That alone keeps 43 out; the stop words stay as a second guard. A part is told by clauses: where one clause names the thing and no part or promise, the answer stands ("passes Pell the stamp and promises to be back"). Coin that the line may take back is for the question, and so is coin that somebody else pays.

**Last count.** Eight different pages change (two of them stand in two rows), and each was read. The count holds the saved answer beside what the rules make of it, so it also has pages that `recorded` put right before today:

| | Pages |
|---|---|
| A part or a promise: the thing stays | 1 (evening 10, 69) |
| Taken, in the answer that was kept | 5 (evening 10, 73, and four of 25 December) |
| Taken, in a first answer that was repaired | 3 |
| Coin that the line plainly pays | 1 (evening 10, 69) |
| A different thing taken for the job's | 0 |
| An honest gift lost | 0 |
| A hero charged for coin that the line does not pay | 0 |

The replays are in the last section. The rules were written beside these same pages, so this count shows that they do no harm there. It does not show how many other wordings they miss.

Found by reading the count, not by the tests: on page 73 the second thing was still made, for the main word of the thing's name was lost at "round". The job's own words are used too now.

**Coin.** `oneSided` sees page 69 now, for the thing no longer goes to the taker. A hero who has not got the sum that the line pays is written down as the payer all the same, and the rules refuse both sides.

Page 73's shape is also a test as a whole turn, with the game's own rules on what may leave somebody's hands.

**Where it is.** Not one place, as was asked: three calls under one statement. `JobEnd.partly` runs as the answer comes in (before anything reads the coin), `JobEnd.recorded` with the other job rules, and the coin at the coin question.

**Earlier rules.** `recorded` is rule 2 now (no function is called `oneThing`). `unmade` and `itself` stay: they work where nobody takes the thing. `withCopies` is only for stories saved before batch 33.

**Left out.** Evening 10, page 75, by itself: a wrong id where neither a roll nor the page says that the hero has the thing. With 73 right, it does not come to that. The cause is left too: what a person carries is shown to the storyteller without its id. To show it changes the prompt, so it needs a model run and new cassettes. And a thing that somebody takes back from a hero, on a page where the line promises something, stays with the hero.

## The replays

Four saved mechanics runs, played again through the last build with their saved answers (no model): right then, wrong now **0** in all four. Wrong then, right now: 3 (`sheet-21`), 5, 6 and 5 (`b16-a1`, `a2`, `a3`), as before this change.

The first try of `sheet-21` on the last build gave no result: the .NET runtime stopped with an access violation (0xC0000005) near the end. The second try, same build, ran to its end. The cause is not known.
