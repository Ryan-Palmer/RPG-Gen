# A bug read of the fight rules (#582)

30 December. Three readers, code only, each with a part: the round and its foes; spells, features and conditions; death, healing, companions and what follows a fight. They traced ordinary lines through the code. Eleven finds and one question came back. Each find below that is mended had a failing test first.

## Mended

| Find | Before | Now |
|---|---|---|
| "Mira gives Bram one of her healing potions" from a stack of three | the answer's `DestroyItem` took all three | one goes. The answer wrote that op for a poured potion 15 times in the saved runs since 20 December (single potions) |
| A Potion of Greater Healing poured into somebody else | healed by the size in the answer: 2d4+2 for a 4d4+4 potion | a hero's potion heals by its own dice |
| `/attack wolf`, no weapon named | an armed hero struck with a bare fist, every round | the weapon in hand, else one they hold, else the fist. **Three tests had pinned the fist**; no decision said why |
| Divine Spark at a foe whom a friend felled earlier in the round | the cleric's turn was lost | it goes to the next foe, as attacks and spells do |
| Gentle: a check against a door or a wall in a fight's first round | DC 15, not 10 | the bias is applied at the roll, as outside a fight |
| "Una rages and hurls her handaxe", the blow's weapon left out | the axe lay on the ground before the blow, which was then a fist | the axe is thrown |
| A smite beside a Lay on Hands that was refused (nobody hurt) | both were refused | the smite lands |

A second reader, who had not seen the work, looked for honest play that these mends break and found five cases. All are mended: a tag "fled" that left robbers out of their own band's fight (that whole rule is out, below); a Greater potion that healed as a plain one when the party holds both; an animal that swung the sword it carries; a stack that is smashed or poured away whole; a thrown dagger that stayed in hand beside a refused kick.

## Not mended, worst for a player first

1. **Both heroes are dying and the dog kills the last wolf:** the fight is won, so nobody is stabilised, and each hero rolls death saves to the end and may die. Had the dog fallen too, all would live (`Aftermath`). **A question for Ryan**, not a clear fault.
2. **A feature's healing given twice:** the dice of Lay on Hands or Second Wind, then a `Heal` that the answer writes as well (`Rulings.dropApplied` knows spells and potions only). 3 of 178 saved pages with such a feature have both. In one the `Heal` is for the feature, and it gave nothing; the two others belong to the rest beside a claimed cure (`mechanics-sheet.md`, fault 25).
3. **"Casts Cure Wounds on herself" with no target is refused**, though the prompt says "none for a spell on the caster alone". Not seen: 10 of 10 saved casts of the healing spells name a target. The cure is a word in the prompt.
4. **A tied-up or sleeping foe, by a tag alone, joins a fight and strikes.** Never seen: no such foe in the 1,274 fights saved since 20 December. A rule was written and taken out again.
5. **No command strikes with a bare fist** while the hero holds a weapon. Typed words do.
6. **Vampiric Touch heals by the damage rolled, not dealt.** In the player's favour, from level 6 on.
