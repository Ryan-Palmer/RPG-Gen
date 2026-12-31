# One thing is one thing (#545)

27 December. Code alone: no question to the model, no prompt changed, no GPU. Found by the bug hunt of 27 December, fault 8.

## The fault

- **Made twice.** The Resolver cannot name the id of a person it makes on the same page. So it writes their thing twice: in `Carrying`, and as a `CreateItem` that lies "here" or is with somebody else. Code made both.
- **Their own gear, again.** `Carrying` names what the stat block gives them already: a bandit with two scimitars.
- **Inside a weapon.** "In Fenn's dagger" is what the Resolver writes when it means Fenn, or has no id for the one who has it. `Decide.holder` took any thing as a container.

## The rule

`Core/Rules/OneThing.fs`, run in `Resolve.attempt` on the answer's events after the rules have judged it. So it refuses no op and asks for no repair.

1. A thing that a new person carries and the answer also makes by itself (the same name) is one thing: theirs, with the look, kind and worth of the `CreateItem`.
2. It stays where it was made, and in nobody's hands, when nobody could carry it (a boat, a cart, a fire), or when the Beat or its description says that it fell.
3. One crate and two carriers is one crate. Weapons and armour are one each, and nobody loses one.
4. Left alone: a crate each with no `CreateItem`; a thing given to a hero by name; a pile of another size than the hands; and a name of which the one to go is spoken of by another op of the answer (handed over, broken, promised, or with something in it), so that no op names a thing that is gone.
5. The stat block's own gear, named again in `Carrying`, is not made again (`Decide.newNpc`).
6. A weapon or armour holds nothing (`Decide.inside`): the thing is with whoever has the weapon, or lies beside it. A dagger in a boot is fine.

## The count

`spikes/doubles-545/judge.fsx` applied every saved answer since 1 December that makes or moves a thing or makes a person (11,355 different answers, first and kept) in both builds. `compare.mjs` puts them side by side.

| Answers | v2 | With the rule |
|---|---|---|
| A thing made by itself and carried too, more often than there are carriers or pieces | 748 | **35** |
| One person made with the same thing twice | 140 | 13 |
| A new thing inside a hero's or foe's weapon or armour (by its name) | 139 | 3, all in plain gear with a weapon's name |
| An op refused or dropped that was not before, or the other way round | | **0** |
| A thing gone altogether | | **0** |

946 answers change; the other 10,409 give the same events. The hunt's 518 counted pages and left out weapons and armour; this counts answers and has them.

**The 35 that stay:** given to a hero by name or into their pack, spellbook or lantern (about 21); piles ("Oars x2" and one man); the three scouts' weapons. **The 13:** the answer itself makes the thing twice over in the same hands.

## The harm

**The holder is wrong in about 20 of the 705 doubles (3%).** The saved page shows the thing beside the person, and the state now has it with them: a nugget that slips from a man's hand, a helmet in the rubble, a crate next to a dockworker. Only the page says so, and it is written after the ops; the Resolver itself had said "carrying". v2 has it in both places. The storyteller is told that the thing exists, not who has it, so new pages will do the same.

What that costs, counted on later saved pages (`later.fsx`): of 696 copies that the rule takes away, a later page gave that very copy to a hero **9** times.

- In 7 the person was in the same place, and in 1 they were dead: the hero gets the thing, from them. No rule asks for a roll to take it.
- In **1** the person was elsewhere, so the op would be refused: a walking stick in a cave (`compass-cave-heldout/1`, page 9).

**No thing is taken away that was honestly a second one: 0 found.** I read the doubles by eye, one reader, not blind: samples of each shape, every one with a hero, several carriers or a pile, and all 138 (of 705) whose page has a word such as "drops", "lies" or "beside".

- In 12 answers a hero has one thing fewer. I read all 12 pages: a new person has it in each (a keeper's keys, a watchman's halberd, a thief's sack). v2 had it inside a hero's dagger or shield.
- In 1 a hero has one more: a map made "in Fenn's dagger", which he then put down. v2 left the map in the dagger; now Fenn has it.
- One rule was left out because it did harm: a loose scimitar beside a bandit who has one by his stat block. In `bell-bandits` he had just dropped it.

What somebody wears or wields is never taken from them, nor made plain gear. On all saved pages no worn thing is missing after the rule.

## Checks

An outside review (27 December) found that a key made "here", carried by a new keeper and handed to Mira by the same answer, was lost to her. Cured by rule 4. On the 11,355 saved answers nothing is newly broken: every event names a thing that is there, and `Invariants.check` finds nothing new. None of them had the fault, so all 713 gains stay.

Four test projects pass (`OneThingTests`, `OneThingPageTests` are new). Both recordings replay as they are. The 19 offline `--check` lists I ran (ten `exploits` sets and nine other commands) print the same in both builds. No story was played with it.

## Not done

- A thing put into another plain thing that cannot hold it: about 45 papers and sacks "in" Fenn's spellbook.
- One boat that two men "carry", with no `CreateItem`: two boats. Code cannot tell it from a crate each.

## A thing that code gave somebody in a fight (#565, 28 December)

A person with no weapon takes up a thing as a fight begins (#442). Code makes it before the answer is asked for, and the answer can make it once more.
On 2 of the 7 different saved pages where code made such a thing it did, both times in the hands of the same person, on a round of the fight.

**The rule:** on a round, a `CreateItem` that puts one thing into the hands of a person who already fights with a thing of that name is left out. Nothing is refused and no
repair is asked for. One "here", one for somebody else or one of another name is made as before: nothing says that it is the same.

**Marks, set before the build:** 2 of 2 are left out; of all other things asked for on the saved rounds none is, or each one that is gets read; the recordings replay.

**Built** (`Arms.dropMade`; `spikes/act-lost-564/own-thing.fsx`): of 131 things asked for on 4,175 different saved rounds it leaves out 3: the two, and a cosh that the answer made
again on the round after the enforcer took one up. All three were read and are the same thing twice. Tests and recordings pass.

## A thing named by an id (the rehearsal, 31 December)

The Resolver also writes an id where a name belongs: `Carrying: ["barnaby-rope"]`. The player read "barnaby-rope" on the ground, in a shop and on the sheets, and the rule above missed the "Messenger's Satchel" beside the "messenger-satchel".

**The rule**, in the same place, on the events. The thing's id stays, so no op of the answer loses what it names.

1. What a new person carries under an id takes the name of a thing that the answer makes by itself, when all their words are equal but for an article and the "s" of an owner, and no more people carry one than are made. In another order only when the made name has an owner. A thing made with the very name comes first. The rule above then makes them one.
2. Every name that is still an id is written in words (`Slug.toWords`, as `Decide` does for a made thing): "barnaby rope", "healer's kit". It gives the same id as before, so the rules that look a thing up by its id's words find it as before.
3. Somebody of the story who comes again does not get a thing a second time that they have: "ferryman-s-bundle" is the Ferryman's Bundle in their hands. (`Decide.comesInstead` compares by `Names.nameKey`, for which "'s" and "-s-" differ.)

**The count** (`spikes/rehearsal-things/count.fsx`, 9,738 different pages of the runs since 27 December, old rule and new on the same events): names that are ids 169 -> 0; 141 pages change; 35 doubles on 33 pages go. No hero has a thing more or fewer, and no invariant is newly broken.

**An outside review** (code only) turned down a first version that left out the owner and the number ("Rope"). A lantern on a table became Ann's; of two cell keys the guard got the wrong one; a scimitar in a rack went to a new bandit; the arc no longer knew "Captain Voss's Seal" by its name. The first three are tests now, and the fourth cannot happen: the name keeps its words.

**A second review** of the smaller rule found three more, all tests now: two guards with a "guard-lantern" each lost one to the lantern on the table; "lamp-oil" became the Oil Lamp; and point 3, which 3 of the saved pages could meet.

**What changes with the names:** `Srd.listed` knows "Light Crossbow" and not "light-crossbow". So such plain gear now has its list price at a counter (12 gold for the crossbow, not 1), as it always had when the answer wrote the name properly. "Crossbow Bolts" now sell by the lot of 20, so a single one does not sell.

**What stays:** a hero who buys the "Messenger's Satchel" from its owner, where the answer makes a "messenger-satchel" for the hero, gets a copy (`ShopSlip.theirOwn`, by the same `nameKey`). "barnaby-rope" and "hempen rope" on one page are still two ropes. Only their SRD key is equal, and a second rope may well lie there.
