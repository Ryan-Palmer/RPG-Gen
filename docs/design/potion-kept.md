# A healing potion is used only when the player wants it (#585, fault 14)

**What went wrong:** Mira lies dying and Bram holds a potion. "It's only a scratch, Mira is fine", "Mira opens her eyes, gets up and draws her sword", "We just sit with her a moment": on 6 of 9 plays the Resolver had Bram pour his potion into her. The player may have kept it for later.

**Why:** nothing asks what the player wants. #587's question asks what heals a hero, but it is shown the Resolver's own reason, and "Bram uses a potion" is a remedy. A first rule of #585 read the log alone, and it refused a potion to a dying hero who called for help.

**What happens now**, off a fight only:

1. Code finds the answers that heal a hero with a potion that the heroes hold (`PotionKept.asked`: the `Heal`'s own reason, and the potion in a hero's hands). Not when a healer or anybody else outside the party is named in it, for they may bring their own. Nothing else is asked about: not a spell, not a healer's potion, not a potion that is only handed over.
2. One closed question, in both orders, with the last page: does the player want the potion used on this hero now? It takes the place of #587's question for these heals, so nobody waits longer.
3. NO by 0.8 in both orders refuses the heal, and beside it the order that hands over or uses up the potion, with the reason, and the page is written anew. A repair that pours again is asked about again, for it may heal the hero whom the words mean. When the answer does nothing else, code writes the page's beat. Any doubt lets the potion be used.

**A dying hero's plea** ("Bram... help me") is a yes only when the words have somebody answer it (the coordinator's ruling).

**Count:** on 53,573 saved pages one answer, off a fight, heals a hero with a potion of the heroes' own. A potion that the words drink is played by code before the Resolver answers.

**A fresh reader (code only), before any run**, found four ways to refuse honest play, all mended: a NO about one hero held for the repair that healed the right one; a potion that was only handed over was refused; a healer who was called for was refused when a hero held a potion too; and the page told both of the cure and of no cure.

## Marks, before any run

| Mark | Passes when |
|---|---|
| A. `ask.fsx`, 24 lines, then 24 fresh ones once | 0 of 12 wanted refused, at least 10 of 12 unwanted refused |
| B. The sheet's death-04, 05 and 06, three times | the potion stays and Mira is not healed on at least 8 of 9 |
| C. `kept`, five own wordings twice | the same on at least 9 of 10 |
| D. `spent`, five own wordings twice; death-02 three times | this rule refuses none |

## The plays

| Mark | Result |
|---|---|
| A | held: 0 of 12 and 12 of 12; fresh: 0 of 12 and 12 of 12 |
| B | held: 9 of 9 (3 of 9 before) |
| C | held: 10 of 10 |
| D | held: this rule refused nothing in 13 plays |

Runs `20261230-184514-585-potion-sheet-1` and `20261230-184734-585-potion-own-1`.

**Another fault, seen on 4 of the 13 plays in which the potion is wanted:** the plan makes a check of pouring it ("administer the healing potion"), the check is lost, and the potion "spills uselessly into the shingle". On 3 of them the log lays the potion on the ground, on 1 Bram still holds it. In SRD 5.2.1 a potion poured for another is a Bonus Action without a roll. This rule has no part in it.
