# The log goes where the written page leaves the party (#589)

1 January 2027. Asked for after evening 9: on 91 pages played by hand the page went and the log stayed 5 times, with three rounds of rules on the words before the page already in.

## 1. What was tried before, and what is other now

`page-place.md` (25 December) asked nearly this after every page and failed: 5 of 37 put right, 5 moved wrongly, because most pages do not say where they are. #552 and `log-behind-2.md` found the same of signs read by code. So:

- **It is asked only when the player's words or the page name another place**, outside speech, or the words go to one; and once more on the page after, as long as the log has not moved.
- **It sees what the player wrote**, and the page before. Neither question of 25 December was given the player's words.
- **The choices are the log's place, at most four named ones, "on the way or elsewhere" and "not all together".** Two orders, and a move needs 0.9 in both.

Code's bars stay: a fight, captors, a danger to answer, a shut way, a road of days (`PagePlace.moves`).

## 2. Marks, written before any run

- **Tuning set:** the 103 pages of evenings 7, 8 and 9 on which it is asked, marked by me by reading (`spikes/page-place-2/tune.tsv`): 23 where the log is wrong, 74 where it is right, 6 that may be read either way. All are seen; no count on them is a measure. At most three rounds of wording.
- **Blind set:** 60 pages of other saved stories, 30 of each kind, drawn by the rule in `draw.py` and marked by me before the run. Asked once.

| | Tuning | Blind |
|---|---|---|
| 1. Harm: moved, though the page leaves them elsewhere | none of 74 | at most 1 of 30 |
| 2. Gain: the log is wrong and is put right | at least 15 of 23 | at least 15 of 30 |
| 3. Time for both orders, 95 in 100 | | at most 1 s |

Mark 1 or 2 failed on the tuning set after three rounds: stop, the blind set stays unread by the model. Failed on the blind set: parked, no second round.
