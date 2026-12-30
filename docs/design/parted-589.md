# The page and the log disagree on where the party is (#589)

30 December. No model. Read from the 18 stories of `play-29` and the readers' finds
(`origin/claude/rehearsal`, `rehearsal-bugs.md` faults 1, 2, 4 and 11). Scripts in
`spikes/parted-589/`. Nothing in the game is changed.

## What typed going (#288) already mends

By code: the press now fires on `compass-36` 5 p20 (ten pages followed it on a jetty while the log
stayed in the woods), `greyhollow-long` 1 p5 and `compass-36` 1 p9. Not replayed with the model.
Not mended: `bell-36` 3 p13, 6 p3, 7 p3 and `compass-36` 1 p10 ("Silas's hut": where Silas is, by no
place's name).

## Causes of the rest

- **The Resolver does not ask for the move.** In the 18 stories it asked for 82 moves of the party and
  7 of a person, and Core refused 1. So Core is not what drops them.
- **A person who goes off** (a boat rows away, guards take a man) is almost never moved: 7 moves of a
  person in 18 stories.
- **The page puts one hero ahead** while the party is one (fault 2). The narrator's, not the log's.

## Tried before: do not try again as it was

- A closed question on the finished page, "are the heroes at X?": `page-place.md` section 8, harm 5 of
  354, put right 5 of 37. That is the "ask about a page that ends elsewhere" idea.
- A model question on typed words before the page: `where-the-line-goes.md` section 12, not landed.
- A prompt rule that the beat ends where the move says: parked on paper, `on-the-way-cause.md`.

## One change that is ready, and needs a yes

Typed going presses only where a way was told (#288). Without that condition (any place that the
button takes them to; `spikes/parted-589/wide.fsx`, runs of 24 to 29 December):

- on 28 lines the answer had made the same move by itself;
- on 17 turns the log stayed. Their 9 different lines, read by me, are all goings;
- on 2 the party went elsewhere.

It reverses part of #435 (typed words are rolled for, only the button is sure): five Engine tests
state that and fail with it. It also gives a word rule more to decide. It adds nothing to the
rehearsal's three pages above.
