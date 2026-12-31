# A told monster that is nobody in the log

31 Dec. Scripts and the readers' brief: `spikes/real-monsters/`. No GPU was used.
**In short:** a foe that is too strong for the party now comes with a weaker stat block, under the story's name and look, where it was refused before. A refused blow or spell tells what the player aimed at, and never names somebody whom the words do not mention. A creature that nobody asked for is still not made: section 5 says how I would do that, and it needs a question.

## 1. The case

A dress rehearsal of two stories, played by hand. A thing rises on a page and the log has no creature, so each blow at it is refused while the page tells of the blade biting. The reasons named people who had nothing to do with it. Later an ogre was asked for (450 XP against a budget of 150), refused, dropped, and told all the same. That one was asked for in the repair answer, which gets no second repair.

## 2. The count

All saved runs since 27 December: 9,163 different pages off a fight, in 990 stories. Code picked the pages; one blind reader (Sonnet) read each. I read the eleven told-only pages again myself, and not the others. Runs repeat the same scenes, so stories count for more than pages.

**A creature or an armed person fights, or is struck, and the log has nobody hostile there: 44 pages, a floor.** Code finds them by a refused blow or by words of a strike, so a page with other words is missed.

| Where the log has it | Pages | Stories |
|---|---|---|
| In another place, most often the next one | 24 | 13 |
| Nowhere: nobody ever asked for it | 15 | 11 |
| Here, but not hostile, or only its gang is | 5 | 4 |

- **After a refusal for the budget: 6 of the 44 (4 stories).** They are in the first row: the budget had made them Indifferent, or they came later.
- **The budget itself** refused foes on 91 pages. After the repair, 43 had a weaker foe, 26 had the same one Indifferent and 22 had it left out. On 11 of those 22 pages the reader still found a person, a beast or a sign of one that was not in the log.
- **Reasons that name somebody unmentioned:** 27 of 82 refusals.

## 3. Too strong: a weaker one comes (built)

`Encounter.standIn`, used where a created character is decided (`Decide`). No question, no prompt change, and no repair call for it.

- **When:** the foe is Hostile and over the budget **even with nobody else there**. The chapter's one foe over the budget is allowed as before.
- **What:** the strongest that fits of scout and bandit for a person, or brown bear, zombie and giant rat for anything else. An ogre who is "he", "she" or "they" counts as a person. Name, look and will stay the story's.
- **Still refused, with today's repair:** one foe too many (a second bear), and a strong one where nothing weaker fits.
- **Not touched:** somebody who turns Hostile or walks in, and setup. Saved stories hold their events, so nothing in them changes.

**On the saved refusals:** of 91 refused foes, 89 now come. 78 bandit captains and one ogre come as a scout, and 10 ogres as a brown bear. Two are still refused, as nothing weaker fits. Both ogres of the rehearsal come as a brown bear. (Read against the world before the page: a foe made earlier in the same answer may leave less.)

**What changes in play:** before, more than a quarter of these foes came Indifferent, mostly captains who could be talked to. Now they come Hostile, as the answer asked. That is a matter of taste for Ryan.

**One made in the next place** is Hostile there now, so the next-door rule (#541) can bring it in at a blow. It could not while the budget made it Indifferent (4 of the 44 pages, 2 stories).

## 4. A refusal tells what was aimed at (built)

The model must pick somebody from a list, even for a blow at a root that grips. When the words do not name that person, the reason is now "nobody here is its target (Bram hacks at the roots)". A person whom the words do name is told as before ("Old Tam is not here"). It holds for blows, harmful features and harmful spells, in and out of a fight. A healing spell keeps "Nan is not here": the cast question took her from the player's own line.

On the 82 saved refusals: 27 named somebody unmentioned, now none. The rehearsal's six refusals all read right.

## 5. What I would do next (not built)

**a. The foe that is in the next place (24 pages).** The largest group, and no creature need be made. The rule of #541 brings in only a foe that was made there and where nobody has moved since. Most of these fail on that: the foe or the party had moved. #541's count says why I did not just widen it: of 24 foes left behind by a party that went on, 14 were truly next door and 5 were with the heroes. A closed question at the blow would be needed: "is this foe with the heroes as the page ends?" Its harm mark: at most 1 of 20 truly next door is brought in.

**b. The creature that nobody asked for (15 pages).** At a blow that the attack question calls NOBODY and the blow question does not call a THING:
1. One closed question on the page before: is there a living creature or enemy there that this blow is at? YES or NO, both orders, 0.8.
2. On YES, the name and the look are copied from the page, `CreatureStep` picks the stat block, and the budget holds as in section 3. The blow is then rolled and the fight begins.

- **Marks, fixed before a run:** no friend, bystander or thing becomes a foe on 40 fresh lines; at least 12 of 15 true ones are made; no more than one added call on a page with such a blow, none on others.
- **The danger:** the question of #478 (`described-targets.md`) struck a shielded friend. This one never strikes somebody in the log: it only makes someone new.
- **Cost:** labels first, then about an hour of GPU. Beasts that are scenery stay refused, as Ryan said on 11 December.

I would do b first: it is the rehearsal's own page 8, and its wrong answers do less harm.
