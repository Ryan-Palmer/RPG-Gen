# Core against the SRD 5.2.1 (#360)

23 December 2026. Ten readers each compared one area of `src/RPGGen.Core` with the SRD text. A second reader then tried to disprove each finding with a probe of their own. Only findings that survived are below. Deliberate cuts are in `docs/rules-cuts.md` and are not faults.

No model was run. The `compass` and `skirmish` cassettes replay unchanged. No prompt or schema changed. Some pages will carry other facts and refusal reasons than before, all built from the same lines, plus the new refusal reasons in the last section.

## What was right

No wrong number was found in any table. These were compared by script or by eye:

- 38 weapons, 13 armours and every listed price
- 15 stat blocks
- XP by level and by challenge, the encounter budget (20 levels), hazard dice
- 183 spell rows and their class lists; spell slots, pact slots, cantrips and prepared spells
- the class feature columns; Hit Points and Hit Dice for 12 classes over 20 levels

Two numbers were missing, not wrong: the two-handed dice of Versatile weapons, and the longer times of Hex and Hunter's Mark from a higher slot.

`SrdPropertyTests.fs` holds the arithmetic as properties. `SrdAuditTests.fs` holds the cases below.

## Errors, fixed

Commits: A = `71237bac`, B = `33e7cab8`, C = `706362fd`, D = the commit that adds this file, E = `1f9a06df`, F = `163afc07`, G = `662eb209`. E, F and G each stand alone, so each can be taken back.

| Rule | SRD | The code did | Fix |
|---|---|---|---|
| Hex, Hunter's Mark from a higher slot | 4, 8 or 24 hours (the Mark from a level 3 slot) | always 1 hour | A |
| Growing cantrips, as told by Ask the DM | grow at levels 5, 11 and 17 | not told | A |
| Coins | platinum is 10 GP, electrum half a GP | a sum in either was not read, so the list price replaced it | B |
| "20 arrows" as a thing's name | - | priced as one thing | B, no list price |
| Versatile | the larger die in two hands | always the smaller | C, with no Shield equipped |
| Heavy | Disadvantage under Strength 13 (melee) or Dexterity 13 (ranged) | nothing | C |
| Dart | Finesse | always Dexterity | C |
| Blowgun | 1 damage, no modifier | added Dexterity | C |
| Ranged attack beside an enemy | Disadvantage only if the enemy can see you and is not Incapacitated | any standing enemy | C |
| The same, for ranged spell attacks | the same rule | nothing | C |
| Prone target | Advantage within 5 feet, Disadvantage beyond | by the kind of weapon | C, by the zone |
| Paralyzed, Unconscious | a hit from within 5 feet is a Critical Hit | melee weapons only | C, by the zone |
| Dodge | hampers every attack roll, if you see the attacker; Advantage on Dexterity saves; lost at Speed 0 | not spells, and also against the unseen and while held | C |
| Petrified | Resistance to all damage | nothing | C, before Vulnerability. With a creature's own Resistance (#367) it halves once |
| Grappled, Restrained | Speed 0: cannot stand up | stood up | C |
| The same, a foe that breaks | cannot leave | fled | C |
| Initiative | Disadvantage if Incapacitated, Advantage if Invisible | neither | C; such a foe rolls apart from its group |
| Falling | Prone if damaged | Prone at 0 damage | C |
| Sneak Attack | Advantage and Disadvantage that cancel count as neither | lost, even with an ally beside the target | C |
| Bardic Inspiration | any failed D20 Test | not in a lost contest | C |
| The same | the target sees or hears the bard | an unconscious target took a die | C |
| Favored Enemy, Paladin's Smite | cast the spell without a slot | charged a slot, or refused with none left | C |
| Pass without Trace, Gust of Wind, Tiny Hut, Detect Thoughts, Goodberry, Speak with Plants | act on others | refused if the player named anyone | C |
| Casting times of a minute or more | the Magic action on every turn | one turn of a fight | C, refused in a fight |
| Shove, grapple | within 5 feet | from any distance | C, moves in as a melee attack does |
| A hero healed, or a creature freed, before their turn | they act | "loses the turn: no order", and stay Prone | C, code's default order |
| The Bestiary | - | "Took 0 damage" for an immunity | D |
| XP for foes | for each foe defeated | a foe that yielded, fled or was calmed paid again when beaten again | F, once for each foe (`FoesPaid`) |
| XP when the party flees, falls or yields, or a foe gets away | for the foes defeated | nothing for foes killed earlier in the fight | F, paid |
| Revivify | the dead return with 1 HP | the slot was spent and the dead stayed dead | G, refused with a reason; the slot is kept |

## For Ryan: choices of play

The first three matter most. Choice 1 is decided and built (Ryan, 23 Dec: "Yes, at a distance"). Choice 2 is decided and built too (Ryan, 23 Dec: "Yes, add the dice"; `smites.md`). The others are open, but for the two parts marked as fixed.

1. **Where a foe stands when the party shoots at it. Decided and built (E): Near, not Close.** A foe that anyone struck or touched on the same page still starts Close, and foes that start the fight are not changed. The saved fights hold 53 opening shots, nearly all with a bow. Played again with the same dice, 51 had Disadvantage before and 21 have it now: in 17 the foe won Initiative and moved in first, and in 4 a condition gives it (Frightened, Poisoned or Prone). Hits went from 25 to 39. The foe does not lose its turn: it moves in and strikes. The one exception was a foe that had to stand up first.
2. **The smites, Ensnaring Strike, True Strike and Flame Blade were refused when the player named the foe. Decided and built (#405):** they have their dice, and the slot goes only when the blow lands.
3. **Rough terrain halves the pace.** The SRD only caps the pace there. Decide before #348 (roads) goes into play. Suggested: rough ground means at most the Slow pace.
4. A two-handed weapon works with a Shield equipped. Stow the shield, or refuse?
5. A monk keeps Martial Arts beside a weapon that is not a Monk weapon.
6. Thrown weapons cannot be thrown.
7. A shove or a grapple is a contest. The SRD now uses a save, which would lower the hero's chance by 11 to 13 points. It needs the `skirmish` cassette recorded again.
8. ~~A party that flees, falls or yields gets no XP for foes already beaten. A foe that yields or flees can be paid for twice.~~ Fixed (F).
9. Attitude does not change a social roll (the SRD: Advantage with the friendly, Disadvantage with the hostile).
10. Ammunition, tool proficiency, passive Perception and standing jumps are not played.
11. A Charmed foe may still attack its charmer. Sleep works on the undead.
12. Narrated spells have no limit on targets.
13. Lesser Restoration changes nothing on the sheet by code (Spare the Dying does since #600); the storyteller can end the condition. (Revivify is fixed: G.)
14. Fear and Stinking Cloud do not cost the target its actions.
15. A successful save against a hazard means no damage. Three of the SRD's traps deal half.
16. (Fixed 31 Dec: the spell Invisibility gives the condition, and it ends as the SRD says; `what-spells-do.md`.)
17. The stable do not wake after hours alone.
18. Checks that need sight do not fail for the Blinded.
19. The last blow always kills a foe. The SRD lets the attacker knock it out.
20. Help, Hide, Ready and Disengage are not orders in a fight. Foes are never surprised.
21. A held foe may still move in to attack, and never spends a turn to break free. Fix both together, or Entangle would pin a foe for its whole minute.
22. A hostile creature that arrives during a fight does not join it. Do not simply let it: 9 of the 14 such "arrivals" in the saved runs were bodies described again.
23. (Action Surge, Extra Attack and Ability Score Improvements: built in #600.) Wild Shape, Innate Sorcery and Magical Cunning are written but not offered. No other class feature above level 3 exists, and there are no spells above level 3.
24. A bargain at the trader's counter does not use a Bardic die or Tactical Mind.
25. Some gear has no copper price (ammunition, foci, instruments).
26. **A fall after a lost roll (#583, 29 Dec): a house rule, not the SRD's.** Outside a fight it leaves a hero who had at least half their hit points with 1. At Hard the SRD's fall stands. Decided by the coordinator, for Ryan to judge in the play test (`slip-falls.md`).

## Fixed later, because it changes what the model is told

**Built on 24 Dec (`always-prepared.md`); the text below is as found.** **Always-prepared spells count against the number of prepared spells** (Ryan-Palmer/RPG-Gen#404). The SRD gives them on top. A ranger should also know Entangle at level 1, Ensnaring Strike at 2 and Goodberry at 3; a paladin Shield of Faith at 2 and Heroism at 3. A druid's Speak with Animals (from Druidic) is missing too. The fix is small: take the always-prepared spells out before the count in `Setup.pcAs` and `Spellcasting.levelUp`. It adds a spell to the caster's line in the prompt and to the spell list in the schema. Neither cassette has a caster, but the eval sets do, so it needs a new baseline. (Counted when it was built: 7 of 1,933 requests change, so none was made.)

## Also left

- Color Spray's one round is not made longer by Blindness/Deafness in a fight. No class is given Color Spray, so play cannot reach it.
- A shove at a foe who fell earlier in the round is refused with "the opponent is not here". A better reason changes the `skirmish` cassette.
- The spell lists of the full casters run short from level 15 or 17, because there are no spells above level 3.

## Comments corrected

The fare of 3 copper a mile (`Road.fs`, `travel.md`) is our own price, not the SRD's. The miles in a day in `Rules.fs` are now the ones the code gives.

## Findings that were disproved

A stack of gems is worth its listed price as a whole, which is our own decided rule. A day's march of 16, 24 or 32 miles fits the SRD's own sum (its table rounds). The Monk's free bonus action was already a listed cut. A spell attack at a Far foe has no Disadvantage in the SRD.

## New refusal reasons

A page can now show these, and the models read them on that page: "... takes too long to cast in a fight", "an unconscious creature hears no inspiration", "the dead cannot be called back", and the existing "is now close" line for a shove or grapple that spends the turn closing in.
