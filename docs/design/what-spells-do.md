# What spells and powers do

31 Dec 2026. Every spell that code can give a hero (`Spells.picks`, `alwaysPrepared`) and every class feature: what its text promises, what code plays, and what is left to the storyteller. The rule: a promise is played, or the text says that the story tells it. Cuts made on purpose are in `docs/rules-cuts.md` and stay.

## Spells whose own text code plays

| Spell | Text on the sheet | In a fight | Outside one | Left to the storyteller |
|---|---|---|---|---|
| Guidance (0) | Adds 1d4 to one friend's ability checks for a minute. | +1d4 to ability checks (`Checks.test`) | the same | nothing |
| Spare the dying (0) | Keeps one who is dying alive: they are stable, and still unconscious. | stable | the same | nothing |
| Bless (1) | For a minute, three friends add 1d4 to their attacks and saving throws. | +1d4 to attacks and saves | the same, a minute | nothing |
| Faerie fire (1) | Outlines in light all who fail a Dexterity saving throw: attacks on them have Advantage. | save, then Advantage against them | a minute | nothing |
| Heroism (1) | Fills a friend with courage: for a minute, each of their turns in a fight begins with a few temporary hit points. | temporary hit points each turn (`Round.beginTurn`) | the first ones | nothing |
| Hex (1) | A curse on one creature: each hit by the caster does 1d6 more harm. When it falls, the next one hit is cursed. | +1d6 a hit (`Spellcasting.marked`) | held for the next fight | the curse on an ability |
| Hunters mark (1) | Marks one quarry: each hit by the ranger does 1d6 more harm. When it falls, the next one hit is marked. | +1d6 a hit | held for the next fight | tracking |
| Mage armor (1) | For eight hours, adds 3 to the Armour Class of somebody who wears no armour. | Armour Class (`Checks.armorClass`) | 8 hours | nothing |
| Sanctuary (1) | For a minute, a foe must pass a Wisdom saving throw to attack one friend, or it turns to another. It ends when that friend attacks, does harm or casts a spell. | **new**: `Round.pastWard`; over by `Spellcasting.unwarded` | lasts a minute, over by the same acts | why nobody dares |
| Shield of faith (1) | For ten minutes, adds 2 to one creature's Armour Class. | +2 Armour Class | 10 minutes | nothing |
| Aid (2) | Gives three friends 5 temporary hit points; one who has fallen gets up. | 5 temporary hit points; gets up | the same | nothing |
| Barkskin (2) | For an hour, one creature's Armour Class is at least 17. | Armour Class 17 at least | an hour | nothing |
| Invisibility (2) | For an hour, one friend is unseen: attacks on them have Disadvantage, and their own has Advantage. It ends when they attack, do harm or cast a spell. | **new**: the Invisible condition, held by the Concentration; over by `Spellcasting.unwarded` | lasts an hour, over by the same acts | who fails to see them; no bonus to Stealth |
| Lesser restoration (2) | Ends one ill effect: blinded, paralysed, poisoned or deafened. | ends one condition | the same | nothing |
| Magic weapon (2) | For an hour, one friend's weapon adds 1 to its attacks and its damage. | **new**: +1 to attack and damage (`Mechanics.strikeBy`) | lasts an hour | nothing |
| Pass without trace (2) | For an hour, adds 10 to the party's Stealth checks. | +10 Stealth | the same, an hour | nothing |
| Haste (3) | For a minute, adds 2 to one friend's Armour Class, gives Advantage on Dexterity saving throws, and adds a blow to their attack each turn. | **new**: +2 Armour Class, Dexterity saves, one blow more (beside Extra Attack too) | lasts a minute | speed |

## Spells of the story

Code spends the slot and holds the Concentration, in a fight and outside one; the storyteller does the rest.

| Spell | Text on the sheet | Does the text say that no dice change? |
|---|---|---|
| Druidcraft (0) | A small sign of nature: a flower opens, a breeze stirs, the sky hints at tomorrow. | not needed: it promises nothing for a fight |
| Light (0) | Makes a thing shine like a torch. | not needed: it promises nothing for a fight |
| Mage hand (0) | A ghostly hand that fetches, opens or moves a light thing from afar. | not needed: it promises nothing for a fight |
| Mending (0) | Joins a break or a tear in one thing. | not needed: it promises nothing for a fight |
| Minor illusion (0) | A sound or a still image that is not really there. | not needed: it promises nothing for a fight |
| Prestidigitation (0) | A small trick: light a candle, clean a coat, chill a drink. | not needed: it promises nothing for a fight |
| Resistance (0) | A touch that helps a friend to shrug off harm. The story tells the rest: it changes no dice. | **new**: yes |
| Thaumaturgy (0) | A small wonder: a booming voice, a trembling floor, flames that change colour. | not needed: it promises nothing for a fight |
| Command (1) | One word that a creature must obey. The story tells the rest: it changes no dice. | **new**: yes |
| Detect magic (1) | Shows where there is magic close by. | not needed: it promises nothing for a fight |
| Fog cloud (1) | A bank of thick fog that hides all inside it. The story tells the rest: it changes no dice. | **new**: yes |
| Goodberry (1) | A handful of berries, each a day's food. | not needed: it promises nothing for a fight |
| Identify (1) | Tells what a magic thing is and how to use it. | not needed: it promises nothing for a fight |
| Speak with animals (1) | Talk with beasts, and understand them. | not needed: it promises nothing for a fight |
| Darkness (2) | Magical darkness that no common light can pierce. The story tells the rest: it changes no dice. | **new**: yes |
| Find steed (2) | Calls a loyal spirit in the shape of a steed. The story tells the rest: it changes no dice. | **new**: yes |
| Knock (2) | Opens what is locked, barred or stuck, with a loud knock. | not needed: it promises nothing for a fight |
| Levitate (2) | Lifts a creature or a thing slowly into the air. The story tells the rest: it changes no dice. | **new**: yes |
| Misty step (2) | A step through silver mist to a place in sight. The story tells the rest: it changes no dice. | **new**: yes |
| Spike growth (2) | Turns the ground into hidden thorns. The story tells the rest: it changes no dice. | **new**: yes |
| Suggestion (2) | A reasonable-sounding idea that a creature feels it must follow. The story tells the rest: it changes no dice. | **new**: yes |
| Conjure animals (3) | Calls a pack of spirit animals to help. The story tells the rest: it changes no dice. | **new**: yes |
| Dispel magic (3) | Ends a spell that is at work on a creature or a thing. The story tells the rest: it changes no dice. | **new**: yes |
| Fly (3) | Gives a creature flight. The story tells the rest: it changes no dice. | **new**: yes |
| Tiny hut (3) | A dome of force that shelters the party for the night. | not needed: it promises nothing for a fight |

## Spells that code rolls

Their text is written by code from the numbers it rolls (`Ask.effectText`), so it cannot promise more. It stands in the prompt of the power question (`Prompts.fs`, #588) and did not change. In a fight and outside one the roll is the same, and a harmful one outside starts the fight. Left to the storyteller: the riders cut on purpose (`rules-cuts.md`).

| Spell | Text on the sheet |
|---|---|
| Chill touch (0) | It is a melee spell attack: 1d10 necrotic damage on a hit. |
| Eldritch blast (0) | It is a ranged spell attack: 1d10 force damage on a hit. |
| Fire bolt (0) | It is a ranged spell attack: 1d10 fire damage on a hit. |
| Poison spray (0) | It is a ranged spell attack: 1d12 poison damage on a hit. |
| Produce flame (0) | It is a ranged spell attack: 1d8 fire damage on a hit. |
| Ray of frost (0) | It is a ranged spell attack: 1d8 cold damage on a hit. |
| Sacred flame (0) | It is a Dexterity saving throw: on a failure, 1d8 radiant damage. |
| Shocking grasp (0) | It is a melee spell attack: 1d8 lightning damage on a hit. |
| Sorcerous burst (0) | It is a ranged spell attack: 1d8 acid damage on a hit. |
| Starry wisp (0) | It is a ranged spell attack: 1d8 radiant damage on a hit. |
| Vicious mockery (0) | It is a Wisdom saving throw: on a failure, 1d6 psychic damage. |
| Burning hands (1) | It is a Dexterity saving throw: on a failure, 3d6 fire damage (half the damage on a success). |
| Charm person (1) | It is a Wisdom saving throw: on a failure, the target is charmed. |
| Chromatic orb (1) | It is a ranged spell attack: 3d8 acid damage on a hit. |
| Cure wounds (1) | The target regains 2d8 + spellcasting modifier hit points. |
| Dissonant whispers (1) | It is a Wisdom saving throw: on a failure, 3d6 psychic damage (half the damage on a success). |
| Divine smite (1) | It lands with a hit with a melee weapon or an unarmed strike: 2d8 radiant damage more (1d8 more to the undead and fiends). A miss spends no slot. |
| Ensnaring strike (1) | It lands with a hit with a weapon. The target makes a Strength saving throw: on a failure, it is restrained, in a fight until the end of its next turn. A miss spends no slot. |
| Entangle (1) | It is a Strength saving throw: on a failure, the target is restrained. |
| Guiding bolt (1) | It is a ranged spell attack: 4d6 radiant damage on a hit. |
| Healing word (1) | The target regains 2d4 + spellcasting modifier hit points. |
| Hideous laughter (1) | It is a Wisdom saving throw: on a failure, the target is prone and incapacitated. |
| Inflict wounds (1) | It is a Constitution saving throw: on a failure, 2d10 necrotic damage (half the damage on a success). |
| Magic missile (1) | It is 3 darts that always hit, each 1d4+1 force damage. |
| Searing smite (1) | It lands with a hit with a melee weapon or an unarmed strike: 1d6 fire damage more. A miss spends no slot. |
| Sleep (1) | It is a Wisdom saving throw: on a failure, the target is incapacitated. |
| Thunderwave (1) | It is a Constitution saving throw: on a failure, 2d8 thunder damage (half the damage on a success). |
| Blindness deafness (2) | It is a Constitution saving throw: on a failure, the target is blinded. |
| Flaming sphere (2) | It is a Dexterity saving throw: on a failure, 2d6 fire damage (half the damage on a success). |
| Hold person (2) | It is a Wisdom saving throw: on a failure, the target is paralyzed. |
| Mind spike (2) | It is a Wisdom saving throw: on a failure, 3d8 psychic damage (half the damage on a success). |
| Moonbeam (2) | It is a Constitution saving throw: on a failure, 2d10 radiant damage (half the damage on a success). |
| Prayer of healing (2) | The target regains 2d8 hit points. |
| Scorching ray (2) | It is 3 ranged spell attacks: 2d6 fire damage on a hit. |
| Shatter (2) | It is a Constitution saving throw: on a failure, 3d8 thunder damage (half the damage on a success). |
| Spiritual weapon (2) | It is a melee spell attack: 1d8 + spellcasting modifier force damage on a hit. |
| Web (2) | It is a Dexterity saving throw: on a failure, the target is restrained. |
| Call lightning (3) | It is a Dexterity saving throw: on a failure, 3d10 lightning damage (half the damage on a success). |
| Fear (3) | It is a Wisdom saving throw: on a failure, the target is frightened. |
| Fireball (3) | It is a Dexterity saving throw: on a failure, 8d6 fire damage (half the damage on a success). |
| Hypnotic pattern (3) | It is a Wisdom saving throw: on a failure, the target is charmed and incapacitated. |
| Lightning bolt (3) | It is a Dexterity saving throw: on a failure, 8d6 lightning damage (half the damage on a success). |
| Mass healing word (3) | The target regains 2d4 + spellcasting modifier hit points. |
| Spirit guardians (3) | It is a Wisdom saving throw: on a failure, 3d8 radiant damage (half the damage on a success). |
| Vampiric touch (3) | It is a melee spell attack: 3d6 necrotic damage on a hit. |

## Class features

| Feature | In a fight | Outside one | Left to the storyteller |
|---|---|---|---|
| Rage | damage, Strength rolls, half harm, no spells | the same, while it lasts | nothing |
| Unarmored Defense, Danger Sense, Jack of All Trades, Martial Arts | in the numbers of the sheet | the same | nothing |
| Bardic Inspiration | adds to a failed check or save | the same | nothing |
| Channel Divinity (cleric) | Divine Spark and Turn Undead rolled | the same | nothing |
| Channel Divinity (paladin) | the use is spent | the same | what Divine Sense feels; the text says that alone |
| Wild Shape | nothing: the text says so | nothing | nothing |
| Second Wind, Lay on Hands | heals | the same | nothing |
| Action Surge, Reckless Attack, Steady Aim, Stunning Strike, Uncanny Dodge, Deflect Attacks, Extra Attack | played | a blow starts the fight | nothing |
| Tactical Mind | turns a failed check | the same | nothing |
| Monk's Focus | two more blows, a Dodge, or away with no parting blow | refused: there is no fight | nothing. The text said "a dash", which nothing played: mended |
| Uncanny Metabolism | as the fight begins | nothing | nothing |
| Paladin's Smite, Favored Enemy | the spell with no slot | the same | nothing |
| Sneak Attack | more dice | a blow starts the fight | nothing |
| Innate Sorcery | Advantage and +1 to the save DC | the same, a minute | nothing |
| Magical Cunning, Arcane Recovery | nothing | slots back | nothing |
| Cunning Action | leaves with no parting blow | nothing | nothing |

## Not played, and known

- Harm that the storyteller deals for a hero (a thrown flask told in words) does not end Sanctuary or Invisibility.
- Foes cast nothing by code, so a "damaging spell" at a warded hero does not come up; a breath is an area, which Sanctuary does not stop.
- Goodberry's hit point, and a night in the Tiny Hut that nothing may disturb, are the storyteller's.
- A typed `/check` in a fight is asked what it gives on code's own words, which do not say what was tried. No model has answered it yet. A check of the eyes or the mind (Perception, Insight, Investigation, Survival and the lores) is not asked: it does nothing to a foe.
