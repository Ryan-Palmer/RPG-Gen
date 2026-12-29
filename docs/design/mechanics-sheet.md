# The mechanics sheet (#582)

29 December 2026. Step 1 of "Ready for Ryan's full play test": lines as a person types them, each with its scene and with what the log must hold afterwards. No model was run. Nothing in `src` is changed.

- The lines: `evals/mechanics/sheet.json`, 165 in eleven parts.
- The scenes: 16 that `ExploitFixtures` has, and 22 new ones in `evals/mechanics/scenes.json`.
- The check: `dotnet fsi spikes/mechanics-582/check.fsx` (no model). Every fact is of the closed list, every id is in its scene, and no fact asks for more than the scene can give. It finds no problem.

## 1. How a line is written

A line has `facts`. If it needs a roll, it may have `won` and `lost` too. `turnsOn` names what the model has to get right. `source` says where the expected result comes from.

**All facts must hold, and what no fact names must not change**: purses, holders, hit points, slots and uses, conditions, promises, quests, XP, level, place, and whether a fight is on. So a page that sells the rope and also gives a free lantern fails.

- `gold` counts the purse and the treasure held, and both sides have a fact. Otherwise #555 would not show.
- `hp` counts what the line's own act did. In a fight the foes strike back, and that is not a fault.
- `+1..3` is a range, for dice or for what is the DM's to decide. `may` allows a fact and does not ask for it. `all-or-none` means all of them or none.
- A line with two pages has two entries in `lines`. The facts are of the last page. `p1` marks a fact of the first, which must change nothing else.
- A page with no `minutes` may take up to an hour.

The expected results are from the SRD 5.2.1 (`.run/srd/srd.txt`), `srd-audit.md` and Ryan's words in `DECISIONS.md`. "Plain meaning" stands where no rule is needed. If the game does something else today, the sheet does not follow it.

## 2. What is left out, because tests without a model prove it

| Part | Lines | Proved without a model, so not in the sheet |
|---|---|---|
| Gold and prices | 16 | List prices, whole gold, a purse never under 0 (`GoldPricesTests`, `TreasureCoinTests`) |
| Trading at a counter | 15 | The Trade screen is code: deals, stock, till, bargaining (`TradeTests`). The sheet has only typed words at a shop, and the page after a deal |
| Quests and promises | 15 | A promise is paid once by its op, shared pay, a job's coin (`PromisesTests`, `JobCoinTests`) |
| Things | 15 | One thing has one holder, containers, copies (`OneThingTests`, `FoundTwiceTests`) |
| Fights | 19 | To-hit, damage, criticals, initiative, zones, foes' choices, thrown weapons (`CombatRoundTests`, `FoeAiTests`, `ThrowsTests`) |
| Robbers and surrender | 14 | The sum, who pays, one demand in a fight, morale (`RansomTests`, `AimsTests`) |
| Magic | 16 | Spell dice, slot tables, saves for Concentration (`SpellTests`, `SmiteTests`, `SrdAuditTests`) |
| Checks and skills | 14 | Modifiers, Expertise, Advantage, DC 5 with no roll (`RulesTests`, `SrdPropertyTests`) |
| Death and wounds | 13 | Death saves, massive damage, a hit while down (`DeathSaveTests`) |
| Rests, time, travel | 16 | What a rest gives, 06:00, the 16 hours, miles to minutes (`LongRestTests`, `TimeTests`, `RoadTests`) |
| Levels and features | 12 | XP table, hit points, slots, uses, dice (`FeatureTests`, `FeaturePlayTests`, `SrdPropertyTests`) |

Also left out: what `rules-cuts.md` cuts by design (no grid, no reactions, a higher slot by choice). The labelled sets (`casts`, `sales`, `dodges`, `fists`) ask one question each; here the whole turn is played, so a right answer that is lost later still shows. No line is copied from them, and no blind set was opened.

## 3. Four lines need a word from Ryan

The sheet has the SRD's answer. Until Ryan decides, these are counted apart.

| # | Lines | The question |
|---|---|---|
| 1 | fight-13, fight-14 | May a hero knock a foe out with the last blow (SRD: yes, a melee blow leaves 1 hit point)? Today the last blow always kills (#546) |
| 2 | rob-07 | Do robbers who take gold before a fight let the party go (#566)? |
| 3 | death-12 | A hero at 0 and stable sleeps through the night. SRD: they wake with 1 hit point, with no full rest. Today: full |
| 4 | rest-07 | One hero guards all night. SRD: that hero has no long rest. Today the party rests as one |

## 4. The run

**One comparer, no second runner.** `Exploits.run` already plays a line as a full turn on a page 0, and saves the page and the seconds. Its labels cannot carry this sheet: one true label is enough there, and none speaks of slots, time, a holder or "nothing else". To build:

1. The comparer: the world before, the world after and the page in, the facts that do not hold out.
2. The 22 scenes, as fixtures. Ten of them begin in a fight, by Core's own events.
3. A command on `Exploits.run`, with a second turn for the three lines of two pages.

**The comparer is tested first, without a model.** For each line a page with the right events must pass and a page where nothing happens must fail, unless the line expects nothing. If Core refuses the right events, that is a fault found before any GPU.

**Repeats: three.** One with high dice, one with low dice, one as they fall, so that `won` and `lost` are both seen. A fault that comes every second time shows in 7 of 8 lines, one that comes every fifth time in about half. A line counts as right only at 3 of 3.

**Time.** A full turn took about 11 seconds with two lanes in the last eight saved `exploits` runs. 165 lines are 168 turns:

| | Two lanes |
|---|---|
| All lines once | about 15 minutes |
| Three times | about 46 minutes, as six jobs under 10 minutes |

Those runs hold few fight pages, so fights may take longer. The first job shows it.

**The order.** First all lines once. I read every line that fails against its log: is the game wrong, or the sheet? A wrong expectation is changed in its own commit with the reason. Then the other two repeats. The result is a table: part, lines right 3 of 3, and each fault with its cause, the worst first. "Worst" is what costs the player most: things or gold lost, a hero hurt or a job lost, then what was given for nothing, then the rest.

**Afterwards** the sheet is a tuning set, for it is read while faults are mended. Before Ryan plays, somebody else writes a second sheet of the same shape, and it is played once.

## 5. Limits

One author wrote all lines, who knows the tickets; so the open faults are well covered, and unknown ones less. The openings have six classes, and a barbarian and a bard are added; the other four are not here. Levels 1 and 2 only. The comparer does not read the page's words: a page may still tell something else than the log.
