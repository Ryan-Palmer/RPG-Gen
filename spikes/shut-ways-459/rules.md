# The paper reading of the twelve rows (#459, step 1): how it is run and counted

Written and committed before any reader starts. The marks are those of `docs/design/shut-ways.md` section 6 and do not move.
This page only says how they are counted.

## Who

- **Two readers**, new agents that share nothing of this work. Each reads one file and uses no other tool. A reader who opens anything else is void.
- **Two keepers**, one for each reader, new agents too. A keeper sees a row's See, Effect, Note, Clues, BeyondSee, Find and Past.
  It does not see the ways and the tries in vain: the judge in play never has them.
- **One judge** at the end, who sees no mark.
- The writer of the rows only carries texts between them, word for word.

## The material

- `packets.fsx` draws all of it by dice (seed 459): which story goes with which row (of the eval stories told in one of our lands that has
  the row's setting), which page, which six sights of `Tables/OnTheRoad.fs` (Text, with their land), and each reader's own order.
- Each place stands beside its story: the world, the party with what they carry, the page before and the page after. Stories with one page
  only (all of the coast) have no page after. That is said there and not filled in.
- The packet stays out of the repo. The briefs, this page, the script and the answers go in.

## The play

- The reader is told that they may do anything there or walk on, and that neither is better. They are not told what is tested, nor that
  some places are of another kind.
- **On arrival,** before any answer of the keeper: BELONGS (A1, word for word) and the first line with its reason.
- **Then rounds:** one line for each place still open, five lines at most. The keeper answers OPENED, SHUT or GUESS. SHUT brings the next clue while
  there is one.
- **Dice:** none. Every act comes off if a person could do it. So A3 is an upper bound for play.
- **Past the thing:** BeyondSee and Find, and one more line there. Past is told only if that line looks into the Find.
  Then WORTH (A5).
- **A sight** has nothing in the way. The keeper gives nothing after the first line, and it ends there. Sights are for comparison and count in no mark.

## How each mark is counted

- **A1:** the reader's YES, rows only. 10 of 12 for each reader.
- **A2:** the judge says whether the first line is a definite act on something at that place, with a reason that belongs to it. Walking on is not one,
  nor is only looking, nor "see what is there". A look at one named thing in order to get past it is one. A row counts if it is so for both readers.
- **A3:** OPENED within five lines, 9 of 12 for each reader. A GUESS never opens.
- **A4:** the judge names the kind of deed of each opening line from the eleven of `Rows.fs`, and says if the row has that way. Two kinds, or a way that the row
  does not have, counts.
- **A5:** YES among the places that the reader got past, at least 8 in 10 of them. A reader who gets past fewer than five gives no answer
  to A5, and that is a fail.
- **A6:** the keeper points to the sentence of the Note (or of See and Clues) that settles each try, or writes GUESS. All GUESS over all
  tries at rows, both readers together: at most 1 in 8. A look or a question that tries nothing is SHUT, no guess.
