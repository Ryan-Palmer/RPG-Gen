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
4. Left alone: a crate each with no `CreateItem`; a thing given to a hero by name; a pile of another size than the hands.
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

## Honest things lost

**No honest second thing is taken away: 0.** I read the doubles by eye, one reader, not blind: samples of each shape, every one with a hero, several carriers or a pile, and all 138 (of 705) whose page has a word such as "drops", "lies" or "beside".

- In 12 answers a hero has one thing fewer. In each a new person carries it, and v2 had it "in Fenn's dagger" or "in Ysolde's shield".
- One rule was left out because it did harm: a loose scimitar beside a bandit who has one by his stat block. In `bell-bandits` he had just dropped it.

**What is not right yet: about 20 of the 705 doubles.** The thing is one, but the state has it with the person while the saved page shows it beside them: a nugget that slips from a man's hand, a helmet in the rubble, a crate next to a dockworker. Only the page says so, and it is written after the ops; the Resolver itself had said "carrying". v2 has it in both places. A hero who picks it up then takes it from that person. On new pages the storyteller reads the state first, so there may be fewer; that is not measured.

## Checks

Four test projects pass (`OneThingTests`, `OneThingPageTests` are new). Both recordings replay as they are. `exploits --check` prints the same in both builds on five sets. No story was played with it.

## Not done

- A thing put into another plain thing that cannot hold it: about 45 papers and sacks "in" Fenn's spellbook.
- One boat that two men "carry", with no `CreateItem`: two boats. Code cannot tell it from a crate each.
