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

A first version also read casts inside longer sentences ("kneels and casts") and added a second action for them. Its
review, and a second round on the narrower rule, found lines it got wrong: a person who shares a word with a thing ("at the customs house"), the next member taken
as a target, the caster's other act lost, the wrong caster. So the rule is now narrow, and any doubt leaves the line to
the Interpreter:

- **The text opens with the cast:** "Hilde casts X [on <people here>]" or "Hilde, cast X". After it comes nothing, the
  whole group moving on or seeing ("before they go in", "so we can see"), or another member's own act ("and Pip shoots
  the goblin") that does not mention the caster. "I cast X" must be the whole text, since it may be the past tense.
- **The caster has exactly one action,** which becomes the cast. No action is ever added.
- **Targets are people here,** by whole name or naming word (for a non-player the last word, and after "the" only the
  whole name: "the bell" is not Father Bell), and the phrase must end there. A cantrip may be put on somebody's own thing
  ("light on her holy symbol"). Healing aimed at nobody goes to the one hurt member, when the text ends there.
- **Not read:** quotes, questions, "if", "when", "not", scrolls and wands, figures of speech, a spell not named in full.
- An action already refused, a class feature, a rest or a cast is left alone.
- `Rulings.dropApplied` drops the Resolver's `Heal` when it names a healing spell and a spell healed that person on
  the page. Another healer's `Heal` stays.

The orders call in a fight is not part of this. A cast that opens a fight is the caster's one order for round 1.

## Evidence

`spikes/casts-333/replay.fsx` puts all 1,633 saved lines with "cast" in them through the rule. 242 change, all of them
the lines in the table. No other line changes.

## Limits

- A cast worded another way still heals free if the Interpreter misses it ("kneels and casts cure wounds", "tries to cast").
- A known spell cast at a thing ("fire bolt at the door") is left to the Interpreter.
- The rule has not been played live: the replay covers what it reads, not what the page then tells.
