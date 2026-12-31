# Magic outside a fight: a read of every spell and feature (30 December)

No model and no GPU. Asked: when the player casts outside a fight, does the right thing happen? Before this: `rules-read.md`, `srd-audit.md`, `plain-casts.md`, `fights-read.md`, `refused-acts.md` section 10 (#590).

## 1. What was read

- `spikes/read-magic/survey.fsx` casts each of the 57 spells that a hero of level 1 to 5 can have, on nobody, the caster, a friend, a peaceful guard, a friendly villager and a wolf.
- `spikes/read-magic/sequences.fsx` plays what follows a cast: the clock, a fall, a rest, a second Concentration spell, a fight. It also uses each class feature that works outside a fight.
- `spikes/read-magic/scan.fsx` plays the casts outside a fight in the saved story runs since 20 December again, with the words and ids that the Interpreter gave: 95, but many runs replay one story, so far fewer lines. No healing spell is among them. 24 were refused. Of these, 9 still are: a spell not known, a foe who is dead or not hostile, and Guiding Bolt "to strike the thieves", which names two. 8 that were cast are now refused: all are Hunter's Mark on the caster or on a companion, where the slot was lost.

A hero from the library, a land or a campaign file gets spells only from `Spellcasting`, by class and level, so the 57 are all.

## 2. Mended

Each has a test in `MagicTests` that failed first. Whom a spell lands on is now settled in one place, `Core/SpellAim.fs`, before the guards and the slot. It holds in a fight too.

| # | Fault | Now |
|---|---|---|
| 1 | Charm Person on a peaceful person made them Hostile and began a fight, also when it worked | No fight, and nobody is angered |
| 2 | Hold Person, Charm Person, Sleep and five more with nobody named cost the slot and did nothing | Refused, slot kept. Fire at a crate is cast as before |
| 3 | "Cass speaks with the stag" was refused: "affects only its caster". So was Misty Step past somebody | Cast |
| 4 | A burst from the caster that the answer aimed at the caster was refused as "a spell on a companion" (5 saved pages, one line) | It strikes the foe it is cast at, or all here when the words drive "them" back or name no aim at all. Else refused, slot kept |
| 5 | Guiding Bolt "at the wolf" was refused when the answer named somebody else as well | It strikes the one it is cast "at". When the words do not say, it is refused as before. Eldritch Blast and other spells that gain rays are refused as before |
| 6 | Light "on" somebody who is not here was refused (3 saved pages) | Cast |
| 7 | Cure Wounds with nobody named was refused, also "on herself" and with one person hurt | It heals the caster ("on herself"), the hurt companion it is cast "on", or the only one hurt when the words name nobody at all. In doubt refused, slot kept |
| 8 | Hex and Hunter's Mark could be laid on a companion, on the caster, on nobody, or on a bystander whom nobody named | Refused, slot kept. With nobody in the answer, the foe the words mean |
| 9 | Mage Armor on somebody in armour cost the slot and did nothing | Refused with the reason |
| 10 | "Burns the guard with holy light" healed the guard, if the guard was no foe yet | It burns, and the fight begins |
| 11 | Guidance written after the check it was cast for did nothing. With the caster listed beside a friend it went to the caster | The boon comes first, and is the friend's |
| 12 | A long Hex stood through a night's sleep, and the slot came back too | Sleep ends Concentration, also a broken night |

**The fresh reader** ran 11 finds against the first version. The worst were faults of these mends: "Divine Spark on the hurt guard" burned the guard to death, two casters who held one person and then slept left that person paralysed for good, and a spell "at the crate" struck the wolf. Its second pass found five more of the same kind: "As the wolf attacks the guard, Cass uses Divine Spark on him" killed the guard, and a shield "to protect herself from the wolf" went to the wolf.

The third pass found six smaller ones ("Thunderwave at the shutters to push them open" struck the wolf; "at the guard dog" struck the guard).

Each time the code had taken a name or a "them" in the line for the aim. Now whoever stands straight after the spell's name is the aim ("Cure Wounds on Bram", "Guiding Bolt at the wolf"), and nobody else; the hero must be the one who burns. Any other line keeps the old act, or is refused and the slot kept. 14 more tests in all, each seen to fail. Nobody has read the mends of the third pass. The price: "Cass heals herself", with nobody in the answer, is still refused.

### The outside reader's finds (31 December)

Four, each seen to fail in `MagicTests` before the mend. The replay of 115 saved casts (since 8 December) is the same with the old rule and the new.

- "Shatter on the lock while the guard looks away" struck the guard and began a fight. A person who is no foe is now struck only when the spell is cast at them, alone or in a list ("at the guard and Nan"), or when the act tells of no other aim. When the aim is a thing, the spell goes off at the thing. When nothing says at what, and the guard only stands by, it is refused and the slot is kept.
- "Burning Hands at the webs" with the caster alone in the answer was refused with "it needs something to aim at". It goes off now, if no foe is near. With a foe near it is still refused, as is one at "him", "the villagers" or anybody of the story.
- "Shield of Faith on Bram" with nobody, or the caster, in the answer fell on the caster. It is Bram's.
- "Cure Wounds on Bram" with the caster and Bram in the answer was refused. It heals Bram.

The price: a word for a person that code does not know ("at the blacksmith", with the caster alone in the answer) is taken for a thing, and the slot goes.

## 3. Right already

One slot for each cast, also on the page that starts a fight. Cantrips are free. A second Concentration spell ends the first. A fall to 0 and the clock end it. A short rest does not end Hex. A cast begun before a fight still stands in round 1. Healing by the dice, and refused for the dead and the absent. An unknown spell and an empty slot are refused with the true reason. Lay on Hands, Bardic Inspiration, Innate Sorcery and Magical Cunning do as they should.

No hero of level 1 to 5 has a detection spell. Divine Sense is the one feature that finds things. Code spends its use and the page tells what is felt; whether that lays a secret bare needs the model, and was not checked.

## 4. Decisions, worst first

1. ~~A ritual costs a slot~~ **Decided 31 Dec:** Speak with Animals, the one ritual that a hero is given, is free of a slot outside a fight and takes ten minutes (`CastSpell.castLanding`). In a fight it costs a slot.
2. **Bless, Guidance and Heroism last one minute, and most pages take longer.** Cast on the page before a fight, they are gone when it begins, and nothing tells the player so. True to the SRD. **Decided 31 Dec:** as it is, but the page says "Ysolde's Bless lasts a minute." (`Powers.lastsAMinute`; not on a round page).
3. **Hex or Hunter's Mark on a peaceful person whom the words name** starts no fight and angers nobody.
4. **Turn Undead and Divine Sense spend their use with no undead here** (a cut: creature types are not on the sheet, so code cannot tell).
5. **Long casting times do not move the clock** (Prayer of Healing: ten minutes), and no material has a cost. Both are cuts already.
6. **Lesser Restoration on somebody with no condition costs the slot.** A story may tell of a fever that the state does not hold, so it is not refused.
7. **A minute's spell that stands when a fight begins lasts the whole fight**, since it has no last round. Few fights last ten rounds.
