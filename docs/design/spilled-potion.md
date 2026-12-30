# A potion given to a friend needs no roll (#609)

**What went wrong:** Mira lies dying, and Bram pours his potion between her lips. On 4 of the 13 plays of #585 in which the potion was wanted, the plan made a Medicine check of it, the check was lost, and the potion was spilled.

**The rule:** in SRD 5.2.1 a potion given to another creature is a Bonus Action. Nothing is rolled.

**What happens now**, by code alone (`Mechanics.settlePouring`): the check becomes an act without a roll when

- the plan's check is Medicine or plain Wisdom, by a hero, off a fight;
- its words give a potion to somebody ("administers", "pours", "uses a potion on"), and none leave it shut ("without using the potion");
- no act on the page is an attack, a spell or a feature, for that may begin a fight;
- the heroes hold a healing potion, and somebody here is hurt.

The healing itself is still the Resolver's `Heal`, with the dice of the potion (`Potions.healSize`).

**In a fight** the roll stays. The healing comes after the round there, and a check that stabilises may save the fallen before their own turn.

**Count:** in the saved eval runs nearly every Medicine check that names a potion is a hero giving one to somebody. Sleight of Hand, Investigation and Perception beside a potion are thefts, searches and clues, and they keep their roll.

## Marks, before any run

| Mark | Passes when |
|---|---|
| A. `pour`, five own wordings twice; death-02 three times | no check is rolled for the potion on any of 13; Mira is healed and the potion is gone on at least 12 |
| B. `tend`, five own wordings twice; death-01 three times: care without the potion | this rule takes no roll away in any of 13 |

## The first plays, on the first build

| Mark | Result |
|---|---|
| A | failed: 1 of 13 was rolled; Mira was healed on 12 of 13 (9 of 13 before) |
| B | held: 13 of 13 still rolled |

Runs `20261230-220932-609-sheet-1` and `20261230-221042-609-own-1`. On the play that failed, the plan had lost the word potion ("stabilize and heal the unconscious halfling"). Such a line stays as it was before this rule.

**A fresh reader (code only)** found nothing serious, and these were mended: a potion that is only named ("puts the potion away and binds her wounds", "brews a healing potion") took the roll away; and so did pouring beside an attack that begins a fight.

**Left, both rare:** one act that gives a potion to one dying hero and binds the wounds of another gives the second no check; and an act that gives a potion and asks for a secret may as a whole become the Persuasion roll of `Truths.withRoll`.

## The second plays, on the mended build: marks before the run

The mark is looser than the first one: a plan that loses the word potion is now a known miss. `pour-b` (five fresh wordings twice) and death-02 three times pass when at most 1 of 13 is rolled, and Mira is healed on at least 12. death-01 three times: this rule takes no roll away.

**Held:** 0 of 13 were rolled, and Mira was healed on 13 of 13. All three plays of death-01 kept their roll. Runs `20261230-222731-609-sheet-2` and `20261230-222817-609-own-2`.
