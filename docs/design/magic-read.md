# Magic outside a fight: a read of every spell and feature (30 December)

No model and no GPU. Asked: when the player casts outside a fight, does the right thing happen? Before this: `rules-read.md`, `srd-audit.md`, `plain-casts.md`, `fights-read.md`, `refused-acts.md` section 10 (#590).

## 1. What was read

- `spikes/read-magic/survey.fsx` casts each of the 57 spells that a hero of level 1 to 5 can have, on nobody, the caster, a friend, a peaceful guard, a friendly villager and a wolf.
- `spikes/read-magic/sequences.fsx` plays what follows a cast: the clock, a fall, a rest, a second Concentration spell, a fight. It also uses each class feature that works outside a fight.
- `spikes/read-magic/scan.fsx` counts the casts outside a fight in the saved story runs since 20 December: 95, of which 24 were refused. Many runs replay the same story, so these are few different lines. No healing spell is among them.

A hero from the library, a land or a campaign file gets spells only from `Spellcasting`, by class and level, so the 57 are all.

## 2. Mended

Each has a test in `MagicTests` that failed first. Whom a spell lands on is now settled in one place, `Core/SpellAim.fs`, before the guards and the slot. It holds in a fight too.

| # | Fault | Now |
|---|---|---|
| 1 | Charm Person on a peaceful person made them Hostile and began a fight, also when it worked | No fight, and nobody is angered |
| 2 | Hold Person, Charm Person, Sleep and five more with nobody named cost the slot and did nothing | Refused, slot kept. Fire at a crate is cast as before |
| 3 | "Cass speaks with the stag" was refused: "affects only its caster". So was Misty Step past somebody | Cast |
| 4 | A burst from the caster that the answer aimed at the caster was refused as "a spell on a companion" (5 saved pages, one line) | It strikes the foes here. A single bolt strikes the one foe, or is refused if there is none or there are several |
| 5 | Guiding Bolt with two foes named was refused (3 saved pages) | It strikes the first |
| 6 | Light "on" somebody who is not here was refused (3 saved pages) | Cast |
| 7 | Cure Wounds with nobody named was refused, also "on herself" and with one person hurt | It heals the one the words name, the caster ("herself"), or the only one hurt. Two hurt and nobody named: refused, slot kept |
| 8 | Hex and Hunter's Mark could be laid on a companion, on the caster, or on a bystander whom nobody named | Refused, slot kept |
| 9 | Mage Armor on somebody in armour cost the slot and did nothing | Refused with the reason |
| 10 | "Burns the guard with holy light" healed the guard, if the guard was no foe yet | It burns, and the fight begins |
| 11 | Guidance written after the check it was cast for did nothing | The boon comes first |
| 12 | A long Hex stood through a night's sleep, and the slot came back too | Sleep ends Concentration, also a broken night |

## 3. Right already

One slot for each cast, also on the page that starts a fight. Cantrips are free. A second Concentration spell ends the first. A fall to 0 and the clock end it. A short rest does not end Hex. A cast begun before a fight still stands in round 1. Healing by the dice, and refused for the dead and the absent. An unknown spell and an empty slot are refused with the true reason. Lay on Hands, Bardic Inspiration, Turn Undead, Innate Sorcery and Magical Cunning do as they should.

No hero of level 1 to 5 has a detection spell. Divine Sense is the one feature that finds things. Code spends its use and the page tells what is felt; whether that lays a secret bare needs the model, and was not checked.

## 4. Decisions, worst first

1. **A ritual costs a slot** (`rules-cuts.md`). By the SRD it is free and takes ten minutes more. It touches one spell: Speak with Animals (druid, ranger). To make it free, the clock must take the ten minutes too.
2. **Bless, Guidance and Heroism last one minute, and most pages take longer.** Cast on the page before a fight, they are gone when it begins, and nothing tells the player so. True to the SRD.
3. **Hex or Hunter's Mark on a peaceful person whom the words name** starts no fight and angers nobody.
4. **Long casting times do not move the clock** (Prayer of Healing: ten minutes), and no material has a cost. Both are cuts already.
5. **Lesser Restoration on somebody with no condition costs the slot.** A story may tell of a fever that the state does not hold, so it is not refused.
6. **A minute's spell that stands when a fight begins lasts the whole fight**, since it has no last round. Few fights last ten rounds.
