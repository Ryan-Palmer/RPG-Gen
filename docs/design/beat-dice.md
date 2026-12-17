# Beat follows the dice (#210)

A round page's beat or narration sometimes tells an attack the dice never rolled. Counts, causes and the plan are
in issue #210. Ryan approved the fix on 17 Dec.

## Design

1. On a round page the Resolver writes one line per turn: `Turns: [{ Turn; Line }]`. `Turn` is an enum of the turn
   ids code names (`Schema.roundResolution`), and the list holds exactly one item per turn. Code joins the lines
   into the beat, in its own turn order (`RoundTurns.beat`). Turns with no line and dropped lines are counted
   (`turnmissing`, `turnextra`).
2. Code states each turn's act in the request (`Prompts.roundTurns`): the turn id, who, their orders, their dice. A
   turn whose dice struck nothing ends with "<name> lands no blow". A refused order reads
   "<name> lands no blow (<reason>)".
   - Not "makes no attack": the frozen metric reads "attack" after a name as a blow, and Gemma repeats the words
     it is given.
3. The Narrator gets the round's dice as plain facts with no numbers, misses included, in turn order
   (`Prompts.roundDice`).

Turns come from Core: `RoundOutcome.Turns` records each combatant's rolls, because a spell's saving throw names its
target, not the caster. Initiative is shown apart. Dice after every turn (opportunity attacks as the party leaves,
morale saves) form one more turn, `round-end`. A turn that only lost its turn, by someone dead or gone after the
round, is not told. Exploration requests are unchanged: `compass` replays.

## Pass marks (written before any run)

Runs: head and new `run combat --seeds 3`, twice each, interleaved, in eval mode. All rates are pooled over both runs
of a side, as the scorecard's rate over `UnarmedTurnPages` (eligible round pages).

| Mark | Pass |
|---|---|
| `AttackWithoutDiceBeat` | new rate ≤ ½ head's |
| `AttackWithoutDice` (narration) | new rate ≤ ½ head's |
| No attack on a refused turn | read by hand: on every new round page with a refused turn that struck nothing, neither the beat nor the narration tells that combatant striking. 0 allowed. |
| `TurnFailures` | 0 on new |
| `OpRejectionFirst` | new pooled ≤ head pooled + max(head's spread between its two runs, 2 points) |

**The hand read decides** (coordinator, 17 Dec, before any run). The approved mark was the hand count, and the
refused-turn wording was chosen with the metric in mind, so the metric alone cannot judge it. For each arm, read by
hand:
- every page the metric flags (beat or narration);
- every refused turn, and whether its page tells an attack anyway, in any words;
- 10 random eligible pages that the metric did not flag (seeded pick, the same rule for both arms).

The first two marks pass when the real hand count of attacks without dice on eligible pages, beat and narration
counted per page, is at most half of head's. The metric is shown beside it.

If head has fewer than 4 hits on a metric, that mark cannot be read. It is reported as inconclusive, not as a pass.
`turnmissing` and `turnextra` are reported for information only.
