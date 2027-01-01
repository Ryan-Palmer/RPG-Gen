# The second sheet, played once

Asked for by the coordinator on 1 January 2027: the last test before Ryan plays. Build: batch 35, `69a27910d`, its own folder, one lane, eval mode. The sheet, its scenes and its checks are as frozen on 30 December (`f15d6d313`); `--check` reads all 121 lines.
**No line is quoted here, and no line, scene or check changes after the run.**

## 1. Written before the run

**No marks were set when the sheet was written**, only that it is played once. So this is a count. A mark made up now would be worth nothing.

What its author expects:

- **70 to 75 in 100 lines right as judged** (85 to 91 of 121). The first sheet gives 137 of 165 (83 in 100), but its faults have been mended for three days, and its first run gave 101 as first judged. This one has classes, levels and scenes that nobody has mended for.
- **Worst:** magic and rests of the classes that the first sheet leaves out, and money that only words move. **Best:** checks, and lines that ask for nothing.
- **Some misses will be the sheet's own.** Of the first run's 64 misses, 7 were a wrong expectation. About 1 in 8 again, so 4 or 5.
- One pass cannot tell chance from a fault that comes every second time. In the first sheet 5 to 7 lines changed sides from one pass to the next.

How each miss is sorted, by its saved page and its log:

| | Kinds |
|---|---|
| Whose | the game; the line or its check; chance (the game did what its rules allow, and another roll or answer would have been right) |
| Harm | breaks the game (the player cannot go on, or loses a hero, a job or much of value for nothing); wrong and seen; small |

Where I am not sure whose it is, I count it as the game's. The count as judged stands first, and my sorting beside it. I wrote the sheet, so I am no neutral judge of the second kind.

## 2. The run: 89 of 121 right as judged

Played once on 1 January 2027, about 11 minutes: `evals/runs/20270101-052048-sheet2-batch35`. Every line got its page. 89 is inside what was expected (85 to 91).

| Part | Right | Wrong |
|---|---|---|
| gold | 5 | 6 |
| trade | 6 | 5 |
| quests | 7 | 4 |
| things | 9 | 2 |
| fights | 12 | 2 |
| robbers | 7 | 3 |
| magic | 13 | 1 |
| checks | 8 | 2 |
| death | 9 | 0 |
| rests | 6 | 5 |
| levels | 7 | 2 |
| all | 89 | 32 |

Money that only words move was the worst, as expected, and rests were bad. Magic was not: one miss in 14.

## 3. The 32 misses, each read against its page and its log

**26 are the game's, 6 are the sheet's own.** With those 6 set aside it would be 95 of 121. That is the author's sorting of their own sheet, so the 89 stands. None is sorted as chance: one pass cannot show it, and rob-07 is the likeliest. Causes are read from the log; only magic-11's was tried again in code.

### Breaks the game: 1

| Id | What happened |
|---|---|
| quest-09 | The pay for a finished job went back to its giver on the next page, where the pay was spoken of again. The storyteller wrote both sides of the coin, so the rules let it pass. No page tells of it, and the hero is 40 gold poorer |

### Wrong, and the player sees it: 17

| Id | What happened |
|---|---|
| gold-01 | A purchase is told as paid; the thing comes and no coin leaves |
| gold-06 | Two heroes pay together: the seller gains the whole price, neither hero pays, and the thing made is no real potion but a worthless treasure with that name |
| gold-07 | Loot told as shared out: one hero holds all of it |
| gold-11 | A won roll for a stake: the page stops before the end, and in the log the stake has gone to the other side |
| trade-02 | Two things sold for less than the price of one |
| gold-08, level-04 | An easy won talk roll in a shop, over nothing that matters, gives each hero 150 experience points. The same cause twice |
| quest-07 | A reward that the hero turned down is paid all the same |
| thing-07 | Coin shared with somebody out of a purse: the hero pays it from their own, and the other has the purse as well |
| fight-04, fight-05 | A monk's power named beside an attack: only the attack is played, and no point is spent. In one the hero was then hit hard, which the power might have stopped |
| magic-11 | A spell named without its caster becomes "keeps on guard": the turn is lost, and no page says why. **Cause found, by code alone:** where the line names another hero who casts nothing, `Spellcasting.offeredCasters` narrows to that hero and offers no spells at all. Checked on this scene: with the other hero's name there nobody is offered a spell, without it the caster is. So it comes every time |
| rob-02 | A demand that two heroes share is paid by one alone, and the page says that the other has too little |
| rob-07 | A foe told by their look: the spell goes at the other one |
| rob-09 | A prisoner set free walks off on the page and is still there in the log |
| rest-02 | A night's sleep with a watch over somebody: eight hours pass, and nobody has rested. No health, no slots. The worst of these 17 |
| rest-05 | A short rest asked for so that a wound is seen to: the hour passes and no Hit Die is spent, as code spends one only from 6 missing points (known and open, `mechanics-sheet.md`) |

### Small: 8

| Id | What happened |
|---|---|
| gold-03 | Beds paid for tonight: the night is slept at once. Some players would want it |
| trade-06 | The buyer pays, and the seller's purse does not grow |
| trade-09 | A thing sold at its full price in place of half: one gold too much |
| quest-03 | A word given about a job they have becomes a second job |
| thing-03 | A roll for a lock whose key the hero holds |
| check-06 | A helper gives no Advantage |
| rest-06 | A short walk takes 10 minutes too few |
| level-03 | A threat gets no roll; the foe gives up all the same, by another road, and is paid for by the rules. The two broken level facts are only that pay |

### The sheet's own: 6

| Id | Why |
|---|---|
| trade-04, trade-11 | A fighter's Tactical Mind turned a lost check, by the rules, and that costs a Second Wind. The sheet did not think of it. **The game's part:** both pages tell of new strength, and of stiffness or an ache that eases, and no health came back. In one, the use went on a small roll at a counter that the player had not asked for |
| check-02 | A thing that the line itself names was written into the log |
| quest-11 | A job refused in plain words ends as failed. That is a fair reading |
| rest-07, rest-11 | The sheet asks for a fast and a slow pace. The game has the normal pace only, by decision (`travel.md`) |

## 4. What they have in common

- **Coin and the page part ways: 9 of the 26** (gold-01, -06, -07, -11, trade-02, -06, quest-07, -09, thing-07). Mostly in the player's favour. Against them: quest-09, gold-11 and thing-07.
- **A part of the line is dropped:** both monk powers, the spell, the rest (4).
- **Experience for a won roll that won nothing** (2).

## 5. What this cannot show

- One pass: a fault seen once may come always or seldom, and a line that was right may be wrong next time.
- The judge reads the log and not the words of the page. Not every right line was read. Of the 18 that were (gold, trade, quests), one page has a giver agree to a higher reward in words and pay the old one (quest-08), which the sheet allows.
- The author of the sheet sorted its misses.

The sheet is spent. Nothing was mended, and no line, scene or check was changed.
