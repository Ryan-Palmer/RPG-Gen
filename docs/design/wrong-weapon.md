# A blow with a weapon the hero does not hold (#518)

25 December. Code only, no model call and no prompt change. `spikes/wrong-weapon-518/`: `list.fsx` (the cases), `rule.fsx` (what the rule changes).

## The cases

The orders call picks a blow's weapon from every item in sight. In 3,470 different saved round pages, heroes make 2,374 attacks. **32 name a thing that the hero does not hold** (1.3%), and the rules refuse nearly all of them.
Mostly it is the **foe's** weapon or something lying about. (The count for #517 said "the other hero's": that was wrong.)

| The order's words | Cases | The rule gives |
|---|---|---|
| Name a weapon the hero holds: "strikes with her warhammer" | 10 | that weapon |
| Name none, and the thing is another of a weapon the hero holds: the figure's Shortsword for "lunges to strike", Pip has his own | 2 | the hero's own |
| Name the thing itself, and somebody else holds it: "at the man with the scimitar", "steal the scavenger's scimitar", the torch Hilde carries | 3 | still refused |
| Tell of something that is no weapon of theirs: a bite, bare hands, a stone, a ladle, driftwood | 15 | an Unarmed Strike |
| Code's own "keeps attacking", which repeats an earlier wrong order | 2 | not touched: the check reads only the player's orders |

## Why not "the one in hand" when the words name none

That was the first idea. It would be right for 2 of the 17 cases with no weapon named and wrong for 15: a bite would strike with a mace. An Unarmed Strike is what v2 gives outside a fight for a stone or a branch (`AttackChoice.weaponOf`).

## Right and wrong

- **27 player orders change; I judge none of them wrong** (my own reading, not blind).
- **An order with a thing the hero does hold is never touched.** Where the words name one weapon that the hero holds and the model also gave a held one, the two are the same 1,797 times out of 1,797, so the first row can be trusted.
- **Known cost:** plain words ("strikes the beast") with a foe's weapon of a kind the hero has not got would give an Unarmed Strike, weaker than the hero's own weapon. No saved player order does this.
- The player's whole line is read too for a foe's thing ("steal the scavenger's scimitar"), but a companion's counts only in the hero's own order: "Bram swings his longsword while Mira punches the wolf".
- "At the man with the scimitar" stays refused, though it is fair: code cannot tell it from a blow with his scimitar.
- A branch on the ground is not taken up; the blow is an Unarmed Strike, as outside a fight.

## Where it is

`AttackChoice.ownWeapon` (Core), run as the check `ownWeapon` among the order checks (`Interpret.orderSteps`), before the smites. Its count is in the page's trace like every other check. No file of `Combat/` is touched.
