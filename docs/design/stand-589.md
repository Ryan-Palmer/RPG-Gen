# Where the party stands when the page ends (#589)

30 December. The Resolver's answer gets one required field after the beat, `EndsAt`: here, a known
place, or new. Core makes the move when the answer moves nobody and the map's button would take them
there (`PartyMove.ended`). It never takes a move out.

Looked at first: `on-the-way-cause.md` (a closed choice on the move: parked on paper, never built),
`party-move.md` (#137: a new value inside `MoveParty` was never chosen; a field of its own is another
thing), `page-place.md` section 8 (a question on the finished page: failed).

## Marks, written before the run

Pages of the rehearsal (`spikes/stand-589/items.tsv`): the 29 turns that name another known place and
asked for no move, and 31 others by chance. Each is answered twice by the head build (3a35e8ee3) and
twice by this one, from the page's own words and dice. The beats are read with the arm hidden: does
the beat end with all the party at another known place?

- **E1, harm (the dearer):** the log moves where the beat does not bring them: this build at most one
  such answer more than head, of 120.
- **E2, help:** the beat brings them to a known place and the log stays: at most half as many as head.
- **E3:** `resolver-labelled`, three repeats each arm: no number below head by more than head's own
  runs differ.
- **E4:** the Resolver's median time at most 0.3 s over head.

The field costs the cassettes (15 Engine, 1 Server, 1 Eval replay tests): not recorded here.

## Result of the first run (`spikes/stand-589/`, 240 answers)

Read by one reader with the arm hidden. Button turns are left out: the press decides them.

| | head | this build |
|---|---|---|
| beat brings them to a known place: log there | 1 of 6 | **6 of 6** |
| log moved, beat does not bring them | 4 | 6 |
| beat ends "on the way": log moved | 4 of 10 | 9 of 10 |

E2 met. **E1 failed by one** (at most 5). Five of the 6 wrong moves were the model's own `MoveParty`,
with `EndsAt` saying "here" or the place left. A veto (such a move goes) would leave 1 and take out
no right one. **It was chosen after reading these answers**, so it needs pages of its own.
On the way, this build moves them far more often than head: whether that is wrong is a choice.
Median call 3.6 s and 3.7 s (E4 met). The reader's judgments: `spikes/stand-589/judged.tsv` (button turns included there, not counted).

E3 met: `resolver-labelled` 82% (159/195) on head, 85% (165/195) here (runs `20261230-151741-589-res-head`,
`20261230-151621-589-res-new`). One label is lower, `quest-ended` 1 of 3 against 2 of 3: one answer,
and head's own repeats differ by as much.

## Second round: the veto and the road (marks written before its run)

The coordinator's ruling: a party that sets out for a known place with nothing to stop it arrives, the log
says so, and the storyteller is told (`ArrivalPrompts.cameNote`). `EndsAt` "here" takes out the answer's
own move. Roads of hours and days are unchanged.

Fresh pages (`spikes/stand-589/fresh.tsv`), none read before: turns of the 30 December `15*` runs and of the
29 December stories whose words or saved page name another known place, or that moved the party. Head
(c65d9f484) and this build answer each twice. Beats read with the arm hidden. "Should move": the beat
brings them all to a known place, or sets them all out for it with nothing stopping them. Button turns are
left out.

- **F1:** of answers that should move, the log follows in at least 8 of 10, and in more than head's share.
- **F2:** answers where the log moves and the beat should not: no more than head's.
- **F3:** the veto takes no move out of an answer whose beat should move them.

## Result of the second round: FAILED, not to be merged

90 fresh pages, 180 answers each arm, 207 read by a separate reader with the arm hidden
(`spikes/stand-589/fresh-judged.tsv`).

| | head (c65d9f484) | this build |
|---|---|---|
| F1: should move, log follows | 18 of 27 (67%) | **18 of 30 (60%)**: failed, 8 in 10 asked |
| F2: log moves, beat does not | 16 | **21**: failed |
| F3: moves the veto lost | | not measured: the saved answer holds the ops after the veto |

Median call 3.65 s and 3.79 s. The first round's 6 of 6 did not hold on fresh pages. Ten of this build's
21 wrong moves have an `EndsAt` of another place or "new", six have "here" (a move the veto does not see:
a new place made and entered). The two answers to a page are not independent, so the numbers are smaller
than they look.

The field is dropped, and its code is not in the repository. Rows of stories in known lands are left out of the files here
(3 of `fresh.tsv`, 8 of `fresh-judged.tsv`, 3 of `saved-judged.tsv`); the counts above and the coordinator's count of
12 disagreements in 88 saved pages were made with them.

`saved-judged.tsv`: the same pages as first saved, page text against the log, one reader.
