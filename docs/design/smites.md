# Spells that land with a weapon's hit (#405)

Decided by Ryan on 23 Dec 2026: "Yes, add the dice". Before this, Divine Smite, Searing Smite, Shining Smite, Ensnaring Strike, True Strike and Flame Blade were refused when the player named a foe, because code had no dice for them.

## Numbers

From the SRD 5.2.1 text the repo uses (`.run/srd/srd.txt`, not committed). The line is the spell's heading.

| Spell | Line | On a hit | Higher slot or level | More |
|---|---|---|---|---|
| Divine Smite (1) | 12106 | 2d8 Radiant | +1d8 a slot level | +1d8 against a Fiend or an Undead |
| Searing Smite (1) | 15929 | 1d6 Fire | +1d6 a slot level | |
| Shining Smite (2) | 16142 | 2d6 Radiant | +1d6 a slot level | Concentration, 1 minute |
| Ensnaring Strike (1) | 12430 | no damage | | Strength save or Restrained; Concentration, 1 minute; Advantage on the save for Large or larger |
| True Strike (cantrip) | 17120 | the weapon's damage | +1d6, 2d6, 3d6 Radiant at levels 5, 11, 17 | attack and damage use the casting ability |
| Flame Blade (2) | 12884 | 3d6 + modifier Fire | +1d6 a slot level | a melee spell attack; Concentration, 10 minutes |

## One order, one swing

1. Code checks the spell first: the hero knows it, can cast, and has a slot or a free use left. If not, the act is refused and no die is rolled (`Mechanics.readySwing`).
2. The hero makes a normal weapon attack, with an attack's guards. In a fight it also has an attack's zones, Dodge and new target when the foe fell earlier in the round.
3. If the blow hits and the foe still stands, the spell is cast (`Mechanics.landSpell`, `CastSpell.castLanding`): the slot goes, the dice are rolled (doubled on a Critical Hit), and Ensnaring Strike's save is made. Resistance applies to each damage type.
4. A miss, or a blow that fells the foe by itself, spends nothing, and the roll says so: "with Longsword (Divine Smite not spent): MISS".

Paladin's Smite (the free use) pays before a slot. Otherwise code spends the lowest slot left, as for every spell.

The attack's roll names both: "Pell attacks the Ogre with Longsword and Divine Smite: HIT for 18 damage". The Resolver, the Narrator, the page's dice and the DM Screen all read that line, so no prompt changed.

## Turn and time

- **Bonus Action:** in a round, a hero who also uses a Bonus Action feature (Lay on Hands, Divine Sense, Bardic Inspiration) makes a plain blow. The smite is refused with "one bonus action per round" and the slot is kept. This holds for all of these spells but True Strike and Flame Blade.
- **One slot a turn** (SRD, line 9929): a round already plays one action for each hero, and no Bonus Action feature takes a spell slot. Outside a fight there is no such rule in code.
- **No new order:** the hero repeats last round's blow without the spell, so no slot is spent unasked (#423). True Strike is free and is repeated as it was. So is an attack cantrip (Fire Bolt and the like) at one foe who still stands: never a spell that costs a slot, and never one with an area (Acid Splash), which could catch a friend. Foes count a smite as a blow from the hero who made it.
- **Extra Attack** is not in the game (class features stop at level 3), so a turn has one swing with a weapon.
- **Ensnaring Strike's hold** ends in a fight at the end of the round of the target's next turn: this round if that turn is still to come, else the next. The SRD holds for the whole Concentration, and a creature may spend an action to break free with a Strength (Athletics) check. Code gives foes no such order, so the full minute would have no way out.

## Which words and which weapon

- The model is offered a cast only for "cast", "spell", "cantrip" or a spell's full name. So "I smite the wolf" comes back as an attack. Code makes that attack the smite when the player's own words say that this hero smites, the hero knows a smite and something is left to pay (`CastChoice.smites`, after the attack question has settled the target and the weapon). The word must stand outside quotes and in that hero's own act: "Pell hits the ogre while Rhea smites the wolf" is a plain attack for Pell. If in doubt, no slot is spent. The model's words alone never spend a slot. The smite is the one the words name, then Divine Smite, then the only one known. "Without smiting", "I don't want to smite" and "save my smite" and "instead of a smite" stay plain attacks, and so does a "smite" with no slot left.
- An attack and a smite by one hero at one foe on a page are one swing. A smite with no foe takes the foe of the same hero's attack.
- A cast names no weapon. Code picks one that suits the spell: the one the words name, then one that suits the distance, then one equipped, then the one with the best dice. The smites take a melee weapon or a bare hand. Ensnaring Strike and True Strike need a weapon.
- A smite at no foe is refused and spends nothing.

## Creature types

The sheet has no type or size, so `Srd.isUndead` and `Srd.isLarge` list the stat blocks, from the SRD's type lines. No stat block in the game is a Fiend.

## Limits

- What is not played is in `docs/rules-cuts.md`: the damage at the start of a turn, Shining Smite's Advantage and light, and Flame Blade's extra dice after the first swing.
- Class picks (`Spells.picks`) give out only Divine Smite, Searing Smite and Ensnaring Strike. No hero is given the other three today.
- Ask the DM's fact line for these six spells now gives their dice. The missed-cast question (#333) can now be asked about an attack that names one of them. Neither was tried with the model.
- At Hard, a zombie that the weapon alone would fell gets no smite, and may stand again by Undead Fortitude.
- On a miss the DM Screen shows the order as "Casts Divine Smite" and the dice as a miss with "Longsword (Divine Smite not spent)".
- The smite's damage is a wound of its own, so a target who concentrates makes two saves.
- "I swing the flame blade" is an attack with it only when the model writes it as the cast.

Tests: `tests/RPGGen.Core.Tests/SmiteTests.fs`.
