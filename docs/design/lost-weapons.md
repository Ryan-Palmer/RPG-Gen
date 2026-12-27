# A foe who lost a weapon does not strike with it (#534)

**The fault.** Bram takes the smuggler leader's scimitar on page 20 (`20261225-194409-435-last-compass-1`, compass-long, seed 2). The log has it with Bram. The leader attacks with it on pages 21 to 24 and fells Mira.

**Why.** A foe strikes with the first attack line of its stat block. Core never looked at whether it still held that line's weapon.

**How often** (`spikes/lost-weapons-534`, 363 saved runs read, 52 not, copies of a page counted once; no model):

- 4,529 blows by foes: 3,004 with a weapon that they held, 1,507 with a bite, a claw or a spell, 18 with a weapon that they had lost. No foe was without a weapon from the start, so "does not hold it" means "lost it".
- Without the same scenes played again by other arms, the 18 are 12 blows by 6 foes.
- **Who took it.** A hero's try took the weapon from 4 of the 6: two into a hero's hands, two to the ground. From the other 2 the Resolver gave it to a fellow foe, with no try and no word on the page (once to one who died on that page).
- In 3,864 different round pages, 11 tries to take or strike away a weapon were won. The weapon changed hands on 4 of those pages; a fifth page moved another thing.

**The rule** (`Sheet.attackWith`, `Sheet.linesLeft`). An attack line that needs a weapon counts only while the foe holds that weapon whole. A foe whose first line is gone strikes with:

1. its next line (the captain's pistol);
2. else a weapon that it came by;
3. else an Unarmed Strike, 1 + Strength.

If the weapon comes back, its line does too. A bite, a claw or a spell cannot be taken. Commoners keep their own rule (#442). There is no new event and no new field, so saved stories follow the rule from their next fight page.

The SRD's page on monsters could not be read today, so its words on a lost weapon are not checked. The Unarmed Strike is the one that Core already had.

**What the page is told.** Nothing new. The roll names the weapon: "attacks Mira with Pistol", or "with Unarmed Strike". Whether the Narrator follows it for a foe is not checked: that needs the GPU.

**The simulator** (`sim.fsx`, 3,000 fights a cell, seed 1, Normal, one strong foe). The first hero spends round 1 on the disarm. Fights lost, in %:

| Foe, level, heroes | All attack | Nothing gained | Hampered 3 rounds (#398) | Weapon lost | Both |
|---|---|---|---|---|---|
| One weapon, 1, 2 | 27.4 | 37.0 | 24.9 | 0.2 | 0.1 |
| One weapon, 3, 1 | 73.2 | 76.5 | 70.6 | 39.7 | 37.4 |
| One weapon, 3, 2 | 35.9 | 43.3 | 34.1 | 6.4 | 4.4 |
| Two weapons, 1, 1 | 63.1 | 73.6 | 60.4 | 56.4 | 56.4 |
| Two weapons, 1, 2 | 10.4 | 16.3 | 7.9 | 5.1 | 5.1 |
| Two weapons, 3, 1 | 81.1 | 84.9 | 79.4 | 72.7 | 72.7 |
| Two weapons, 3, 2 | 48.2 | 52.1 | 45.8 | 21.9 | 21.9 |

- Before the rule "weapon lost" was the same as "nothing gained". The first three columns are the same to the digit before and after.
- At all three difficulties, Hard's Multiattack too, 3,860 fights with armed foes end the same before and after (`hard.fsx`).
- **Punished twice? Hardly.** "Hampered" on top of the lost weapon adds 0 to 2.3 points, so #398's edge stays as it is. For a foe with two weapons it adds nothing: the second one shoots, and a shot beside an enemy has Disadvantage already (400 of 400 of the captain's shots).
- The marks of #398 (`marks.fsx`) were not run: that script no longer compiles on v2.
- **The lost weapon itself is worth much**, most against a lone foe with one weapon: far more than the 3 points over attacking that #398 allowed an act. These cells are won disarms only. A player who tries it can lose the roll, and the Resolver moved the weapon on 4 of 11 won tries.

**Open, not built:**

1. **A weapon that the Resolver moves with no try.** It now makes that foe much weaker (2 of the 6 foes above). A hero's weapon has a guard against this on #399's branch (`LetGo.dropWeapons`); a foe's has none. Advice: the same guard for a foe's weapon that goes to a fellow foe on a round page, once #399 is in.
2. **A weapon on the ground.** The foe does not pick it up again. Advice: leave it so; the hero's won try then counts for something.
