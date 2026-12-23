# A cast the words plainly order (#333)

23 Dec. Core only: no prompt or schema change, no model call.

## What was wrong

Counted offline over every saved run since casts exist (10 Dec), outside fights, for spells the member knows:

| Line | Read as a cast | Read as something else |
|---|---|---|
| Hilde casts cure wounds on Pip | 0 | 54 (an easy act; the Resolver then healed for nothing) |
| Fenn casts magic missile at the customs guard (no slot left) | 0 | 54 (an attack with his spellbook) |
| Fenn casts ray of frost at the customs guard | 0 | 51 (the same) |
| Hilde casts bless on Pip and herself | 7 | 44 |
| Ysolde casts light on her holy symbol | 30 | 21 |
| Ysolde casts bless on Fenn and herself | 51 | 3 |
| Ysolde casts light on her mace | 54 | 0 |

So it is not only cure wounds. Spells nobody knows were already refused (#125). These are eval lines: no saved story
names a spell its caster knows after "casts", so play itself says nothing about how often this happens.

## The rule

`Spellcasting.castNamed`, a step of `Interpret.answerSteps` after `refuseUnknown`. When the words say "<member> casts
<a spell they know>", the action the Interpreter wrote for it becomes a `Cast`. `CastSpell.cast` then does what it does
in a fight: spends the slot, rolls the spell's own dice, or refuses in plain words when no slot is left.

- **Shapes read:** "Hilde casts X", "Hilde kneels and casts X", "Hilde, cast X", "I cast X" (one member acting).
- **Not read** (left to the Interpreter, as before): quotes, questions, "if", "when", "would", "not", scrolls and
  wands, "asks Pip to cast", figures of speech, "tries to cast", a spell not named in full ("heals him with a prayer").
- **Targets** come from the words after the spell ("on Pip and herself", "on Pip's arm", "on him"). When a spell that
  rolls needs a target and code cannot place the words ("on the old priest"), nothing changes. Healing aimed at nobody
  goes to the one hurt member, if there is just one.
- **Other acts stay.** An action that is plainly the cast is replaced; otherwise the cast is added after it.
- An action already refused, a class feature, a rest, or the same cast already read is left alone.
- `Rulings.dropApplied` drops the Resolver's `Heal` for someone a spell already healed on the page.

Fights are unchanged: the orders call is not part of this.

## Evidence

`spikes/casts-333/replay.fsx` puts all 1,633 saved lines with "cast" in them through the rule. 242 change, all of them
the lines in the table. No other line changes.

## Limits

- A cast worded another way still heals free if the Interpreter misses it ("Hilde tries to cast cure wounds").
- A known spell cast at a thing ("fire bolt at the door") is left to the Interpreter.
- The rule has not been played live: the replay covers what it reads, not what the page then tells.
