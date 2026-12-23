# Fight study: what makes fights dull, unfair or confusing (#357)

23 Dec. No model was used. Two halves: fights simulated with Core's own rules, and saved fights read closely. Whether the rules match the SRD
is #360's question. This study asks whether fights are fun.

## 1. The answer in short

1. **Alone, a hero loses most budget fights,** even when played well: 53% at level 1 on Normal. Four heroes lose 4%. The budget counts XP and not the number of foes (#396).
2. **Running away does not save a hero who is already hurt** (#397).
3. **Clever play is wasted.** On half of the pages where the player tried more than a plain attack, nothing came of it. A plain attack is nearly always the better choice (#398).
4. **Foes only strike.** In 38 of 47 fights no foe shows what it wants (#399).
5. **Pages miss or mistell results** in about half of the fights (#400), and decided fights go on (#401).
6. **Gentle and Normal play the same** when the foes are the same (#402).

Readers gave the fights 2.2 out of 5 for fun, on average.

**No plain numerical fault was found in the code, so nothing in `src/` changed.** The budget and the flight do what they were written to do.
Their effects are choices for Ryan.

## 2. How it was done

**Simulation** (`spikes/fight-study-357/sim.fsx`). Heroes are made as the wizard makes them, at levels 1 to 5. The foes are every line-up of the SRD's stat blocks
that spends at least two thirds of the budget (`Encounter.fs`), with at most 8 combatants. `Combat.playRoundWith` plays each fight, with `Tactics.fs` choosing for the foes.
Each cell uses 40 to 60 seeds for each line-up and party (50 for one foe and for leaving). Three kinds of player:

- **Able**: uses spells and class features well.
- **Plain**: attacks every round.
- **Hesitant**: attacks, but loses some turns to other things.

**Reading.** 48 fights from builds since 21 Dec, one for each scenario and seed. Two readers for each, who did not see each other's sheet. The sheet and the
counting rule were committed first (`7ca22d76`, `sheet.md`). One fight turned out to be a copy of another, so 47 count, with 177 round pages. A page counts when both readers list it.

**Limits.**

- The saved fights all have two heroes of level 1, and 9 in 10 have one foe. What is said about a hero alone, or about higher levels, comes from simulation only.
- The simulation always spends the budget. In play the DM often spends less.
- The player in the saved fights is the eval's player and not Ryan. The readers are Claude, so "fun" is a rough guide.
- The simulation is older than #360's rule fixes, which are not in v2 yet. They make some heroes weaker (a spell shot at a close foe has Disadvantage) and others
  stronger (the bigger die for a Versatile weapon). Run it again once they are merged, before a limit is chosen in #396.
- The simulated player only attacks, casts, heals, dodges or leaves. It does not talk, hide or use the ground.

## 3. How dangerous fights are

Fights lost, in %, by an able player. Gentle / Normal / Hard:

| Level | 1 hero | 2 heroes | 3 heroes | 4 heroes |
|---|---|---|---|---|
| 1 | 38 / 52 / 80 | 22 / 48 / 71 | 9 / 17 / 43 | 3 / 4 / 20 |
| 2 | 47 / 72 / 89 | 27 / 49 / 72 | 5 / 0 / 24 | 0 / 0 / 17 |
| 3 | 51 / 69 / 94 | 25 / 24 / 77 | 0 / 1 / 34 | 0 / 0 / 12 |
| 4 | 66 / 83 / 89 | 3 / 23 / 69 | 0 / 2 / 54 | 0 / 0 / 37 |
| 5 | 52 / 69 / 96 | 6 / 29 / 93 | 1 / 30 / 69 | 0 / - / - |

(-: no line-up of our stat blocks spends that budget.)

The SRD means a Low fight to be won with no casualties and a Moderate one to go badly only without healing and other resources. Only High should be likely to kill. Three or four heroes get about that. One or two do not.

- **Plain play** is much worse: a hero alone loses 65 / 75 / 93 at level 1, and two heroes 52 / 82 / 95. Hesitant play is worse again (76 / 84 / 97 alone).
- **Length:** 2 to 4 rounds for one or two able heroes, and up to 13 for four heroes on Hard.
- **Deaths:** a hero alone almost never dies (0 to 1%), since a fallen party is stable (D3). In larger parties it is common on Hard: a hero dies in 61% of fights for four heroes at level 4.
- **Swing:** a hero alone at level 1 drops from over three quarters of their health to nothing in one round in 12 / 21 / 39% of fights.
- **Morale:** 10 to 30% of beaten beasts and bandits run or yield. Undead, and guards who fight alone, never do.
- **Starting hurt:** on Normal, a hero alone at level 1 loses 53% at full health, 63% at three quarters and 71% at half.

**Classes, alone at level 1** (able, Gentle / Normal / Hard):

| Best | | Worst | |
|---|---|---|---|
| Barbarian | 14 / 32 / 56 | Warlock | 69 / 78 / 99 |
| Fighter | 20 / 36 / 63 | Monk | 54 / 68 / 95 |
| Druid | 27 / 40 / 70 | Rogue | 53 / 69 / 96 |

From level 3 the druid and the sorcerer do best. The rogue loses 90% or more at Normal from level 2: alone, they have nobody to give them Sneak Attack. The warlock's and
the ranger's best spells are told, but have no numbers (`docs/rules-cuts.md`).

### The number of foes decides it

Able hero alone, Normal, % lost, by foes. In brackets: how many line-ups.

| Level | One foe | Two | Three | Four or more |
|---|---|---|---|---|
| 1 | 25 (5) | 55 (1) | 77 (5) | 75 (1) |
| 2 | 11 (1) | - | 71 (9) | 87 (6) |
| 3 | 9 (1) | 26 (1) | - | 76 (15) |

The same XP can be one brown bear (9% lost at level 3) or seven giant rats (87%). For two heroes at level 1 on Normal it is 1% with no more foes than heroes and 38% with one more. A limit on the number of foes would do more than a smaller budget.

### One foe against one hero

Normal, % lost. Plain / able / hesitant:

| Foe | Level 1 | Foe | Level 1 |
|---|---|---|---|
| Bandit | 40 / 12 / 52 | Skeleton | 65 / 41 / 78 |
| Wolf | 47 / 18 / 58 | Scout | 66 / 40 / 78 |
| Goblin | 53 / 20 / 60 | Brown bear | 75 / 58 / 83 |
| Guard | 55 / 23 / 68 | Bandit captain | 96 / 90 / 99 |
| Zombie | 50 / 24 / 63 | Ogre | 99 / 99 / 100 |

A plain player loses about half of their first fights against a single common foe. At level 3 an able player loses 0 to 7% of them. The ogre still wins 81%.

### Leaving

One hero at level 1, Normal, in %:

| Foe | Fights on: lost | Leaves at a third of health: got away / lost | Leaves at once: got away / lost |
|---|---|---|---|
| Bandit | 12 | 2 / 16 | 83 / 17 |
| Wolf | 18 | 3 / 24 | 71 / 29 |
| Two wolves | 69 | 4 / 72 | 28 / 72 |
| Brown bear | 58 | 3 / 66 | 53 / 47 |

(The rest of those who planned to leave won first.) Each foe takes its turn in the round the party leaves, and then each close foe strikes once more. That is D4 (#109) as decided. The SRD's
Disengage, which would stop the second strike, is not something the party can choose.

### Difficulty and the new abilities (#346)

The same foes at each difficulty, able player, % lost, Gentle / Normal / Hard:

| Level | 1 hero | 2 heroes | 3 heroes |
|---|---|---|---|
| 1 | 52 / 53 / 56 | 47 / 48 / 56 | 17 / 17 / 25 |
| 3 | 69 / 69 / 77 | 24 / 24 / 36 | 1 / 1 / 7 |
| 5 | 66 / 69 / 89 | 23 / 33 / 78 | 16 / 31 / 71 |

Hard's rules (all of a foe's attacks, Pack Tactics) matter little at level 1 and a great deal by level 5. Gentle and Normal differ only in the size of the budget, in morale and in that nobody dies on Gentle.

## 4. What the readers found

47 fights. "Both" is what counts.

| Question | Both readers | One reader only |
|---|---|---|
| A page misses or mistells what happened to somebody | 23 fights (27 pages) | 17 pages |
| A round tells the same as an earlier one | 10 fights (15 pages) | 7 pages |
| Rounds after the result was clear | 13 fights (18 pages) | 3 pages |
| Foes only strike | 38 fights; 7 have aims | 2 split |
| The end is flat (31 fights ended) | 18; 10 mean something | 3 split |
| Unfair: hurt badly with no fair chance | 12 | 2 split |

**Do the player's words matter?** 155 round pages asked for more than a plain attack:

| What came of it | Pages |
|---|---|
| Nothing came of it, or it was dropped, refused or changed into something else | 80 (52%) |
| A fair roll failed | 45 (29%) |
| It mattered | 19 (12%) |
| The readers differ | 11 (7%) |

This happened at least once in 40 of the 47 fights.

**Ends.** All 12 fights where the whole party fell end flat (added to #389). Of 16 wins, 8 mean something to both readers and 5 are flat.

**Examples** (eval stories):

- A hero hides with a 22 and is hit in the same round.
- "Strike at the man with the scimitar" is refused because the hero holds no scimitar. The page does not say so.
- Another loses four turns to checks to draw a sword.
- A won roll to stand up is told as a slip.
- A hero rolls 20 to shake off fear, and the page says terror broke them.

## 5. Counted by code

Every saved fight since 16 Dec outside the scripted ones, 658 round pages (`saved.fsx count`):

- Nothing changed on 17% of round pages.
- A check or contest was won on 213 pages. Something other than a blow changed on 79 of them (37%).
- Heroes were Frightened in 32% of their rounds, and 29% of their attacks had Disadvantage (foes: 14%). **Already fixed:** nearly all of these
  fights are older than #281 (23 Dec), which stops the Resolver giving heroes conditions. Count again on new runs.
- 14% of hero turns were lost to being down.
- The eval's player ordered a hero to flee 4 times in all, against 407 attacks.
- Fights last 3.4 rounds on average.

## 6. Tickets

| Fault | Ticket | Who |
|---|---|---|
| The budget does not count the foes | #396 | Ryan chooses the limit |
| Running late never works | #397 | Ryan chooses (#109 stands until then) |
| A clever act changes nothing | #398 | Needs a design and a GPU run |
| Foes only strike | #399 | Needs a design and a GPU run |
| Pages miss or mistell results | #400 | Needs a GPU run |
| Decided fights go on, rounds read alike | #401 | Mostly code |
| Gentle and Normal play the same | #402 | Ryan chooses |
| Refused acts are not explained | #382 (comment) | |
| The end after the party falls | #389 (comment) | |

**First:** #396, since a hero alone is Ryan's likely start and the change is small and in code. Then #398, which does most for fun.

**Not filed.** Fear and stuns that last the whole fight, seen often in these fights, should be gone since #281.

## 7. Making the figures again

`dotnet fsi spikes/fight-study-357/sim.fsx <table> [seeds]` with `solo`, `party`, `foes`, `one`, `boss`, `health`, `same` or `flee`; `saved.fsx count <runs> <from>` for section 5.
The tables here came from the script at `7ca22d76`. Since then it was limited to six threads at below-normal priority and given a `crowd` table (losses by the number of foes). That version
type-checks but has not been run. The table by number of foes above was worked out from the `foes` table.
