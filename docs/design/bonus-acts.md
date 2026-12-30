# Powers beside a blow (#610)

Two questions. Does Gemma pick the powers that a player asks for in their own words? And how do a spell or a feature that takes only a
Bonus Action, and the attack in the same breath, both reach the round?

## 1. Marks for the powers (written before the run)

Set `evals/labelled/fight-orders-riders.json` (`labelled --set fight-orders-riders --repeats 3`), on the fixture `crypt-fight`: six heroes of level 5, a
zombie, a skeleton and a living robber. 28 lines by a writer who saw no prompt and no code: five each for Stunning Strike, Reckless
Attack, Steady Aim and Turn Undead (two by the rules' name, three told as a story), and eight guards that sound near and ask for none.

A line is right when every label holds in at least 2 of its 3 runs.

| Mark | Bar |
|---|---|
| Lines with a power, by the rules' name | 8 of 8 |
| Lines with a power, told as a story | 9 of 12 |
| Each power, of its five | 4 of 5 |
| Guards that use no power | 8 of 8 |

A power told as a story that is missed costs the hero only the power: the blow is played. A power on a guard spends Focus or opens the hero.

## 2. A Bonus Action beside an attack (the plan, agreed 30 December; built)

Before: "I mark the wolf and shoot it" came as one order, so the hero lost the spell or the shot. Row 32 of `docs/rules-cuts.md` is changed.

Count over 4,485 different saved rounds: a Bonus Action spell or feature named beside another act and not played, 0; such a spell
cast in a line that also tells of a strike, 12, never that hero's own strike with the spell named. The players there are mostly bots, who
hardly name these spells: the count shows that code stays quiet, not that it catches a person's words.

1. By code (`BonusActs.add`): no new field, prompt or schema.
2. Only the hero's own part of the line counts (`CastChoice.told`). "I", or nobody named, is the hero when no other hero knows the spell.
3. The order is an attack or a cantrip, and that part names a Bonus Action spell the hero knows: code adds the cast. "Marks the wolf" is
   Hunter's Mark and "hexes" is Hex, for a hero who knows it.
4. The order is that spell alone, and that part tells of a blow: code adds the attack with the weapon in hand, or the cantrip named.
5. Hex and the Mark go on the foe attacked, unless the words name another. Healing Word needs a friend named. An added attack takes the foe
   named, else the marked one. In doubt nothing is added.
6. Nothing after "not", "without", "saves", "keeps" or "instead of", inside quotes, or for a spell already held; and nothing that Core
   would refuse now (no slot and no free use, a Rage), so the attack goes on alone with no refusal.
7. The round plays the spell before the act when these orders give the hero another act (`isBeside`). Alone, it is their action, as before.
8. One Bonus Action a round; one spell slot a turn (a cantrip or a free use is no slot). The act keeps the slot.
9. Smites and Ensnaring Strike stay as they are: they land with the hit.
10. The Resolver and the Narrator are told both: "Pip casts Hunter's Mark on the Wolf; Pip attacks the Wolf". A Rage beside a blow was told as
    "keeps on guard" and is now told by its name. `/attack` with a spell in its words is a command and stays as it is.

### Marks (written before the run)

| Mark | Bar |
|---|---|
| Lines that want the spell and the attack | 11 of 13 |
| Guards and lines that want the spell alone | 11 of 11 |
| Saved rounds where code adds something wrong | 0 |

A line is right when every label holds in at least 2 of its 3 runs. If more than 2 of the 13 fail because Gemma's order is something else, the
coordinator is asked before a field is built.

Sets: `fight-orders-beside.json` (24 lines, `--set fight-orders-beside`) was written blind, but its lines were read as the rule was built: it is for tuning.
`fight-orders-beside-blind.json` (24 lines by a second writer, `--set fight-orders-beside-blind`) carries the marks and is run once; its lines were not
opened. Its totals from `spikes/bonus-acts-610/rule.fsx` (no model) were seen once, on an unfinished build.
