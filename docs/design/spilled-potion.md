# A potion given to a friend needs no roll (#609)

**What went wrong:** Mira lies dying, and Bram pours his potion between her lips. On 4 of the 13 plays of #585 in which the potion was wanted, the plan made a Medicine check of it, the check was lost, and the potion was spilled.

**The rule:** in SRD 5.2.1 a potion given to another creature is a Bonus Action. Nothing is rolled.

**What happens now**, by code alone (`Mechanics.settleTrivial`): the check becomes an act without a roll when

- the plan's check is Medicine or plain Wisdom, by a hero, off a fight;
- its words name a potion, and none that may leave it shut ("without using the potion");
- the heroes hold a healing potion, and somebody here is hurt.

The healing itself is still the Resolver's `Heal`, with the dice of the potion (`Potions.healSize`).

**In a fight** the roll stays. The healing comes after the round there, and a check that stabilises may save the fallen before their own turn.

**Count:** in the saved eval runs nearly every Medicine check that names a potion is a hero giving one to somebody. Sleight of Hand, Investigation and Perception beside a potion are thefts, searches and clues, and they keep their roll.

## Marks, before any run

| Mark | Passes when |
|---|---|
| A. `pour`, five own wordings twice; death-02 three times | no check is rolled for the potion on any of 13; Mira is healed and the potion is gone on at least 12 |
| B. `tend`, five own wordings twice; death-01 three times: care without the potion | this rule takes no roll away in any of 13 |
