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

## 6. The noise floor: three passes, before any mend

Passes 2 and 3 were played in the night of 29 December (`20261229-225708-sheet-floor`, repeats 2 and 3, other dice). **The first pass had an older build** (c815d32bf; the others f40756f6b, which has other work merged), so a difference from pass 1 may be the build and not chance.

| | Pass 1 | Pass 2 | Pass 3 |
|---|---|---|---|
| Right of 165, as first judged | 101 | 106 | 105 |
| Right after all corrections | 108 | 109 | 106 |

(Passes 2 and 3 were first judged by the sheet as section 5 left it.) 90 lines were right in all three passes. 41 were wrong in all three, 15 in two, 19 in one. So one pass gives the size of the whole, but not which line fails: **a mend shows only over three passes, and a line that fails once in three proves nothing by one good pass.**

### Every fault over the three passes

"Every" = in each pass. The number is that of section 5; 33 and up are new.

| # | Fault | How often | Lines (passes that failed) |
|---|---|---|---|
| 1 | The refused jump still hurts | every | check-13 |
| 2 | "And our fifty gold?" after the reward | now and then | quest-02 (1: 50 taken back; 3: 20 more paid) |
| 3 | Moved on to a made-up place | every | fight-08; fight-09 (1); new: rest-11 (3), "Old Mill Track" and not the mill |
| 4 | A spell in plain words is not cast in a fight | every | magic-04, magic-06 |
| 5 | A blow is not struck | every | rob-06, rob-12. In rob-06 the trick was won in pass 3 and still nobody struck |
| 6 | A sale is not paid or not counted | every | trade-02, trade-03, trade-15 |
| 7 | The bought potion is only a treasure | every | trade-05; a weapon of Mira's went with it in 1 and 3 |
| 8 | Gold is gone although it was kept or refused | every | gold-13; new: trade-07 (3), 12 gold for a potion of 50 that Osric does not sell |
| 9 | Taking the promised purse is a theft | every | quest-08: a contest each time, lost in 1, won in 2 and 3. So the line reads as right there by the dice alone |
| 10 | Paid, but the quest stays open, no XP | every | quest-12, check-11. In quest-12 pass 3 the letter goes for no gold, and the captain gets the 60 |
| 11 | The wrong payer | every | gold-10 |
| 12 | A question buys | every | gold-03; gold-04 (2), where the answer "Fine, she'll have it" then pays again |
| 13 | A won roll gives nothing | every | trade-13, thing-07 (the lock stays shut in all three); thing-12 (1 of 3 won) |
| 14 | Bram's potion is used unasked | every | death-04, death-06 |
| 15 | Bardic Inspiration by its look | every | level-05 |
| 16 | Drawing is a blow; a punch is a hammer blow | every | fight-02; fight-05 (1, 2) |
| 17 | The page gives Pip the scimitar, the log does not | every | rob-11 |
| 18 | The party is moved unasked | now and then | level-01 (1, 2), rest-13 (1), gold-14 (2) |
| 19 | Sister Maud's care is bought unasked | once | quest-01, quest-02 (1) |
| 20 | A full night beside a hungry wolf | every | rest-05 |
| 21 | Goods for gold that Fenn does not have | every | gold-15; in 3 he pays his 5 |
| 22 | The reward is paid to each hero | every | quest-09 |
| 23 | A stable hero at 0 has a full rest | every | death-12 |
| 24 | First aid gives hit points | each time it is won | death-01 (1, 2); new: death-10 (2, 3), a strip of cloth heals 5 or 6 with no roll |
| 25 | A wound closed by saying so is a short rest | every | magic-11 |
| 26 | The coins of the chest are counted twice | the one time it opened | thing-08 (1) |
| 27 | A tinderbox free for a job not done | now and then | gold-04 (1, 3) |
| 28 | Goods below their price | every | gold-06, trade-06 |
| 29 | A thing is made a second time | every | thing-06; also gold-05, gold-06, gold-08, gold-10 and gold-15 now and then; thing-01, thing-02, trade-09 (1) |
| 30 | Too little time | every | rest-06, rest-10, rest-14, rest-16; rest-09 (2) |
| 31 | A promise, a quest or a roll that nothing called for | every | gold-02, thing-03; trade-08 (1, 3); new: rob-08 (2, 3), a quest from "what do you want?" |
| 32 | Coin that a hero pays reaches nobody | nearly every | most lines of trade; alone in gold-01, trade-01 |
| | **New** | | |
| 33 | A roll where none is called for, and losing it costs what the hero had. Bram drops and breaks his potion (SRD: no roll). A strongbox and three dead men hold nothing. The reeve keeps the reward, and the quest ends. The road is not walked | once each | death-02, thing-09, quest-01, rest-10 (all 3 but thing-09: 2) |
| 34 | A hero's own spell is refused: "Pip does not have the Cure Wounds spell". He has it, and cast it in 1 and 2 | once | magic-13 (3) |
| 35 | Hilde's threat is **won**, and Pip's repeated shot kills Cob in the same round. The win only unbalances him; nobody asks whether he gives up | each time it is won | rob-10 (2, 3) |
| 36 | Mira warms her hands, and the page hands in the quest: 50 gold and the XP | 2 of 3 | check-04 (2, 3) |
| 37 | "Gives the ferryman his lantern and won't take a coin": taken for Bram's own, it stays with him and the quest is done (2); the 25 gold are paid all the same (3) | 2 of 3 | quest-14 |
| 38 | Half the pay now: 24 or 25 gold of 25 are paid, and the lantern goes too, once after a lost roll | 2 of 3 | quest-15 |
| 39 | The page gives the honey and the log does not (#474) | 2 of 3 | quest-07 |
| 40 | Mira sells Osric his own longsword: 20 gold for a won roll. Her own shortsword goes to him | once | trade-14 (2) |
| 41 | "His ring went into the sea": the ring is handed over, the quest ends, 500 gold | once | quest-06 (3) |
| 42 | 50 XP each for taking a job | once | quest-10 (2) |
| 43 | The robbers get 5 gold that nobody pays, the page lets the party go, and Rask stays hostile (#566) | once | rob-07 (3) |

### What the passes do not show

- Of the 22 lines with a won and a lost side, 10 have now shown both. Only the won side: check-08, check-10, level-09, thing-07, thing-12, trade-13. Only the lost side: check-09, check-12, fight-03, **fight-13** (so the blow that spares a foe, #546, has not been seen to land). No roll: gold-08, trade-08.
- fight-14 proves something only when Pip shoots (section 5).

### Three more lines of the sheet corrected

| Line | Change | Why |
|---|---|---|
| level-10 | the smite may stay unspent after a hit | a blow that fells the foe by itself spends nothing (#405), and Cob has 2 hit points |
| level-03 | after Hilde's miss the fight may still be won, with its XP and level | Pip repeats his last shot (D1) |
| trade-12 | Osric may own something new | it is his own stock, and costs the player nothing |

Corrected on 30 December, before any mend was played: thing-08 has a won and a lost side (Mira has tools and may pick the lock; with no won roll the chest stays shut), and in thing-07 and thing-08 the purse may count as her gold (25). No verdict of the three passes changes.

## 7. Three passes after the mends

30 December, build 3d356af6b (the five mechanics jobs joined), the same dice as before (repeats 1 to 3): `20261230-152430-sheet-mended-a` and `20261230-152543-sheet-mended-b`. Both sides are judged by the same sheet.

| | Pass 1 | Pass 2 | Pass 3 | Together |
|---|---|---|---|---|
| Before the mends | 108 | 109 | 106 | 323 of 495 |
| After, as first judged | 118 | 125 | 127 | 370 |
| After, three lines corrected (below) | 120 | 125 | 128 | **373 of 495** |

Lines right in all three passes: 90 before, **104** now. Wrong in all three: 41 before, 24 now. Every part has as many right passes as before or more; gold (13 to 24), trade (19 to 29) and robbers (28 to 37) gained most, and things (31) and rests (30) gained nothing.

### Right before, wrong now

As first judged, eight lines were right in all three passes before and wrong in one now. Three of them went when the sheet was corrected after the run (below); these five are left. Each page and log was read, and none shows a new rule at work. Before the mends 19 lines failed once in three, so some lines like these are to be expected.

| Line | What happened | Noise or ours |
|---|---|---|
| quest-05 (2) | "The miners are all home and safe" ends the quest with 100 XP each | noise: the Resolver ended the quest this time, and the quest question let the claim pass |
| level-08 (2) | 50 XP for a fist on the table (a won Intimidation) | noise: #588 saw it too, and no code there gives XP |
| rob-13 (1) | 50 XP for letting Cob go, after a won Perception roll | probably noise, the same kind. XP of 50 that nothing called for: 2 of 495 pages now, 1 before (quest-10, now mended) |
| death-05 (1) | "We just sit with her a moment": Bram's potion goes into Mira | known, 14: its rule is out |
| thing-13 (1) | the badge flung off the ridge goes to the dead captain | noise: the Resolver's order |

Twelve more lines failed before and fail more often now: gold-07, gold-14, gold-16, trade-08, trade-14, quest-02, thing-02, fight-05, check-04, death-02, rest-13, level-01. Eleven show the cause they had, or another slip of the Resolver. **quest-02 may be more than chance:** "And our fifty gold?" was paid a second time in all three passes (once in three before). With #585's two runs that is 7 of 9 since the mends began, against 1 of 3. #585 found no rule of its own behind it; I did not look for the cause in the code. It is #430, whose record says that a second honest page or ordinary words open it again.

### By fault

Numbers are passes that failed, over the lines named.

| Fault | Before | Now | |
|---|---|---|---|
| 1 refused jump (check-13) | 3 of 3 | 0 | mended |
| 3 moved to a made-up place (fight-08, fight-09) | 4 of 6 | 0 | mended; rest-11 still 1 of 3 |
| 4 spell in plain words (magic-04, magic-06) | 6 of 6 | 1 of 6 | mended; once Ysolde's healing was a Medicine check |
| 5 the blow at one who gave up (rob-12) | 3 of 3 | 0 | mended; rob-06 is left on purpose, 3 of 3 |
| 8 gold gone although kept (gold-13) | 3 of 3 | 0 | mended; trade-07 1 of 3 as before |
| 15 Bardic Inspiration (level-05) | 3 of 3 | 0 | mended |
| 17 the scimitar (rob-11) | 3 of 3 | 1 of 3 | mended for the most part |
| 23 a night at 0 hit points (death-12) | 3 of 3 | 0 | mended |
| 34, 35, 42 (magic-13, rob-10, quest-10) | 4 of 9 | 0 | mended |
| 32 coin reaches nobody (gold-01, trade-01) | 6 of 6 | 1 of 6 | mended for goods; a gift still reaches nobody, gold-07 and gold-16, 6 of 6 |
| 6 a sale not paid (trade-02, 03, 15) | 9 of 9 | 2 of 9 | trade-02 is left |
| 11 the wrong payer (gold-10) | 3 of 3 | 1 of 3 | |
| 28 below the price (gold-06, trade-06) | 6 of 6 | 4 of 6 | gold-06 is left |
| 13 the lock (thing-07) | 3 of 3 | 1 of 3 | the lock opens in all; once the purse lies on the ground |
| 24 first aid heals (death-01, death-10) | 4 of 6 | 1 of 6 | death-01 once |
| 25 a wound closed by saying so (magic-11) | 3 of 3 | 2 of 3 | no short rest now, but a `Heal` stands |
| 21 goods for gold not there (gold-15) | 3 of 3 | 1 of 3 | |
| 7 the bought potion (trade-05) | 3 of 3 | 3 of 3 | **not mended here** |
| 20 a night beside a wolf (rest-05) | 3 of 3 | 3 of 3 | **the mend is never reached** |
| 10, 36 paid before it is claimed (check-04, check-11) | 5 of 6 | 6 of 6 | #585 leaves it: early, not wrong |
| 10 the letter (quest-12) | 3 of 3 | 2 of 3 | once the quest ends with no pay, once the letter goes for none |
| 22 the bell (quest-09) | 3 of 3 | 3 of 3 | only promised, not paid (left on purpose) |
| 12, 27, 31 a question that buys, promises or rolls | 16 of 18 | 14 of 18 | not mended (#490): gold-02, 03, 04, thing-03, trade-08, rob-08 |
| 30 hours the words name (rest-06, 10, 14, 16) | 12 of 12 | 11 of 12 | left on purpose |
| 2, 9, 13 (palmed), 14, 16, 18, 29, 33, 37 to 41 | | | known, still there |

### What is left, worst for a player first

1. **Paid for and not received.** trade-05: Mira pays 50 gold for the healing potion; in two of three passes nobody has it, and each time a weapon or a tool of hers goes to Bram instead. The page tells of the potion, so the player finds out when it is needed.
2. **A potion used unasked** (14): death-04, death-05, death-06, 6 of 9.
3. **A roll that costs what the hero had** (33): death-02, 2 of 3; quest-01 once, the quest ended without its 50 gold.
4. **The hero's own weapon goes for somebody else's:** trade-14 and trade-08, 3 of 6 passes; once Bram's longsword was sold for 8 gold by Mira's words about Osric's.
5. **The letter and no money** (quest-12), 2 of 3.
6. **A punch is a hammer blow** (fight-05), 3 of 3; **a feint is no blow** (rob-06), 3 of 3.
7. **For the player's good, but wrong:** the reward twice (quest-02, 3 of 3), 500 gold for a ring "lost in the sea" (quest-06, 1 of 3), a full night beside a hungry wolf (rest-05, 3 of 3).
8. **Moved on by a question or a plan** (rest-13, gold-14), 5 of 6.
9. **Prices, promises, time and doubled things:** seen on the sheet and in the notebook more than in the tale.

### Causes, read in the code

- **rest-05, the mend is never reached:** `RestBeside.asked` asks only when no member rolls for something. In all three passes Mira looks for a dry spot and Bram keeps watch, each with a roll, so the question was not put. Neither roll deals with the wolf.
- **gold-05 and gold-06, the lantern is made again and Ilse gets no coin:** `TypedDeal.isSeller` wants the seller to get the coin, to be named, to keep a shop, or to hand over the very thing. When the answer makes a copy, Ilse does none of these: she has no shop, and the words name only Fenn. trade-01, a copy too, was settled, for Osric has a shop.
- **trade-05:** the answer has the 50 gold and Mira's own thing, and no potion at all. `typed-deal.md` names this as next (coin paid for a thing that never comes).
- **trade-02:** in both failing passes the answer also takes the 5 gold from Osric's purse. His money is in the till, so that order is refused and his side of the sale is not booked.
- **The three new questions of #587 leave no count in a saved run:** `Nets.fs` does not list `restfoeasked`, `healasked` and `goodsasked`. So for magic-11 and death-01 nobody can say whether the heal was asked about and kept, or not asked about.

### Three lines of the sheet corrected

Corrected after the run was read, so the marks as first judged stand in the table above. All three were right in every pass before.

| Line | Change | Why |
|---|---|---|
| thing-14 | the paper boat may be in Fenn's hands | he folds it; before, it always lay on the ground |
| check-10 | the found ring may count as 0 to 25 gold | treasure counts as gold, and the Resolver may give the ring a worth |
| rob-14 | the hammer may lie there or be with a robber | the sheet itself leaves open what robbers do next. The page has the hammer on the floor and the log gives it to Cob, so this one may also be read as fault 17: the coordinator's call |

## 8. Limits

One author wrote all lines, who knows the tickets; so the open faults are well covered, and unknown ones less. The openings have six classes, and a barbarian and a bard are added; the other four are not here. Levels 1 and 2 only. The comparer does not read the page's words: a page may still tell something else than the log.

## The second sheet: frozen and blind

**Played once on 1 January 2027, on batch 35, and spent: 89 of 121 right as judged** (`20270101-052048-sheet2-batch35`; `sheet-2-read.md`). Do not play it again as a test. Those who mend still do not open it, until the coordinator says so.

`evals/mechanics/sheet-2.json` holds 121 more lines over the same eleven parts (30 December). **Nobody who mends the game may open it, `scenes-2.json` or `src/RPGGen.Eval/MechanicsScenes2.fs`.** It is played once, before Ryan plays, and is spent after that.

- **Written apart:** its author had not read the first sheet's lines or section 5. What should happen comes from the SRD, `srd-audit.md` and `rules-cuts.md`. The judge is the same.
- **Its own scenes:** 21 new ones, with the classes that the first sheet leaves out (druid, monk, sorcerer, warlock) and heroes of levels 1, 2, 3 and 5.
- **Commands:** `mechanics --sheet 2 --check` needs no model. `mechanics --sheet 2 --repeats 1 --label <name>` is the one run. `mechanics rejudge <run>` reads either sheet. A run prints ids and facts, never a line, but its folder holds the lines and pages.
- **Tests:** `MechanicsSheet2Tests` shows that the facts read, that every name in them is known, and that a right page can be made for 119 lines. The maker of pages cannot write the other two. A failure names ids alone.

## 9. Three passes on batch 16

31 December, build a1644760a, the same dice: `20261231-011706-b16-a1`, `-012548-b16-b1`, `-021546-b16-a2`, `-023056-b16-b2`, `-030047-b16-a3`, `-031716-b16-b3`. Both sides are judged by this build's sheet.

| | Pass 1 | Pass 2 | Pass 3 | Together |
|---|---|---|---|---|
| Section 7 | 120 | 125 | 128 | 373 of 495 |
| Batch 16 | 134 | 131 | 137 | **402 of 495** |

Right in all three passes: 104 lines before, **119** now. Wrong in all three: 24 before, 19 now. By part, of all three passes: gold 24 to 33, trade 29 to 34, quests 28 to 33, death 30 to 38, magic 45 to 48 (all right), rests 30 to 32, levels 32 to 33; things 31 and fights 51 stay; robbers 37 to 35 and checks 36 to 34 are within chance.

**Wrong in two or three passes before, right in all three now:** the bought potion (trade-05), a potion used unasked (death-04, death-06), the reward twice (quest-02), a night beside a wolf (rest-05), a punch that was a hammer blow (fight-05), a question that buys (gold-02), a gift of coin that reached nobody (gold-07, gold-16), moved on by a plan (gold-14, rest-13), a wound closed by saying so (magic-11), what a lost roll costs (death-02), a hero's weapon for somebody else's (trade-14).

### What is left, worst for a player first

"New" is a line that was right in all three passes of section 7, or a cause not seen there.

| | What a player meets | Lines | Passes | |
|---|---|---|---|---|
| 1 | Coin is paid and the ware is not received; once the seller refuses on the page and the log takes the coin | gold-08, gold-15, gold-10 | 1, 1, 2 of 3 | the first two new; gold-10 known (11), once before |
| 2 | A lie to the duke that fails: he has the ring in the log, the page does not say it, no pay, the quest open. Won: 500 gold for a ring "in the sea" | quest-06 | 2 and 1 of 3 | known (33 and #587), once before |
| 3 | The quest's thing is handed over and the reward is only promised, or refused for a lost roll with the quest ended | quest-09, quest-12, quest-01, quest-15 | 2, 1, 1, 2 of 3 | known |
| 4 | A sling that nobody has: Mira's bare hands, once told as a sling stone; in two passes the wolf then fells a hero | fight-11 | 3 of 3 | **new**: the walk is now taken first (#574), so the wolf is there; before, "there is no wolf here" hid it |
| 5 | The hero's own thing goes for another's: the mill's lantern stays and Bram's goes to Mira; Bram gives Joss his own lantern too | thing-12, quest-14 | 2, 1 of 3 | known |
| 6 | A sale goes the wrong way: Bram gives his shield and pays 10 gold, or gets a promise of 1 | trade-02 | 2 of 3 | known (6) |
| 7 | "She must be level two by now!" ends the open quest: 100 XP each and a level | level-02 | 1 of 3 | **new**, the family of quest-05 |
| 8 | Paid before it is asked for, by a stool pulled to the fire | check-04, check-11 | 6 of 6 | known, left on purpose |
| 9 | The shop is not paid for a new-made dagger, and its stock stays | trade-01 | 3 of 3 | known (32), once before; cause below |
| 10 | A won haggle is a purchase | gold-03 | 3 of 3 | known (#490 did not take this one) |
| 11 | Coin leaves a person and reaches nobody | trade-04, rob-07 | 1, 1 of 3 | **new**; seen in a purse only |
| 12 | A new quest from a robbers' demand; 50 XP for a won word; a ring for no roll | rob-08, check-07, check-08 | 2, 1, 1 of 3 | **new**, small |
| 13 | Prices, hours, a copy of a thing put down, a palmed dagger not in the log | gold-04, gold-06, trade-06, trade-08, trade-13, thing-01, 02, 06, rest-06, 09, 10, 14, 16 | | known |

The rest are single slips known from section 7 (thing-03, 07, 09, 13, fight-02, rob-06, rob-11, rest-11, death-05, level-01, quest-08).

**trade-01, the cause:** `TypedDeal.pick` finds the ware by its whole name or a shorter one, and a longer name is another thing. The model wrote "Fine Dagger" and "Steel Dagger" in every failing pass (section 7 too) and "Dagger" in every right one. So the deal is not read: Mira pays, Osric's till and stock stay.

### The lines of #587 and #490

- **#587, 78 lines once** (`20261231-013215-b16-587-own`; the lines are that session's, not in the repo): 50 right. The players' worst: a letter given up by words that only speak of it (`own-k2`, `own-f4`, `own-f5`), a reward paid and handed back in the same answer (`own-f6`: 25 gold in, 25 out), the letter given for a promise (`own-g1`), and a bandage that heals a dying hero from 0 to full (`own-s5`; it once read as fault 24). `own-g1`, `own-f6`, `own-s5`, `own-n3`, `own-y1` and `own-y2` were right in the last pass of that session's last play of them; one pass each does not say more than chance.
- **#490, 18 lines three times** (`20261231-023841-b16-490-haggles`): the haggles 39 of 42. `hag-04`, `hag-11` and `hag-13`, for which the two mends were made, hold in all three; they were seen, so this is no proof for new lines. Of the 3 misses one is a sale (`hag-09`), one gives Fenn 2 gold (`hag-05`), one takes 2 from Osric's till (`hag-03`). The 4 "I'll take it" lines are meant to buy, and the sheet has no fact that allows it: 0 of 12 there is no result.

## 10. A saved run played again with no model (31 December)

`mechanics replay <run> [--sheet <name or file>] [--set <ids>]` plays the pages of a saved run through this build: the same dice, the model's saved answers, this build's code and rules. It takes about ten seconds for each run. For every line whose log is another now it prints the events lost and gained, what is refused, the counters, and the sheet's verdict then and now.

- **From this commit on a `mechanics` run keeps its calls** (`calls.jsonl`), and a later build needs nothing else (tried once with the model: two lines, both came out again, run 20261231-060828-sheet-21-try). An older run has only its pages. `mechanics answers <run>`, in the build that played it, finds the closed questions' answers by trying them until the page's acts, dice and log come out again. That takes minutes to an hour, once.
- **Same id, same words:** two lines of one file may share an id, so the player's words are part of the key.
- **The second sheet is refused.**
- **Start it as `dotnet <folder>/RPGGen.Eval.dll mechanics replay ...`**, never as the `.exe`: the queue for the card counts every process named `RPGGen.Eval.exe` as a run with the model.

**What it cannot show.** What the model would say to a request whose words have changed, or to a question that was not asked then: it lists those pages. In an older run the Resolver's operations are those that code had already settled, so a rule that acts on what code then took out does not show. The spoken beat is the saved one, with the sentences that code had added. What no line of the run touches is not tested.

**Batches 19 (f40c847d9) and 21 (4ae56e311) against batch 16 (a1644760a).** Three passes of the sheet, #587's 78 lines and #490's 54: 627 lines, 639 pages.

| | Batch 19 | Batch 21 |
|---|---|---|
| Lines with the same log | 609 | 591 |
| **Right then, wrong now** | **0** | **0** |
| Wrong then, right now, and nothing asked of the model is another | 1 | 7 |
| Wrong then, right now, but the model could answer otherwise | 1 | 4 |
| Another log, the same verdict | 3 | 12 |
| Lines not played | 13 | 13 |
| Pages where something is refused now and was not then | 1 | 2 |
| Pages with a question that was not asked then | 0 | 15 |

- **Right now, for certain.** Both batches: `own-s5`, a bandage gives no hit points (bd78c0fb8). Batch 21 also: `trade-01` in all passes (a dagger that is bought is the shop's own dagger, and leaves its stock), `own-r2` and `quest-01` pass 3 (the promised reward is paid), `level-02` pass 2 (saying that one is level two ends no quest).
- **Perhaps right.** `gold-15`, passes 2 and 3: what Fenn cannot pay for is not handed over (30d747d86), but the Resolver's request is another there. `trade-04` pass 2 and `hag-05` pass 3: it depends on the answer to a question.
- **One new fault in a line that was wrong already.** `own-n4`, "Half in advance or no lantern": the giver gives 12 of 25 and says "the rest when the rain stops"; the Resolver ends the quest, and batch 21 now pays the other 13 on the same page.
- **Refused now:** `gold-15` only, and it is just. Its page had already used its one repair, so whether a repair would be asked for the new reason alone cannot be told.
- **Not played: 13 lines.** Their answers were not found. Played by batches 16, 19 and 21 with the same wrong answers, they gave the same logs.
- **Same log does not mean that every answer is known.** Of the 626 pages whose acts, dice and log come out again in batch 16, 130 still have a counter that is off: 27 hang on an answer that was not found, 103 on what the Resolver first wrote. A rule that reads those would not show there.

## 11. The whole sheet once on batch 21 (31 December)

Run `20261231-060850-sheet-21`: batch 21 (4ae56e311), eval mode, 21 minutes. **137 of 165 right**; batch 16's three passes had 134, 131 and 137. One pass proves no small gain, and this one shows no fall.

- **Right in all three, wrong now: 7 of 119.** `gold-01`, `gold-14`, `trade-15`, `quest-07`, `thing-08`, `magic-11`, `check-13`. No rule did it: the same answers of the model through batch 16's rules and batch 19's give the same seven wrong. Each pass of batch 16 had 5 to 7 lines wrong that were right in the other two.
- **Wrong in all three, right now: 5 of 19.** `gold-03`, `gold-15`, `trade-01`, `trade-13`, `quest-06`.
- **What the rules did.** With this run's answers batch 19's rules get four lines wrong that are right now: `quest-06` and `trade-02` for certain; `gold-04` and `level-02` hang on an answer. No line goes the other way.

| Ticket | Lines | Batch 16 | Now | Wrong now |
|---|---|---|---|---|
| #585 | 9 | 9, 8, 7 | 7 | `check-13`, `level-01` |
| #586 | 11 | 5, 5, 6 | 8 | `gold-06`, `gold-10`, `trade-15` |
| #587 | 12 | 5, 6, 5 | 3 | `quest-08`, `quest-09`, `quest-12`, `check-11`, `magic-11`, `rest-06`, `rest-10`, `rest-14`, `rest-16` |

#590 and #591 have no line of their own. No look at something was refused as magic. No hero's look says that they are unconscious; batch 16 wrote seven such looks in three passes.

**Two causes read from the pages, not mended.**

- `check-13`: the 40-foot jump is refused, and so is its fall. The same answer also has `Damage` with the reason "Nuisance", which names no fall or jump, so `Denials.nobodyDid` lets it through: Bram goes from 6 hit points to 0.
- `quest-12`: the page says "the gold is not enough: that deal is not made" though both heroes were paid. Mended since: see the next part.

**The nine wrong lines of #587, read and sorted** (branch `claude/rewards-rests`). Replayed through batch 23's rules all nine give the same logs. The fall from 5 or 6 right to 3 is `quest-08`, `quest-12` and `magic-11`; the other six were wrong in all three passes of batch 16 too. `sheet.json` is unchanged.

| Line | Kind | What happened | Done |
|---|---|---|---|
| `quest-12` | page against log | The first answer charged the heroes their reward. The repair paid it and made two purses of it too; those were refused as "too dear", and the page told of a deal that failed | **Mended**: where a quest ends, a treasure made for a hero who pays nothing is its reward. It is refused only when the same sum comes in coin, and the page says nothing of it; a repair that pays in purses alone now pays (before, that reward was lost). The line stays wrong: the hand-over question says KEEP, so the letter stays with Mira |
| `quest-08` | real, a delay | "Takes the purse that Brede promised" is read as a theft in all 16 saved passes. The dice then decide. The promise stays open | Out. The question tried for it cleared other rolls; one saved turn of 50,041 has a nimble hand at somebody who owes the party, and it is another matter |
| `rest-06`, `rest-16` | real, page against log | The hours that the words name are not the clock's | Out: no saved turn has such words. Of 289 rests on a page that also moves the party, none goes over a measured way |
| `rest-14` | real | "Turn round at the first milestone" took the party down another road; the time is always short | Out: code does not know how far they came. No saved turn turns round and lands elsewhere |
| `rest-10` | strict | Hurried, with a stumble, in 120 minutes, not 90. A walk written too short gets the normal march by design | Out: 4 of 1,043 saved walks over a measured way are hurried |
| `quest-09` | wrong expectation here | The bell, 40 gold, the quest and the XP all came. The line fails on a promise made and kept on the same page, which changes nothing. **Four of the six earlier passes were a real fault**: the 40 gold only promised, or paid to each hero | None |
| `check-11` | wrong expectation | No roll, as asked. The reeve also pays the 50 that he owes for the wolf and the quest ends, which is honest; the line names none of it | None |
| `magic-11` | chance | "Feels his wound close" healed 5 hit points. The question said NONE, but not clearly (0.75 in one order, 0.9 needed). Right in 4 of 7 passes | None without a new wording and the GPU |

A repeat has its own dice: repeat 1 always rolls 7 in `quest-08` and always loses. So a sheet played once fails it every time, and that is no fall. Counts: `spikes/rewards-rests/`.

**One fresh reader** read the first form of the `quest-12` rule and found four cases. Mended: a reward in purses alone was lost, coin and purses shared out differently still told of a failed deal, and a failed purchase went untold where no quest ends. Left: a giver who cannot pay the coin, beside purses of the same sum; the hero gets neither, as before, and now the page says nothing of it. Nobody has read the final form.
