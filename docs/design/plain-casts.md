# A cast the Interpreter missed (#333)

## 1. The fault

Outside a fight, "Hilde casts cure wounds on Pip" is often read as an easy act. No slot is spent, and the Resolver heals
for nothing. Counted offline over every saved run since casts exist (10 Dec), for spells the member knows:

| Line | Read as a cast | Missed |
|---|---|---|
| Hilde casts cure wounds on Pip | 0 | 54 |
| Fenn casts magic missile at the customs guard (no slot left) | 0 | 54, an attack with his spellbook |
| Fenn casts ray of frost at the customs guard | 0 | 51, the same |
| Hilde casts bless on Pip and herself | 7 | 44 |
| Ysolde casts light on her holy symbol | 30 | 21 |
| Ysolde casts bless on Fenn and herself | 51 | 3 |
| Ysolde casts light on her mace | 54 | 0 |

A first fix read the words with patterns in code (branch `claude/cast-spends-slot-333`, not merged). It took about 215
lines, two reviews each found wrong casts in it, and it still missed "kneels and casts cure wounds".

## 2. The change

1. **Code decides when to ask.** The player's words, outside quotes, hold the name of a spell the acting member knows; the
   action is not already a cast, a feature, a rest or a refusal; and that member has not cast that spell on this page.
   Nothing else in the words is read. Not in a fight.
2. **One closed question** (`caster`): is this act the member casting that spell now, and on whom of the people here, or
   nobody? Asked twice, with the answers and the people in the other order the second time.
3. **When both say it is a cast,** the action becomes a `Cast` on the first answer's targets. `CastSpell.cast` checks the
   slot, the armour and the targets, as for any cast. Anything else leaves the action as it was: a miss is cheap.

Healing aimed at nobody here leaves the action alone too, since the rules would refuse it ("needs a target") and the
person may only be in the story.

`Rulings.dropApplied` drops the Resolver's `Heal` when it names a healing spell and a spell healed that person on the page.

## 3. Marks (written 23 Dec, before the question was worded and before any run)

Sets: `evals/labelled/plain-casts.json` (seen, for tuning) and `plain-casts-blind.json` (30 casts, 30 others, by an author
who saw neither the change nor the seen set; run once, with the wording frozen). Each line's act is put through the
question alone (`RPGGen.Eval casts`). A line is right when it is right in at least 2 of 3 repeats.

- **C1.** At least 27 of 30 casts are read as casts.
- **C2.** At most 1 of 30 others becomes a cast, in any repeat.

Reported, no mark: whether the targets are the ones named, the question's seconds, and how often the saved story runs
would ask it.
