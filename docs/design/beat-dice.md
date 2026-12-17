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

## Result (17 Dec): fails

Runs `20261217-124019-210-head-1`, `-210-new-1`, `20261217-125518-210-head-2`, `-210-new-2`: eval mode, side by side, interleaved. Eligible round pages: head 62, new 66. Dice are the same per
seed in both arms, so the pages pair up.

| | head | new |
|---|---|---|
| Hand count, real pages (flagged + sample) | 3 | 10 |
| Flagged pages read, real | 1 of 1 | 8 of 8 |
| Refused turns read, attack told anyway | 0 of 1 | none in the runs |
| 10 random unflagged pages, real | 2 | 2 |
| `AttackWithoutDice` (narration) | 1/62 | 7/66 |
| `AttackWithoutDiceBeat` | 0/62 | 3/66 |
| `TurnFailures` | 0 | 0 |
| `OpRejectionFirst` | 24/127 (18.9%; runs 15.2%, 23.0%) | 19/102 (18.6%) |
| `turnmissing` / `turnextra` | n/a | 0 / 0 |

Why it failed:
- "Lands no blow" reads as a try that fails. On a Dodge or guard turn (Hilde, Bram, Fenn), or a foe turn that
  code changed to a dodge, the Narrator wrote a swing that misses on 7 of the 8 flagged pages. The Resolver did
  the same on 3 of them.
- The turn line shows the order's intent. A foe whose order code changed (fallback) still reads "Goblin Cutter
  attacks Hilde", beside "no roll needed".
- The Resolver copied "lands no blow" onto turns that did attack ("Scarred Wolf lands no blow" for a miss) and onto
  a death save.
- Head's real cases are other kinds: a downed member acting, or a foe given another foe's hit. They stay at about
  the same rate in new (2 of 10 sampled in each arm).

Not iterated. A redesign would state what each turn did, from the order code played ("keeps on guard", "does not
attack"), never what it failed to do. It would show the played order, not the intent, when code changed it. That
is the coordinator's and Ryan's call.


## Round 2 (Ryan, 17 Dec: "Redesign one round"; if it does not beat head, the fix is dropped)

Keep the per-turn lines, the turn-id enum, the join and the Narrator's dice facts. Change only what each turn's act
says. Each act is built from the order as code played it, never from the original intent when code changed it.
It never says what a turn failed to do:
- **An attack**: the target from the roll, not the order (a retarget shows the real target), with the plain outcome:
  "attacks the Grey Wolf with a longsword: hit, 5 damage", "...: miss", "...: critical hit, 9 damage".
- **A turn without a roll** (`Unrolled`) takes its words from the order played:
  - Dodge: "keeps on guard".
  - Flee: "heads for the way out".
  - Yield: "yields".
  - NoRoll: the order's own words.
  - Cast: "casts <spell>".
  - An Attack order with no roll is code's dodge (a foe with nobody to fight): "keeps on guard".
- **A check**: the order's words, then "<skill> check: success" or "...: failure".
- **A spell's saving throw by its target**: "<target> resists" or "<target> does not resist".
- **A refused order**: "does nothing this turn (<reason>)". An extra order refused after a real act reads
  "(a second order is not carried out: <reason>)".
- **Other turns**: a lost turn reads "loses the turn (<reason>)". A dying member reads "is dying (death saving
  throw: <n> successes, <n> failures)". Closing reads "spends the turn closing on <target>".
- **Every turn whose dice struck nothing** ends "; does not attack". The metric reads "not" before an attack word as
  no attack.
- The Narrator's facts use the same acts, with no numbers: "keeps on guard and does not attack", "attacks the Grey
  Wolf with a longsword and misses", "does nothing this turn (<reason>)".

### Round-2 marks (before any run)

The marks are the same as round 1. The hand count decides: new must be at most half of head's. Also: no attack told
on a refused turn, `TurnFailures` 0, and `OpRejectionFirst` in head's band. The metric is shown beside them.

Head is unchanged (f7f34b4), so head runs `20261217-124019-210-head-1` and `20261217-125518-210-head-2` are reused,
with their hand read (head: 3 real). New runs twice, both at once in eval mode, after the `skirmish` re-record.

Hand read, per arm:
- every flagged page;
- every refused turn, and every turn whose order code changed (the page's `foefallbacks`, or a turn without a roll
  under an Attack order), and whether its page tells an attack anyway;
- 10 seeded random unflagged pages.

Head's sample is the one already read. On a fail, stop: there is no third round.

## Round 2 result (17 Dec): passes

New runs `20261217-132042-210r2-new-1` and `20261217-132042-210r2-new-2`, eval mode. The two new runs ran side by
side with each other, not with head. Head is the round-1 head pair, from the same build f7f34b4. Eligible round
pages: head 62, new 65. Dice are the same per seed, so the pages pair up.

| | head | new |
|---|---|---|
| **Hand count, real pages** | **4** | **0** |
| Flagged pages, real | 1 of 1 | 0 of 5 (all false: see below) |
| Refused turns, attack told anyway | 0 of 1 | 0 of 1 |
| Changed-order turns, attack told anyway | 1 of 6 (greyhollow s3 p4 head-1: the Cutter "follows up with a brutal blow") | 0 of 6 |
| 10 random unflagged pages, real | 2 | 0 |
| `AttackWithoutDice` (narration) | 1/62 | 0/65 |
| `AttackWithoutDiceBeat` | 0/62 | 5/65 |
| `TurnFailures` | 0 | 0 |
| `OpRejectionFirst` | 24/127 (18.9%) | 17/128 (13.3%) |
| GameWords (narration) | 0 | 0 |

Head's count is 4, not round 1's 3. Round 2's rule also reads changed-order turns, and one of head's tells an attack.

Notes:
- **The beat copies the acts.** On 19 of 64 eligible new pages the Resolver copied the act lines word for word,
  numbers and game words included ("Grey Wolf attacks Bram with Bite: hit, 7 damage"), often with no full stops.
  All 5 beat flags are this: "Mira does not attack Grey Wolf attacks Mira" reads to the metric as Mira attacking.
  The narration stayed clean (GameWords 0, LengthOk 44/45 and 39/39). The beat is read on the DM screen and by
  the side questions, so this is a cost to weigh. It is not a failed mark.
- **Skirmish.** The first re-record created a second Grey Wolf on page 1 (a duplicate create, then a second
  fight). A second recording was clean and passes every test. Committed at 8b2d655.
