# #316: the attitude word as a look

## Baseline (no model, 22 Dec)

`dotnet fsi spikes/attitude-316/count.fsx <evals/runs>`: 38,513 distinct prose pages, each folded with the real Core.
"Look" is the word used of a face, eyes, voice or bearing (the pattern is in `count.fsx`).

| Attitude | Look, with such a person present | Look, with none | Any use, with / with none |
|---|---|---|---|
| Indifferent | 105/6376 = 1.65% | 116/32137 = 0.36% | 4.55% / 1.74% |
| Friendly | 1/1705 = 0.06% | 11/36808 = 0.03% | 0.23% / 0.11% |
| Hostile | 14/11545 = 0.12% | 30/26968 = 0.11% | 0.34% / 0.29% |

- Only Indifferent leaks. Friendly and Hostile stay as they are.
- Per run (63 runs of 40 such pages or more): median 1.0%, 90th 4.2%, highest 6.5%.
- Sequel openings (`20261222-142622-223-gate`): 4 of 11 with such a person, 0 of 7 without. The count finds the four of the ticket.
- The Resolver also writes the word into the beat (2.42% of such pages). Its narrations then use it as a look
  29/154 = 18.8%, against 76/6222 = 1.22%. So 76 of the 105 came from the storyteller's own request.
- "is already <attitude>" rejections in saved pages: 0. "X is now Indifferent toward the party" (a fact line): 0 of 49.

## Choice

Leave the word out, in the storyteller's request only.

- Out, not explained: any phrase for it is a new thing to copy. Friendly and Hostile are still said, so no word means neither.
- "Does not know the party yet" (the ticket) is wrong for a foe who yielded and for a companion who parted.
- Storyteller only: the Interpreter and Resolver keep the word, because they set attitudes by it. Their prompts do not change.
- Not changed: the Resolver's beat. It can still carry the word.

## Run

`replay.fsx`: the storyteller's request rebuilt from saved pages, sent once with today's slice (head) and once with the new
one (new). Same pages, same facts, same beat. Gemma, eval mode, two calls at a time.

- Openings: the 11 gate openings with an Indifferent person, 5 times each (55 per arm).
- Pages: 80 saved turn pages, not fight rounds, that used the word as a look with such a person present, a fixed shuffle.
  They are picked on the outcome, so only head against new means anything, not either against the baseline.

The cases are frozen before the run (`replay.fsx cases`, no model): `20261222-190517-316-cases/cases.jsonl`,
SHA-256 `1c84af768e3941f38fe1e038213c8f573fa57451c0203b6369e2f0c87c4e3985`. 1 of the 91 requests is the same in both
arms (the Indifferent person is not one the players see). Each arm is its own command from a frozen copy of the build.

## Marks (committed before the run)

1. The run counts only if head shows the look on 8 or more of its 135 pages.
2. **Pass**: new shows the look on at most half as many pages as head, over all 135.
3. **Behaviour**: a reader who does not know the arm reads 30 pairs and marks each page where an Indifferent person acts as
   an ally or attacks or threatens. New may have at most 3 more such pages than head.
4. Reported, no mark: any use of the word; openings and pages apart; pages with and without the word in the beat;
   "impassive", "aloof", "detached", "uninterested" as a look, per arm.

A failed mark is recorded here and not moved.

## Result (23 Dec): mark 2 failed

Head `20261223-094735-316-head`, new `20261223-094744-316-new` (eval mode, 135 pages each, from the frozen build and cases).

| Look on | head | new |
|---|---|---|
| all | 26/135 | 19/135 |
| openings | 5/55 | 0/55 |
| pages, the beat has the word | 12/25 | 13/25 |
| pages, the beat has not | 9/55 | 6/55 |

1. Counts: head has 26 (8 needed).
2. **Failed**: 19 is more than half of 26 (13 or fewer needed).
3. Passed: the reader, not told the arms, marked 4 pairs' pages as ally or attack in head and 4 in new.
4. Reported: any use of the word 38 to 23. No "impassive", "aloof", "detached" or "uninterested" as a look in either arm.

Where the beat carries the word, the storyteller copies it whatever its own request says. Nothing is recorded or merged.
The cassettes are not recorded again.

## Round two, the last (marks committed before any run)

Change: the Resolver's slice leaves Indifferent unsaid too, by the same code as the storyteller's. The Interpreter, the
side questions, the arc and the notebook keep the word.

Look test (`turns.fsx`): the 80 frozen page cases are played again as whole turns through `Pipeline.turn`, over the saved
story so far and the saved player's words, so the Resolver's new beat reaches the storyteller. Head is f7899975's build,
new is this round's. Same seed in both arms. The 55 openings have no Resolver and their two requests are those of round
one, so round one's answers are used again (head 5, new 0).

Resolver (`resolver-labelled --repeats 3`, sets `resolver` and `confirm`): head twice, new once, in one session.

Marks:
1. The run counts only if head shows the look on 8 or more of its 135 pages.
2. **Pass**: new shows the look on 13 or fewer of 135, and on at most half as many as head.
3. **Behaviour**: as in round one, 30 blind pairs, new at most 3 more ally or attack pages than head.
4. **Resolver**, each set: items right (2 of 3) in new are at least the lower head's, less the larger of 2 and the two
   heads' difference.
5. **Attitude changes**, on their own: (a) over the items labelled `no-hostile-created`, `hostile-created` or
   `subdued:`, new is right on at least as many as the lower head, less 1; (b) rejections "is already Indifferent", over
   the labelled runs and the turns, are at most 2 more in new than in head. Reported: `SetAttitude` asked for, by value,
   per arm.

### Result (23 Dec): mark 2 failed again, stopped

Whole turns: head `20261223-123052-316-turns-head`, new `20261223-123449-316-turns-new` (80 turns each, no errors).
Openings are round one's. Builds and scripts: `20261223-120400-316-r2`.

| | head | new |
|---|---|---|
| Look, openings | 5/55 | 0/55 |
| Look, pages | 3/80 | 6/80 |
| Look, all | 8/135 | 6/135 |
| Any use, pages | 8 | 13 |
| Beats with the word | 4 | 8 |

1. Counts: head has 8 (8 needed).
2. **Failed**: 6 is under 13 but more than half of 8.
3. to 5. Not scored: the look mark had failed, so the blind reading was not made and the Resolver runs were stopped
   (the coordinator's instruction). No `SetAttitude` was asked for and nothing was rejected as "already Indifferent", in
   either arm.

What it shows: played again as whole turns, head itself rarely writes the look on the pages picked for having it (3 of
80). The new arm's beats still hold the word (8), though no request names the attitude: most are about a crowd, officers
or a boatman, so it is the model's own vocabulary as well as the request. The openings are the one clear gain (5 to 0).
