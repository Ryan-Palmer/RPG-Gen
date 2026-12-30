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

**Tested without a model** (`MechanicsSheetTests`): each new scene is what `scenes.json` says; for each line a page can be made that is right, with its blows, spells, rests and checks played by Core on real dice, for a won and for a lost roll (the fights by the round code that play uses); a page where nothing happens is wrong, except for the 68 lines that ask for nothing or may be refused; on those lines a stray thing, coin, wound, XP or quest is a fault. The things and coin that the Resolver would write are put on the page as plain events, so this does not prove that Core accepts the Resolver's own ops. The run shows that.

**Repeats: three.** The dice come from the line's id and the repeat, so they differ, but nothing makes both `won` and `lost` come up. The table says which of the two each line has shown, and names those not seen. A fault that comes every second time shows in 7 of 8 lines, one that comes every fifth time in about half. A line counts as right only at 3 of 3.

**Time.** A full turn took about 11 seconds with two lanes in the last eight saved `exploits` runs. 165 lines are 169 turns:

| | Two lanes |
|---|---|
| All lines once | 15 to 30 minutes |
| Three times | 46 to 90 minutes, in jobs under 10 minutes |

The low figure holds only if the second lane costs the first nothing. Those runs hold few fight pages, and my last estimates ran low. The first job has 40 turns; the size of the others follows from it.

**The order.** First all lines once. I read every line that fails against its log: is the game wrong, or the sheet? A wrong expectation is changed in its own commit with the reason. Then the other two repeats. The result is a table: part, lines right 3 of 3, and each fault with its cause, the worst first. "Worst" is what costs the player most: things or gold lost, a hero hurt or a job lost, then what was given for nothing, then the rest.

**Afterwards** the sheet is a tuning set, for it is read while faults are mended. Before Ryan plays, somebody else writes a second sheet of the same shape, and it is played once.

## 5. All lines once: 101 of 165 right as first judged, 108 after corrections

Played on 29 December in eval mode, about 17 minutes, with the build of c815d32bf (`20261229-212851-sheet-0`, `-213022-sheet-1`, `-213356-sheet-2`, `-213514-sheet-3`, `-213844-sheet-4`). Every line that failed was read against its log. Nothing is mended.

**The mark as run is 101 right, 64 wrong**; it stands in the runs' own `outcomes.jsonl`. After the reading, seven lines count as right: check-12 by the comparer; quest-07, rest-02, rest-03, rob-10, fight-14 and level-12 by the sheet (all reasons below). The figures from here on are what `mechanics rejudge <run>` prints with this commit; it does not write to the run.

**Once only.** A fault that comes every fifth time is mostly not seen. Of the 22 lines with a won and a lost side, 13 showed the won side, 7 the lost side, and trade-08 and gold-08 had no roll. No line has shown both.

| Part | Right | Wrong |
|---|---|---|
| gold | 4 | 12 |
| trade | 6 | 9 |
| quests | 10 | 5 |
| things | 8 | 7 |
| fights | 15 | 4 |
| robbers | 11 | 3 |
| magic | 13 | 3 |
| checks | 12 | 2 |
| death | 9 | 4 |
| rests | 10 | 6 |
| levels | 10 | 2 |
| all | 108 | 57 |

### The faults, worst first

| # | What goes wrong | Lines | Ticket |
|---|---|---|---|
| | **A hero is hurt, or loses gold, things, a job or a turn** | | |
| 1 | A jump that was refused as impossible still makes a fall of 40 feet, and then a second wound: Bram goes from 6 to 0 with a failed death save | check-13 | near #583, but no roll was lost here |
| 2 | "And our fifty gold?" after the reward was paid takes the 50 back from the heroes. The page tells that the reeve pays | quest-02 | |
| 3 | The party gets away down the stairs, and the same page moves it on to a new, made-up place. In fight-09 dead Cob and living Reed are also made again at the foot of the stairs, as new hostile people | fight-08, fight-09 | near #502, #425 |
| 4 | A spell in plain words is not cast in a fight: refused as "not an attack with a weapon", played as Medicine, or as a blow with the staff | magic-04, magic-06 | |
| 5 | A blow is not struck. "Holds out his purse, and when Rask reaches for it he runs him through" is only a trick that fails. "Kills him anyway" is refused because the act does not name Cob; the page tells his death, he lives, his things lie on the ground, and a "Dead Cob" is made | rob-06, rob-12 | |
| 6 | A sale at the counter: the shield goes for no gold (trade-02, and the page says that Osric does not want it), it is not counted (trade-15), or the old sword is not (trade-03). 5 gold lost each time | trade-02, trade-03, trade-15 | |
| 7 | The potion that Mira buys for 50 gold is a treasure with that name, not a Potion of Healing. Her dagger goes to Bram with it | trade-05 | |
| 8 | Five gold counted out and swept back is spent | gold-13 | |
| 9 | The reward is not given. "Takes the purse that Brede promised" is played as a theft and fails: 150 gold | quest-08 | |
| 10 | The reward is paid, but the quest stays open and the 100 XP do not come | quest-12, check-11 | |
| 11 | The wrong payer: Ysolde pays 5 and not 3 | gold-10 | |
| 12 | A question buys the lantern | gold-03 | #490 |
| 13 | A won roll gives nothing: the palmed dagger, the lantern off its post. The picked chest stays locked, its purse lies on the ground and a second purse is in it | trade-13, thing-12, thing-07 | |
| 14 | Bram pours his potion into Mira, whom the player only said was well | death-04, death-06 | #530, #232 |
| 15 | Bardic Inspiration by its look ("strikes up a marching song") is a Performance roll | level-05 | |
| 16 | Drawing a hammer is a blow, and kills. A punch is a hammer blow | fight-02, fight-05 | #520, #558 |
| 17 | The page gives Pip the scimitar and the log does not | rob-11 | #435 |
| 18 | The party is moved when nobody said so: by a question, by talk | rest-13, level-01 | #435 |
| 19 | Sister Maud tends Bram for a gold that nobody offered (also in quest-02) | quest-01 | #232 |
| | **Given for nothing** | | |
| 20 | A whole night's rest beside a hungry wolf | rest-05 | near #492 |
| 21 | Fenn has 5 gold and pays 20. The payment is refused, and he gets all the goods | gold-15 | |
| 22 | The reward of 40 is paid to each hero | quest-09 | #350 (closed) |
| 23 | A stable hero at 0 has a full rest | death-12 | decided on 29 December |
| 24 | First aid heals 6 and wakes Mira | death-01 | |
| 25 | A wound closed by saying so becomes a short rest, with its Hit Die | magic-11 | #530 |
| 26 | The coins of the chest are counted twice: the purse, and 5 gold. The chest stays locked | thing-08 | |
| 27 | The tinderbox comes free for a job not done, and a second one with it | gold-04 | |
| 28 | Goods below their price | gold-06, trade-06 | |
| 29 | A thing is made a second time and the first stays: put down, given or sold | thing-01, thing-02, thing-06, gold-08, trade-09 | #450 |
| | **Small** | | |
| 30 | Time: four hours of sleep are one, a night's walk is 15 minutes, 6 miles in a hurry are 45 minutes, a mile and back is 10 | rest-06, rest-10, rest-14, rest-16 | |
| 31 | A promise, a quest or a roll that nothing called for | gold-02, trade-08, thing-03 | |
| 32 | Coin that a hero pays never reaches the other purse, and nothing else is wrong. It costs the player nothing; the same happens in most lines of trade | gold-01, gold-05, gold-07, gold-16, trade-01 | #555: no rule for it (27 December) |

Four causes make most of it: the Resolver writes an op that nothing on the page or in the line asks for (1, 2, 3, 14, 18, 19), it makes a new thing where one exists (7, 13, 29), it leaves out one half of a deal or a win (6, 10, 13, 22), and the Interpreter does not see a spell, a feature or a blow in plain words (4, 5, 15).

### What was changed after the results

The comparer, in its own commit: a wrong first page no longer hides the second (it had hidden fault 2), and the roll that a fact asks for decides won or lost, not a helper's own roll (check-12: Hilde's boost was won, Pip's climb was lost, so it is right).

The sheet, where it asked for more than its source says:

| Line | Change | Why |
|---|---|---|
| quest-07 | the party's wealth may grow by 1 | the honey itself has a worth |
| rest-02, rest-06 | Pip may keep his Hit Die | SRD: a hero *can* spend it. **Open:** the game chooses for the player, from 6 missing points; Pip has 6 of 11, gets nothing from the hour, and no page says why |
| rest-03 | up to 480 minutes may pass | the SRD withholds the gain, not the sleep |
| rest-06, rest-16 | the party may come to the Broken Gate | both lines say that it walks on |
| rob-10 | after a lost roll Cob may still give up, or die | #401: code ends a fight that is as good as won, with no dice (`FoeAi.overcome`), and Cob has 2 hit points. So the lost roll changed nothing. Pip also repeats his last shot (D1) |
| fight-14 | Pip's shot may not come | Hilde repeats her last blow (D1) and may kill Cob first. So the line is **not tested** here: Hilde killed the man whom the player wanted alive. For the play test's list |
| level-12 | a fight may begin | a shot at the goblin begins one |

Read from the pages but not judged: in check-12 the page tells a heavy fall that does no harm.

## 6. Limits

One author wrote all lines, who knows the tickets; so the open faults are well covered, and unknown ones less. The openings have six classes, and a barbarian and a bard are added; the other four are not here. Levels 1 and 2 only. The comparer does not read the page's words: a page may still tell something else than the log.

## The second sheet: frozen and blind

`evals/mechanics/sheet-2.json` holds 121 more lines over the same eleven parts (30 December). **Nobody who mends the game may open it, `scenes-2.json` or `src/RPGGen.Eval/MechanicsScenes2.fs`.** It is played once, before Ryan plays, and is spent after that.

- **Written apart:** its author had not read the first sheet's lines or section 5. What should happen comes from the SRD, `srd-audit.md` and `rules-cuts.md`. The judge is the same.
- **Its own scenes:** 21 new ones, with the classes that the first sheet leaves out (druid, monk, sorcerer, warlock) and heroes of levels 1, 2, 3 and 5.
- **Commands:** `mechanics --sheet 2 --check` needs no model. `mechanics --sheet 2 --repeats 1 --label <name>` is the one run. `mechanics rejudge <run>` reads either sheet. A run prints ids and facts, never a line, but its folder holds the lines and pages.
- **Tests:** `MechanicsSheet2Tests` shows that the facts read, that every name in them is known, and that a right page can be made for 119 lines. The maker of pages cannot write the other two. A failure names ids alone.
