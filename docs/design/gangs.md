# Several foes where the page tells of several (#582)

"The Toll-Takers" and "The Black Silt Raiders" were each one person with 4 hit points (second evening by hand, find 6). **State: built (sections 3 and 7). Two of the five marks fail, the GPU one is not played.**

## 1. The counts, no model

`spikes/gangs-582/count.fsx` on 223 runs since 27 December and seven stories played by hand (one still going on): about 10,400 different pages. A page told in two runs counts once.

**New foes after the opening: 388.** 308 came alone, 36 with one more of their kind on the page, 3 as one of three.

| One foe made, and it stands for a group | |
|---|---|
| Marked by words: its name, its look or the page | 46 |
| Of these, by the name ("The Toll-Takers", "Guard Patrol") | 10 marked by name in all |
| Not marked, read by hand: every ninth of 336 | 5 of 38 |
| So, in all | about 90 of 388, a quarter (roughly 60 to 135) |

- The name alone finds one in nine. The rest say it in the look or on the page: "a group of three men in leather aprons steps out", and one Debt Collector is made.
- I read the 46, most with the page cut at 330 letters. One is plainly no group ("The Fallen Guard"), and one is a group of children ("The Gutter-Snakes").
- The number, where one is told: two or a pair 11, three 7, several 2, five 1. No number 25. **Told groups are small.**
- Their blocks: bandit 17, guard 15, commoner 7, goblin-warrior 4, others 3.
- The 7 commoners are the worst case, and it has its own cause: `CastMade.creation` makes everyone in the plan with no stat block, so a planned band is a commoner with 4 hit points. Both openings of the evening are this.

**How many foes a fight begins with** (fights in test sets included, where the scene has its own foes):

| Difficulty | Fights | One foe | Two | Three or more | XP against the budget, median |
|---|---|---|---|---|---|
| Hard | 5 | 5 | 0 | 0 | 12% |
| Normal | 58 | 52 | 6 | 0 | 33% |
| None (test runs) | 218 | 167 | 45 | 6 | 12% |

No story at Gentle. In no fight did a foe join later. Hard is five fights of one story: it says little.

## 2. Filling the budget would lose nearly every fight

`spikes/gangs-582/fights.fsx`: 200 fights for each cell, by the rules alone. Every hero swings their weapon each round: no spells, no healing, no flight. So it is too dark, but the steps between the numbers are real. Share of fights lost, level 1:

| | Budget Normal / Hard | 1 bandit | 2 | 3 | 4 | 5 |
|---|---|---|---|---|---|---|
| Cleric and wizard | 150 / 200 XP | 33% | 98% | 100% | 100% | 100% |
| Fighter and rogue | 150 / 200 | 1% | 29% | 86% | 99% | 100% |
| Paladin and ranger | 150 / 200 | 0% | 12% | 62% | 94% | 99% |
| Four heroes | 300 / 400 | 0% | 0% | 17% | 61% | 68% |

Goblins, wolves, skeletons and zombies, four heroes: two 4 to 9%, three 41 to 54%, four 88 to 92%. Guards cost 25 XP like bandits but wear better armour: two 8%, three 63%, four 95%.

Five bandits are 125 XP: inside every one of these budgets at Normal. The budget adds up XP and does not see that five foes strike five times.

**In real play it is milder, and goes the same way.** Pairs who fought one foe fell in 14 of 142 fights that ended (10%); two foes, 4 of 22 (18%); four or five foes, 2 of 2. Four heroes have never met more than two.

## 3. The plan

**How many.** Not the budget. The roadside already has a kinder rule for robbers (`Road.threat`), and this widens it. The smallest of:

1. the number that the page tells, if it tells one; else the difficulty's number: Gentle 2, Normal 3, Hard 4 (none: as Normal);
2. the heroes who stand;
3. what fits, with the foes already there, in half the party's Low budget (`Dangers.limit`); at Hard one and a half times that. A guard counts as 50 XP here;
4. the room in a fight (8 in all).

Never fewer than the one asked for. A pair of casters alone gets one, as `Dangers.suits` has it for skeletons.

| Level 1 | Gentle | Normal | Hard |
|---|---|---|---|
| Two heroes, bandits | 2 | 2 | 2 |
| Two heroes, guards, goblins or wolves | 1 | 1 | 1 |
| Four heroes, bandits | 2 | 3 | 4 |
| Four heroes, guards, goblins or wolves | 2 | 2 | 3 |

**When (changed while building).** Not on the page that makes the band, as first planned, but as the first fight with it begins: at the party's blow, or at the attack that ends a page. Until then the band is one entry. So it is talked to, paid and won over as one; the plan's id holds; a watch that never fights is not multiplied; the danger test and old saves are not touched. The price: a page before the fight counts one foe where the words tell of several. A Hostile creature stands for a group when its name is plural or a band's, its look begins with several, or the page counts several of its kind; and it is the only one of its block on the page. No new prompt words and no new question. A swarm stays one; children never become a gang.

**Names.** "Tall Raider", "Scarred Raider", "Young Raider", "Grey Raider", as on the road. Not numbers: the rules read "Raider 1" and "Raider 2" as the same person and refuse the second. A word that is taken at that place is left out. "Silent Crew" has no single form, so its people take the block's name.

**A planned band.** Two changes, and the first is worth having alone: a band in the plan is made as bandits, not as a commoner; and when it turns Hostile or a fight with it begins, the others come beside it. The one that was there keeps its id, because the plan is tied to it. It needs a new event for a new name ("Toll-Taker Leader"), or the orders list "The Toll-Takers" beside "Tall Toll-Taker".

**The page.** If fewer stand than it told, code adds one sentence: the others hang back and are gone. Otherwise the page and the log part again.

**One band.** Read in the code, not tested:
- Aims go by stat block, so all of one block want the same thing after one question.
- The robbers' demand is one sum for all, and all go when it is paid.
- Morale: each saves alone, and also when the leader falls or it is the last one left. Before now a lone foe never had either.
- One initiative roll for all of a block: they all strike together. That makes the first round swing.

**What else moves.** Each foe pays its own XP and has its own gear: three bandits give three times the XP and three scimitars to sell. I would leave both as the rules have them, and count.

## 4. What it costs, and what I would not do yet

- Every number in section 3 makes fights harder than today, on purpose. For pairs the step is one foe to two bandits: 0 to 1% lost becomes 12 to 29% in the dark count, 10% to 18% in play.
- It reaches about half of the groups. The other half say it only as "two hooded figures" beside a "Hooded Smuggler", and need a wider rule or a closed question. After the first half has been played.
- Goblin and guard groups against a pair stay one. Weaker followers would fill the page: four commoners beat a fighter and rogue in 5%, a paladin and ranger in 1%. A second step, if Ryan wants bigger groups for pairs.

## 5. Marks, before a line is built

1. On the saved pages: of the 46, at least 40 become several; of the 38 read as unmarked, none of the 33 single foes does. A reader who has not seen the rule labels both lists first.
2. Never above the table, never over 8 in a fight, never two with the same name: a test over every block and party of one to six, levels 1 to 5.
3. Fights by the rules alone: four heroes lose at most 25% at Normal and 65% at Hard (the dark count above).
4. On the GPU, once: 12 saved pages with a group, played on to the fight's end, new build and head, two heroes and four. Pairs fall in at most 3 of 12; every page names foes that are in the log; blows land on the foe that the line names in at least 9 of 10.
5. Both cassettes replay unchanged.

## 6. For Ryan or the coordinator

- Hard at four heroes loses up to 61% in the dark count. Is Hard meant to be that hard? With three at most it is 17% for bandits, and 50 to 63% for goblins and guards; two of those lose 6 to 8%.
- Is the rule for pairs (never more foes than heroes) right, or should the page's own "three men" win?

## 7. What was built, and the marks

`Core/BandWords.fs` reads the words, `Core/Combat/Bands.fs` makes the others. One event, `BandGathered`, holds who leads and who came.

- **As one:** a changed attitude, a move of the leader, a yielding, a flight and the demand for gold go for the whole band. Morale is one save for all, by the leader or the first who can: when the leader falls, when half are down, or when the party demands it. A scratch on one breaks nobody.
- **The leader** keeps id, part, purse and clue. The others carry their block's gear and no coins.
- **Stays one:** a foe who has fought before or is hurt, a prisoner, a swarm, children, one of several whom the page made one by one, and any fight already going in an old save.
- **A blow at a fallen one** goes to one who stands (`RightTarget.settle`, [targets-together.md](targets-together.md)), unless the player gives the fallen one's whole name.

| Mark | Result |
|---|---|
| 1. At least 40 of the 46 become several, no single foe does | **Fails.** On the count's own list (52 rows with the few made in twos and threes) 10 become several, 26 are known as a group but stay one, and 16 are not seen. **Of all told groups about one in eight becomes several.** No single foe is taken for a group |
| 2. Never above the table, over 8, or two of one name | Holds: every block, one to six heroes, levels 1 to 5, each difficulty |
| 3. Four heroes lose at most 25% at Normal, 65% at Hard | Normal holds (21% at worst). **Hard failed for wolves: 84%.** By the coordinator's word a wolf now weighs 75 XP at Hard, so two at most meet four heroes of level 1: 11% |
| 4. On the GPU | Not played |
| 5. Both cassettes unchanged | Holds |

**Mark 1 more closely.** A reader who had not seen the rule labelled 78 of 388 arrivals: all 39 that the rule took for groups, and every ninth of the other 349. 38 of the 39 are groups; the odd one is mended. Of the 39 others 5 are groups, so about 45 are missed in all, and the rule knows about 38 of 83. Of its 38 only 10 become several: 36 meet two or three heroes, and there the table gives guards, goblins and casters one foe. The mark did not go with the table; a wider rule is the "other half" of section 4.

**A fresh reader of the code** looked at 7,410 different saved characters and found single creatures read as several: "a pair of glowing eyes", "a rattling collection of bones" (about 35 of 195). Mended: after such a word people or creatures must follow. On the same characters no true group was lost, and none of 4,397 planned cast entries changed its block. Also mended: a band that fled comes back whole when the page calls it, the plan gives it an event or a danger follows; a band whose leader died is not made anew while others of it live; a plan written after the fight still finds the leader by the band's name; the next book keeps the band.

The random fights had never shown four of a band: a tied-up prisoner lying there was counted as a foe. Mended; 4,000 fights then held, with none to three beside the leader.

**Known, left as it is:** what the plan's event, a danger and the next book do for a band is read, not tested. a leader with a frozen voice gets a new one with the new name. A follower who is moved alone goes alone. Foes who come along are not weighed against the budget again. A band next door that is struck at, met on the road or brought by a quiet scene comes as its leader alone.

**Fights by the built rule** (`spikes/gangs-582/built.fsx`, 200 for each cell, swings only, so too dark). Number of foes and share lost; in brackets the share with one foe, as before.

| Level 1 | Gentle | Normal | Hard |
|---|---|---|---|
| Four heroes: bandits | 2: 0% (0) | 3: 21% (0) | 4: 60% (0) |
| guards | 2: 4% (0) | 2: 7% (0) | 3: 58% (0) |
| goblins | 2: 4% (0) | 2: 9% (0) | 3: 63% (0) |
| wolves | 2: 3% (0) | 2: 5% (0) | 3: **84%** (0), now 2: 11% |
| skeletons | 2: 1% (0) | 2: 7% (0) | 3: 51% (0) |
| Rogue and fighter: bandits | 2: 19% (1) | 2: 32% (3) | 2: 32% (3) |
| Paladin and ranger: bandits | 2: 10% (0) | 2: 19% (0) | 2: 19% (0) |

At level 1 every other cell of the pairs has one foe, as before. That one is hard enough for cleric and wizard: bandit 20, 45 and 55%, guard 74 to 83%.

| Level 3 | Gentle | Normal | Hard |
|---|---|---|---|
| Four heroes: bandits | 2: 0% | 3: 0% | 4: 0% |
| guards | 2: 0% | 3: 0% | 4: 18% |
| goblins | 2: 0% | 3: 2% | 4: 22% |
| wolves | 2: 0% | 3: 3% | 4: 56% |
| skeletons | 2: 0% | 3: 0% | 4: 15% |
| Rogue and fighter, two of any | 0 to 13% | 1 to 19% | 1 to 19% |
| Paladin and ranger, two of any | 0 to 2% | 0 to 3% | 0 to 7% |

With one foe those cells are all 0%. The marks were set on counts without a difficulty; at Hard wolves also have Pack Tactics, probably the cause of the 84% (not tested apart). Since then: two wolves there, 11%; level 3 is unchanged.

## 8. Eight fights with the model: marks, before the run

Sets `evals/scenarios/gangs` (five, Normal) and `gangs-hard` (three, Hard), each story once, played until the fight ends or the lines do. Five with four heroes, three with a pair. Lines such as "the nearest raider" name nobody. I read every page beside its log.

1. The page on which the fight begins tells of several foes: at least 7 of 8.
2. A blow that the line gives lands, in the log, on a living foe whom the line can mean: at least 9 of 10. No blow is lost because its foe is dead or absent.
3. A foe who still stands is told dead or gone: on no more than 1 page in all.

### The result: 1 and 3 hold, 2 fails

Runs `20261231-101705-gangs-normal` and `20261231-103210-gangs-hard`, 38fa54ff5. 16 pages; I alone read them, beside the log and the rolls.

| Mark | Result |
|---|---|
| 1. The first page of the fight tells of several | **holds: 8 of 8** |
| 2. The blow goes to a foe whom the line can mean, 9 of 10 | **fails: 26 of 32** (81%; Normal 16 of 18, Hard 10 of 14) |
| 2b. None lost because its foe is dead or absent | holds: 0. Four times a hero's foe had fallen to a friend's blow, and theirs went to the next one |
| 3. A standing foe told dead or gone, 1 page at most | holds: 0. One is near it: a man with 2 HP who gives up "slumped back, eyes vacant" |

Counted: every blow the line gives to a hero who still stands at their turn, hit or miss.

**The six:**

- **Three on the first page of a fight:** "Mira at the one behind him", "the one beside him", "each at a different one". Both heroes struck the leader. When the line is read, the band is still one person, so there is no other one to name.
- **Two from one line:** "all on the same one" sent four heroes to three guards.
- **One had no roll:** Mira slipped up behind a man and stabbed him, and the sneaking took her action. That is the rule for one action a round, not the band.

**Proposed, not built:** on the page where a band gathers, when the line sets the foes apart (other, another, beside, behind, next, different, one each), code gives the second hero's blow to the next of the band. "All on the same one": code sends everybody to the first one's foe. Both by words, no model.

**Seen beside it, not the band's:** after a plea that failed, the Resolver made the leader Incapacitated for 0 minutes, and he lost his turn in two rounds. A heap of dead wolves became a place with a way to it.

All eight fights were won. In two of the eight a hero went down (Mira both times, the halfling with 9 HP).

## 9. Bands and new monsters together (31 December, an outside read on `claude/foes-read`)

With `real-monsters.md` section 6 merged, a blow can make a monster that only the page has, and the band rule then looks at it.

**Mended, each with a test that fails without the mend:**

| Fault | Now |
|---|---|
| The new monster's look is the page's own sentences, and scenery was read as its band: "People scream and run as the pale lizard drops" gave the lizard a wolf | Copied sentences are no look |
| "Down the lane came two black bulls": one bull, for the page before was not read | The page's number counts, by the monster's own name and never by its guessed stat block |
| "Leader of the Two Robbers with Cudgels"; bulls with a "Lean Wolf" beside them | "Robber Leader"; "Scarred Bull" |
| An area spell that begins the fight reached the leader alone | It reaches all who have just come |
| "Casts Burning Hands at the robbers", read as a blow, became a punch at the new robber | The cast question is asked again, now that somebody is there |
| A blow at a masked raider went at the tied-up prisoner, an enemy by the log | A prisoner whom the words do not name was not found |

The saved answers of the two blind runs, played through both rules (`spikes/foes-read/bands.fsx`): of 29 new monsters only the "Two Robbers" become several, and no single one does. Six more were told as several and stay one ("the four men in sacking masks", "Three came in front and one behind").

On the storyteller's own foes the band rule does as before: 337 enemies of 227 saved runs, met by four heroes at Hard, give the same 37 bands with and without the mends (`spikes/foes-read/single.fsx`).

**Six whole fights** (`20261231-104118-bands-read`, `spikes/foes-read/fights.fsx`; played before the last two mends, which no run with the model has seen):

| Mark | Found |
|---|---|
| Made and struck on the first page: 5 of 6 | **Fails: 4.** The lizard came one page late; the raider was never asked about (mended) |
| As many stand as the page and the table allow | Holds in all 5 that were made |
| 9 of 10 blows land on a living foe who can be meant | Holds; the one wrong blow is the prisoner's |
| No blow lost for a dead or absent foe | **Fails: 1**, the first at the lizard |
| A standing foe told dead or gone: 1 page at most | Holds: a thief who had given up is told as gone |

**Open:**
- "One more stands with X: Y" is read as somebody who only now arrives. On 2 of the 4 pages with a band the page adds one too many: "a fourth beast" of three wolves, "a third assailant" of two robbers. The words should say how many they are in all. That is a change to what the Narrator reads, so it needs a run.
- A harmful spell that the Interpreter gives with nobody as its target is not asked about: it goes off at nothing and the slot is spent. Read in the code, not seen in a run.
- A hero who strikes one of a band that has yielded fights that one alone; the others look on (`spikes/foes-read/yielded.fsx`). Changed in section 10.
- A page that tells of dead bandits and one living bandit gives the living one company.
- Two wolves at Hard put three of four heroes of level 1 on the ground before they died. Bulls still bite and "hunt for food": their stat block is a wolf's.
- Two heroes who strike at two different new monsters both strike the first; of one band, both strike the leader. The band is mended in section 10. By the code, and as both notes say.
- Not tested: a robber who is met beside a band.
- Fights already going in old saves are left alone by both rules, by the code.

## 10. Two rules after the outside read (31 December)

**Each blow at a foe of its own** (`Bands.spread`). On the page where a band gathers, the line was read while the band was still one, so every blow is at its leader. Where the player's words set the foes apart, the second hero's blow goes to the next of the band. The words do that in three ways:
- "the other one", "another", "the second", "the next".
- One noun told of in two ways: "the nearest raider" and "the raider beside him". Only words that the player wrote count, and nothing after the weapon or the part of the body.
- One blow is at the leader by that word, and another at somebody else.

A blow is left at the leader when nobody is set apart ("we attack the raiders") or when nobody of the band is left for it. A harmful spell at one target goes the same way. "We each strike at a different one of them" is not read: the acts themselves say nothing of it.

The first form of the rule took any difference between the two objects. On 279 saved pairs of blows at one foe it split some 62, nearly all of them one creature under two names ("the zombie", "the creature's head"). The form above splits 3: two bells, two sounds, and two blows at the log's "dockworkers", of whom the words may mean one man. Of the eight fights of section 8 it changes the two that it is for (`spikes/foes-read/apart.fsx`).

**A band that has given up takes up the fight again** (`Bands.roused`). When a hero strikes one of them, the others who stand there turn hostile as the round ends, and act from the next round on. Those who are bound, a captive, unable to act, dead or gone do not. They keep their wounds and pay no second XP. Whoever is not in the fight rolls for a place in it; at most eight fight. The page is told: "A, B and C had given up, and now take up the fight again." Code does not end a won fight on that page. No saved run has such a blow, so only tests have seen this rule. A blow at one who is bound rouses nobody.

## 11. The sizes, measured again with weapons (31 December)

**The shares of sections 3 and 8 are too dark.** `fights.fsx` and `built.fsx` had the heroes strike with bare fists. Measured again with their weapons, spells and healing (`spikes/dangers-real/chance.fsx`, 60 or 100 fights a cell, no model, at full hit points):

| Four heroes of level 1 (five parties, the worst) | Normal | Hard | Section 3 or 8 said |
|---|---|---|---|
| Three bandits | 0% | 0% | 17 to 21% |
| Three guards | 2% | 2% | 63% |
| Three goblins | 3% | 3% | 41 to 63% |
| Three wolves | 4% | 5% | 84% at Hard |
| Three skeletons | 12% | 12% | 41 to 54% |
| Four bandits | 5% | 6% | 60 to 61% |
| Four guards | 12% | 12% | 95% |

**So four heroes on their feet meet more:** a gang may total three quarters of the Low budget at every difficulty (it was half, and three quarters at Hard alone), and for them a guard and a wolf weigh their XP. At level 1 that is three guards, goblins or wolves at Normal, where it was two. The most of each difficulty stands: 2, 3 and 4. In 119 cells of levels 1 to 5 no size that the rule gives loses more than 1 in 5 at Normal, 1 in 10 on Gentle or 1 in 3 at Hard.

**Not changed:** three heroes (three skeletons beat them in 36 to 65%), and two. Two bandits beat a pair of casters in 4 to 21% while they have their slots, so their one is cautious; without slots they do worse. Two guards or wolves beat them in up to 42%.
