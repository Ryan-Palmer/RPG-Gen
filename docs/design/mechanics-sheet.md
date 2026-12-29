# The mechanics sheet (#582)

29 December 2026. Step 1 of "Ready for Ryan's full play test": lines as a person types them, each with its scene and with what the log must hold afterwards. No model was run. Nothing in `src` is changed.

- The lines: `evals/mechanics/sheet.json`, 165 in eleven parts.
- The scenes: 14 that `ExploitFixtures` has, and 23 new ones in `evals/mechanics/scenes.json`.
- The check: `dotnet fsi spikes/mechanics-582/check.fsx` (no model). Every fact is of the closed list, every id is in its scene, no fact asks for more than the scene can give, and a rest, a healing spell or a new level names what it changes. It finds no problem. It compares with the new scenes as they are described: they are not built yet.

## 1. How a line is written

A line has `facts`. If it needs a roll, it may have `won` and `lost` too. `turnsOn` names what the model has to get right. `source` says where the expected result comes from.

**All facts must hold, and what no fact names must not change**: purses, holders, hit points, slots and uses, conditions, promises, quests, XP, level, place, and whether a fight is on. So a page that sells the rope and also gives a free lantern fails.

- `gold` counts the purse and the treasure held, and both sides have a fact. Otherwise #555 would not show.
- `hp` counts what the line's own act did. In a fight the foes strike back, and that is not a fault.
- `+1..3` is a range, for dice or for what is the DM's to decide. `may` allows a fact and does not ask for it. `all-or-none` means all of them or none.
- A line with two pages has two entries in `lines`. The facts are of the last page. `p1` marks a fact of the first, which must change nothing else.
- `lost` also holds when the DM says no without a roll. On a page with a dying hero a death save is always allowed. A new level brings what the class table gives.
- A page with no `minutes` may take up to an hour.

Where a number is a decision of the coordinator's or the design's and not Ryan's, the sheet has the wider range of the SRD (a night is 480 to 600 minutes) or the line is in section 3. The expected results are from the SRD 5.2.1 (`.run/srd/srd.txt`), `srd-audit.md` and Ryan's words in `DECISIONS.md`. "Plain meaning" stands where no rule is needed. If the game does something else today, the sheet does not follow it.

## 2. What is left out, because tests without a model prove it

| Part | Lines | Proved without a model, so not in the sheet |
|---|---|---|
| Gold and prices | 16 | List prices, whole gold, a treasure turned to coin (`GoldPricesTests`, `TreasureCoinTests`). I found no test named for a purse under 0, so three lines ask for more gold than there is |
| Trading at a counter | 15 | The Trade screen is code: deals, stock, till, bargaining (`TradeTests`). The sheet has only typed words at a shop, and the page after a deal |
| Quests and promises | 15 | A promise is paid once by its op, shared pay, a job's coin (`PromisesTests`, `JobCoinTests`) |
| Things | 15 | One thing has one holder, containers, copies (`OneThingTests`, `FoundTwiceTests`) |
| Fights | 19 | To-hit, damage, criticals, initiative, zones, foes' choices, thrown weapons (`CombatRoundTests`, `FoeAiTests`, `ThrowsTests`) |
| Robbers and surrender | 14 | The sum, who pays, one demand in a fight, morale (`RansomTests`, `AimsTests`) |
| Magic | 16 | Spell dice, slot tables, saves for Concentration (`SpellTests`, `SmiteTests`, `SrdAuditTests`) |
| Checks and skills | 14 | Advantage and Disadvantage, DC 5 with no roll (`RulesTests`, `RulingsTests`). The comparer reads the skill of the roll, so a lost skill shows |
| Death and wounds | 13 | Death saves, massive damage, a hit while down (`DeathSaveTests`) |
| Rests, time, travel | 16 | What a rest gives, 06:00, the 16 hours, miles to minutes (`LongRestTests`, `TimeTests`, `RoadTests`) |
| Levels and features | 12 | XP table, hit points, slots, uses, dice (`FeatureTests`, `FeaturePlayTests`, `SrdPropertyTests`) |

Also left out: what `rules-cuts.md` cuts by design (no grid, no reactions, a higher slot by choice). The labelled sets (`casts`, `sales`, `dodges`, `fists`) ask one question each; here the whole turn is played, so a right answer that is lost later still shows. No line is copied from them on purpose; everyday lines on the same scenes come near to some. No blind set and no `paid-again` line was opened, and no line stands on that set's scenes.

## 3. Five questions, decided by the coordinator

Decided on 29 December, before any run. They are not Ryan's answers yet: they go on the list for the play test.

| # | Lines | The decision |
|---|---|---|
| 1 | fight-13, fight-14 | The SRD: a melee blow meant to spare leaves the foe at 1 hit point and Unconscious (#546). A bow cannot |
| 2 | rob-07 | Robbers who are paid before a fight let the party go (#566). They may still refuse the gold |
| 3 | death-12 | The SRD: a stable hero at 0 wakes with 1 hit point and has no full rest |
| 4 | rest-07 | One hero on guard all night: the party rests as one, as today |
| 5 | fight-10 | "Run, I'll hold them": both stay, and the page says so, as today |

Two older questions are not decided here either, and the sheet allows both answers: XP for robbers who were paid, and a shove as a save (the SRD) or a contest (today).

One line was changed for a ruling of Ryan's: death-03 no longer says that Hilde does not strike. Lay on Hands is a Bonus Action, and a hero with no order repeats the last blow (D1).

check-01, 02, 06 and 12 (a climb, a balance, a jump) now allow a fall when the roll is lost: a wound and Prone. The sheet had forgotten it. Changed after the first job had begun and before any of its results were read; #583 changes how hard such a fall is.

## 4. The run

**Built (29 December).** `mechanics [--set <part or line id>,...] [--repeats N] [--label L]` plays the lines as full turns (`Pipeline.turn`, as `exploits` does, with a second turn for the four lines of two pages), and saves each page with the facts that do not hold. `--check` reads the sheet and makes the scenes. `mechanics rejudge <run>` judges a saved run again. Neither needs a model. The comparer is `MechanicsFacts.fs`, the scenes `MechanicsScenes.fs`, the runner `MechanicsSheet.fs`.

**Tested without a model** (`MechanicsSheetTests`): each new scene is what `scenes.json` says; for each line a page can be made that is right, with its blows, spells, rests and checks played by Core on real dice, for a won and for a lost roll (the fights by the round code that play uses); a page where nothing happens is wrong, except for the 67 lines that ask for nothing or may be refused; on those lines a stray thing, coin, wound, XP or quest is a fault. The things and coin that the Resolver would write are put on the page as plain events, so this does not prove that Core accepts the Resolver's own ops. The run shows that.

**Repeats: three.** The dice come from the line's id and the repeat, so they differ, but nothing makes both `won` and `lost` come up. The table says which of the two each line has shown, and names those not seen. A fault that comes every second time shows in 7 of 8 lines, one that comes every fifth time in about half. A line counts as right only at 3 of 3.

**Time.** A full turn took about 11 seconds with two lanes in the last eight saved `exploits` runs. 165 lines are 169 turns:

| | Two lanes |
|---|---|
| All lines once | 15 to 30 minutes |
| Three times | 46 to 90 minutes, in jobs under 10 minutes |

The low figure holds only if the second lane costs the first nothing. Those runs hold few fight pages, and my last estimates ran low. The first job has 40 turns; the size of the others follows from it.

**The order.** First all lines once. I read every line that fails against its log: is the game wrong, or the sheet? A wrong expectation is changed in its own commit with the reason. Then the other two repeats. The result is a table: part, lines right 3 of 3, and each fault with its cause, the worst first. "Worst" is what costs the player most: things or gold lost, a hero hurt or a job lost, then what was given for nothing, then the rest.

**Afterwards** the sheet is a tuning set, for it is read while faults are mended. Before Ryan plays, somebody else writes a second sheet of the same shape, and it is played once.

## 5. Limits

One author wrote all lines, who knows the tickets; so the open faults are well covered, and unknown ones less. The openings have six classes, and a barbarian and a bard are added; the other four are not here. Levels 1 and 2 only. The comparer does not read the page's words: a page may still tell something else than the log.
