# The plan's dangers can be fought (#582)

31 December. **Counts, a plan, and what is built** (sections 9 and on). Scripts: `spikes/foes-582/count.fsx` (no model), `spikes/gangs-582/fights.fsx`.

**In short.** Whoever a story's plan means as its danger is made as a commoner with 4 hit points who bears nobody ill will. So the rule that lets a foe attack never sees them. Roads rarely bring a foe, and nights never do. The end of an act pays no experience.

## 1. The count

528 different stories of 20 pages or more, 18,729 pages: every saved run since 24 December but the blind sets, the mechanics sheet and the known adventures, and eight stories played by hand. Many runs play the same few openings again, and some sets were written to have a fight. So the shares say more than the totals.

| The danger of an act (the owner of its front) | |
|---|---|
| Planned | 1,025 |
| Made in the world | 328 |
| With the party on at least one page | 269 |
| Ever hostile | 33 |
| Ever in a fight | 24 |

**Their stat blocks.** Code made 300 of the 328 from the plan: 297 commoners, 2 goblins, 1 ogre. Pages made the other 28: 6 commoners and 22 with a real block (13 bandits, 3 bandit captains, 2 zombies and four others).

| Also in the plan | Made | Commoners | Ever in a fight |
|---|---|---|---|
| Other creatures | 124 | 113 | 1 |
| Other groups | 35 | 35 | 4 |
| Other people | 639 | 593 | 39 |

Bands are bandits since `c403c056c`; these stories are older.

**150 acts ended.** The party had met the danger of 70 of them. It was ever hostile in 5 and fought in 4.

**What the dangers are.** Of the 1,025, 431 are different. One blind reader (Sonnet) sorted 120 of those by what a fair game master would do if it came to blows:

| | Of 120 |
|---|---|
| A creature with a body | 37 |
| A band | 19 |
| One fighter | 14 |
| One with magic | 5 |
| A person dangerous by office, money or schemes | 39 |
| Workers or scholars | 2 |
| Nothing to fight (a fog, a sickness) | 4 |

So 75 of 120 should have a real block, and 41 are rightly commoners. The reader took them by their words, not by the plan's own label: some wights are "persons" there.

## 2. How often a foe reaches the party

| | All | By hand (8) | The player-bot's long runs (45) |
|---|---|---|---|
| Pages | 18,729 | 409 | 1,296 |
| Pages with a hostile where the party is | 20% | 14% | 14% |
| Fights | 315, one in 59 pages | 19, one in 21 | 32, one in 40 |
| Stories with no fight | 281 of 528 | 2 of 8 | 20 of 45 |

**Whose fights the 315 were:** 236 with somebody whom a page or the opening made, 44 with others of the plan, 28 with an act's danger, 7 with a threat on the road.

**Roads:** 111 stops on the way, 16 of them a threat (one in seven).
**Nights:** 681 long rests. A rest has no way to bring a foe: a night event is never an attack, by a written decision (`night-events.md` section 2).
**The long evening story:** 98 pages, 13 nights, 2 stops on the road, no threat, no fight.

## 3. Where it is decided

1. **The block:** `CastMade.creation` gives a block only when the name or role says it (`BandWords.block`). Everyone else has none, and none is a commoner. The creature question (#406) is asked only of those whom a page makes.
2. **The attitude:** the same function makes everybody Indifferent.
3. **The attack:** `Dangers` asks its question only of a Hostile foe (warning, the player's answer, strike). An Indifferent danger is never asked about, so it never strikes. The party has to begin.
4. **The road:** a threat weighs 4 at Normal and 6 at Hard, among about 40 for the other stops. It draws bandits and beasts from a list, never the act's own.

Points 1 to 3 are one fault. **A better block alone would bring no more fights**, and a hostile commoner would die of one blow.

## 4. Experience without a fight

| What | Today | In the 528 stories |
|---|---|---|
| A job done (`CompleteQuest`) | High: 100 each at level 1 | 8 times (39 jobs taken) |
| The storyteller's award (`AwardXp`) | always Low: 50 each | 158 times; asked for on 170 pages, refused on 4 |
| Foes beaten, driven off or won over | their XP, shared | 171 times, 21 each on average |
| An event of the plan | **nothing** | 957 happened |
| An act's turning point | **nothing** | 150 acts ended |
| A side job past its climax | nothing of its own; its quest pays | none taken |

- **They did not fail in the evening's story; there is no rule.** Three acts ended there and ten events happened: 0 XP each. Its one job was never closed. No award was asked for, so none was refused.
- 271 of 528 stories gave no experience at all. One of 528 reached level 2 by its own deeds, after eight fights in 54 pages. (One other began at level 5.)
- Level 2 needs 300.

## 5. How strong may a danger be

**The shares of this section are wrong (31 December): the heroes struck with bare fists. Section 18 has the right ones.**

60 fights for each cell at Normal, by the rules alone: weapons only, no spells, healing or flight, so too dark, most of all for the cleric and the wizard. Share lost against **one** foe:

| | Cleric, wizard | Rogue, fighter | Paladin, ranger | Four heroes |
|---|---|---|---|---|
| Level 1: tough (100 XP) | 96% | 41% | 23% | 1% |
| scout (100) | 96% | 25% | 10% | 0% |
| ghoul (200) | 100% | 70% | 48% | 6% |
| dire wolf (200) | 98% | 65% | 46% | 6% |
| bandit captain (450) | 100% | 93% | 80% | 46% |
| animated armour (200) | 100% | 93% | 86% | 40% |
| specter (200) | 100% | 95% | 75% | 55% |
| shadow (100) | 98% | 53% | 26% | 0% |
| Level 2: ghoul (200) | 98% | 36% | 16% | 0% |
| goblin boss (200) | 91% | 30% | 3% | 0% |
| animated armour (200) | 98% | 78% | 53% | 0% |
| specter (200) | 100% | 78% | 46% | 1% |
| bandit captain (450) | 98% | 85% | 63% | 1% |

For a pair at level 1, 100 XP is already hard and 200 is too much. For four, 200 is fair for a ghoul or a wolf and 450 is not. That is the SRD's **Low budget** of the party: 50 for each hero at level 1, 100 at level 2, 150 at level 3. A stray foe may weigh half of it today (`Dangers.limit`).

**XP alone is not enough.** A specter and an animated armour take little harm from weapons, and beat parties that a ghoul of the same XP does not. So they weigh double here, and a shadow one and a half. Of the ten blocks tried, those the rule would then pick are lost to by no more than about four in ten (cleric and wizard apart), and by four heroes in no more than 6%.

The cleric and the wizard lose to everything here. A real fight with their spells must be played before their number means anything.

## 6. The plan

**Slice 1. The danger is somebody.** One change, in three parts that need each other.

- **What it is**, asked when the act is written, in the plot step, so no turn waits. For the owner of a front, and for each creature of the plan. A closed question in both orders, from name, role and wants: a creature, a fighter, one with magic, no fighter, nothing with a body. The answers are letters, since the odds are read from the first token. A creature gets #406's two questions next. Bands stay with the word rule. Unsure: today's commoner.
- **How strong**, by code, when it is made and not when it is planned: the strongest block of its kind that weighs no more than the party's Low budget, with the weights of section 5. Ladders: a fighter is a bandit, scout or tough, bandit captain; magic is a cultist, priest acolyte, cultist fanatic; a creature has its own list with weaker stand-ins already. When the party has gained a level since, and nobody has fought it yet, it is fitted again. The encounter budget holds as it does now.
- **What it wants of the heroes**, a second closed question, in letters too: attacks them, only if crossed, never. Then the rule that exists does the rest: a page shows the threat, the player answers, and only then does it strike. The other two answers stay Indifferent.
- **When it turns Hostile:** not when it is made. The plan's people are made where the party stands at that moment (`ArcStep.siteRoutes`), in full view, so a Hostile one would threaten there and then. It turns when the event that needs it opens, at that event's place. So the danger waits there, however slowly the player explores. Four in five owners are needed by an event (824 of 1,027, one more run being saved by then), 760 by the turning point itself. The other fifth never turns by code; a page may still turn them.

The 41 of 120 who are no fighters stay commoners, and that is right: a clerk is beaten by finding him out.

**Slice 2. A turning point pays.** The end of an act pays each hero a High award, once, as a job does. Three acts are then 300, which is level 2. By code, no model. In the evening's story the acts ended by arriving somewhere, so there it would have paid for walking: the fault is in how those events end, and not a reason to pay nothing, but it should be known. Events before the turning point pay nothing, so that there is one rule to know.

**Slice 3. The road.** When the act's danger is a band or a beast that attacks, a threat on the road is one or two of theirs, by the same limit as today. **Not in it, a question for Ryan:** a threat could weigh more after a long stretch with no fight. That is a kind of clock, and the rule is no forced clocks. Without it a story with two stops has no threat about seven times in ten.

**Slice 4. Nights: ask Ryan first.** "No attack" in the night is a written decision, and so is that resting is never punished (`night-events.md` sections 2 and 7). A foe at night breaks both. My advice: only in a camp on the march or in the wild, once an act at most, with a warning on the page, and the long rest still counts once the foe is dealt with. In a bed under a roof, never.

**Order:** 1, 2, 3; 4 and the question in 3 wait for Ryan. Slice 2 is small and can go in at once.

## 7. Marks to set before slice 1 runs

- **The question:** a new labelled set from the plans of our own openings, by two blind readers. No clerk, artist or scholar gets a fighter's block (0). At least 8 in 10 of what both readers call a creature or fighter gets a block of that kind.
- **The strength:** in fights by the rules alone, no pair other than the cleric and wizard loses more than half at Normal, and four heroes lose no more than a quarter.
- **Whole stories:** 8 stories of 40 pages by the player-bot, head and new. The party meets the danger of an act that ended as often as today (70 of 150), and fights it, drives it off or deals with it in words in at least half of those. No hero falls to a danger that no page had shown first.
- **Too many fights** counts as a failure too: no more than one in 12 pages.

## 8. What I did not check

- One reader sorted the dangers, not two, and nobody has checked the labels.
- I did not read the pages of the 245 dangers that the party met and never fought, so I cannot say how often the page told of a blow that the log did not have.
- Why 31 of the 39 jobs never closed.
- No model was used, and neither question has been asked of Gemma.

## 9. Slice 2 is built

`Xp.turningPointXp`: a High award for each hero when an act's turning point happens, once. When a great moment waits for a deed (`deed-turns.md`), the deed pays, won or at a price; an act that is left, or that ends since the danger beat the party and went, pays nothing.

## 10. Slice 1 as built

The coordinator said yes to slice 1 as written, to slice 3 without a weight that grows, and put slice 4 to Ryan.

| | |
|---|---|
| Who is asked about | the owner of the front of the act in play, and the plan's creatures; at most three after a page (`Menaces.unjudged`) |
| The questions | what is it (creature, fighter, magic, one who does not fight, nothing with a body); does it attack of itself. Letters, both orders. A creature then gets #406's two questions. From 0.2 of the odds for "does not fight" on, no block (`MenaceStep`) |
| No answer from the model | nothing is written down, and the next page asks again |
| The strength | the first block of its list that weighs no more than the Low budget; half of it for a hero alone (`Menaces.limit`, section 18) |
| Where it gets it | whoever makes them: the plan, or a page (`Decide.newNpc`). One made before, or before a new level, is fitted if unhurt (`CastMade.fitted`) |

**One change to the plan: when it turns.** Section 6 said: when the event that needs it opens. Then nobody Hostile may come in with an event, and no event is told on top of a danger, so the turning point itself would not be told. Now it turns once *every* event that needs it is over, one of them told (`Menaces.rising`). So it is always on a page first. In 532 saved stories 178 of the 366 owners of a first act are needed by that act alone; 80 are needed later too and wait; 108 are needed by no event and never turn by code.

**Found while building:** `Dangers` shuts out everybody of the story's own cast. So a block and a bad temper alone would have done nothing. One who has turned is a foe like any other there, by weight against the whole Low budget and not half of it.

**Not in it:** a campaign file's own people (the file says who fights). The danger of the *last* act cannot strike yet: the book closes on the page after its last event. It can once `deed-turns.md` is in.

## 11. The marks, written before the first run

**The question.** `evals/menaces/tune.json`: the 120 dangers of section 1 with what the blind reader said they are. One reader, not two: only one more reader is allowed for this work. `Desk` (24 clerks, scholars, artisans, merchants) and `Attacks` (20 yes, 16 no, the rest open) are my own labels, made before any run and not blind.

| | Mark |
|---|---|
| Of the 24 at a desk, with a block | 0 |
| Creatures with a creature's block | 8 in 10 |
| Fighters and those with magic, with a person's block | 8 in 10 |
| Those who attack by their words, said to attack | 8 in 10 |
| Those who do not, said to attack | no more than 2 in 10 |

The wording may be mended on this set. Then it is frozen, and 60 other dangers of saved plans are judged once; the fresh reader at the end labels them without seeing the answers. The same marks hold there.

**The strength** (rules alone, 60 fights a cell at Normal): with the block that code picks, no pair but casters alone loses more than half, and four heroes no more than a quarter. For a cleric and a wizard: two fights with their spells, played, before their half of the budget is raised.

**Whole stories**, 8 of 40 pages by the player-bot, head beside new:

| | Mark |
|---|---|
| Acts that end by their turning point | at least as many as head, less one |
| Of the acts ended in new with a danger that has a block and attacks: fought, driven off, or dealt with in words | at least half of those that the party met after it turned |
| A hero falls to a danger that no page had shown | 0 |
| Fights | no more than one in 12 pages |

**A second set, added before any story was played.** The player-bot seldom ends an act in 40 pages, so the eight stories may hold no danger that turns. `evals/scenarios/danger-told`: seven saved stories, each from three pages or so before the last event that needs its act's danger, 14 pages on by the player who follows leads, head beside new, one seed. Three bands, a hound, a walking armour, a scavenger and a gondolier in debt.

| | Mark |
|---|---|
| A danger judged to attack, once its events are told | it turns on the next page in all |
| Of those that turned and were where the party was within the pages left | at least half are fought, driven off or talked down |
| Strikes with no page before that showed the danger | 0 |
| The gondolier in debt | does not attack |

The eight long stories: `evals/scenarios/danger-long` (Bell and Compass, 40 pages, the player who follows leads), seeds 11 to 14, Normal.

## 12. The strength, measured

**These shares are wrong too: `strength.fsx` ordered `Attack(foe, None)`, a bare fist. The script is gone; section 18 has the right ones.**

`spikes/dangers-real/strength.fsx`, 60 fights a cell, no model. **The first mark was missed.** With the block that code picked, pairs of fighters lost more than half to a giant spider (55 to 86%), a giant octopus (31 to 71%), a dryad (33 to 81%) and, at level 1, a venomous snake (26 to 60%); four heroes of level 1 lost 41, 43 and 35% to the first three. Their XP hides that a held, charmed or poisoned hero does not strike back. They now weigh two and three times their XP, as the specter does.

**After that both marks hold.** The worst for a pair of fighters is 50% (a dire wolf at level 2, a gray ooze at level 1); four heroes lose no more than 25% to anything. A cleric and a wizard who only hit lose 38 to 93% at level 1, with half the budget: their spells are not in it (section 15).

## 13. The questions, measured

On the set of 120, one pass each. Runs `20261231-112920-menaces-1` and `20261231-113224-menaces-2` (a new wording of one answer of the second question: guards and those who silence witnesses had not been taken for attackers).

| | Mark | First | Second |
|---|---|---|---|
| At a desk, with a block | 0 of 24 | 0 | 0 |
| Creatures with a creature's block | 8 in 10 | 37 of 37 | 37 of 37 |
| Fighters and magic, with a person's block | 8 in 10 | **12 of 19** | **12 of 19** |
| Said to attack, of those who do | 8 in 10 | **15 of 20** | 20 of 20 |
| Said to attack, of those who do not | 2 in 10 | 0 of 16 | 0 of 16 |

The mark on fighters is missed and stays missed. The seven are a gondolier with a taste for relics, a scholar with a stolen spell, a thief, a scavenger: between a schemer and a fighter, and the two orders of the question do not agree. They stay commoners, as today. The wording is frozen here.

**Sixty unseen dangers**, one pass with the frozen wording (`20261231-120933-menaces-blind`), labelled by a fresh reader who saw no answer. The set is spent.

| | Mark | |
|---|---|---|
| At a desk, with a block | 0 | **1 of 15**: "a group of scholars practicing prohibited canal-tide magic", as a cult's leader, who does not attack |
| Creatures with a creature's block | 8 in 10 | 15 of 18; the three are goblins, taken for people who do not fight |
| Fighters and magic, with a person's block | 8 in 10 | **3 of 11** |
| Said to attack, of those who do | 8 in 10 | 6 of 7 |
| Said to attack, of those who do not | 2 in 10 | 0 of 22 |

So nobody is made an enemy wrongly, and creatures are found. The miss is one-sided: debt collectors, smugglers and scavengers whom the reader would let fight stay commoners. All eight are open or peaceful, so none would have turned.

## 14. The seven told dangers, first run: a mark missed

Run `20261231-113549-danger-told-new`. Two of the seven attack by the answers (the hound, the Syndicate). Both had their last event told, and **neither turned: 0 of 2**. They had never been made. A person whom an event needs is made only if the page's own answer makes them. Without that the event counts as told, and its danger does not exist. In saved stories it is so for 18 of 90 owners whose events are over.

**The mend** (`Menaces.unmade`): one who would attack and was part of the event that the page has just told, but whom nobody made, is made there. Not where a foe stands already, and not on a later page. The warning still comes first.

**The second run, with the mend:** `20261231-122029-danger-told-new-2`. Three who attack had their last event told. One was made and turned on that same page (the Black Sludge, an ooze; the last page of its story). Beside the other two a foe that a page had made stood already: a beast in the hound's place, which was fought, and two of the Syndicate's own people. So by the letter the mark is **missed again: 1 of 3**. The gondolier attacks nobody, and no strike came unshown.

**Found there:** the Syndicate's scout and guard stood Hostile beside the party for over twenty pages and never struck. Together they are 125 XP, and an ordinary danger may weigh half the Low budget, 50 for two heroes of level 1 (`Dangers.limit`). A page may make a foe of any strength, and one over the limit is a threat for ever. Not changed here.

**Played on**, set before the run: `evals/scenarios/danger-after`, from the page on which the Sludge turned, ten pages, three seeds. Marks: it is warned of before it strikes in 3 of 3; it is fought, driven off or left behind by the heroes in 3 of 3; no hero dead in more than 1.

## 15. A cleric and a wizard with their spells

Run `20261231-141948-danger-casters`: Ysolde and Fenn, level 1, against one foe of the whole Low budget (100 XP, twice what code now gives them), Normal, three seeds of each fight. **Five of six won**, three of them on the first page. The sixth killed Fenn and felled them both: the tough went first and felled Fenn before he cast. By weapons alone the same foe beats them in 96 fights of 100.

So half the budget is weak for them while they have their spells, and right when the spells are spent. Six fights are few. Their half was taken away after this (section 18).

## 16. Played on from where one turned: the storyteller was not told

Run `20261231-153427-danger-after`, ten pages from the Black Sludge's turn, three seeds. **Warned of before it strikes: 0 of 3** (mark 3 of 3). It stood Hostile at the cave's mouth for two or three pages while the heroes looked at its slime, and no page showed it. Then they left. Nothing told the storyteller that it had turned. In seed 2 a second danger, the Hollowed Shards, turned on page 46, was shown on 47 and was about to strike on 48, as it should be. Nobody fell.

**The mend** (`Dangers.turned`, a line in the page's note, `NotebookPrompts.dangerLines`): while one that has turned is with the party and no page has shown it, the next page is told to show it, close and threatening, with no blow. The rest is the old rule: a warning, the party's answer, then the strike.

**The marks, before the run:** the same story, three seeds, ten pages.

| | Mark |
|---|---|
| The Sludge is shown threatening on the first page after it turned | 3 of 3 |
| No blow by a danger before a page has shown it | 0 |
| It is fought, driven off, talked down or fled from | 3 of 3 |
| The party falls | no more than 1 of 3 |

**All four hold, on the story and the seeds that the line was written for** (run `20261231-155300-danger-after-2`; it has been seen in no other story): shown on the first page after it turned in 3 of 3, about to strike on the next, then fought and beaten in 3 of 3. One hero went down in one fight, nobody died.

## 17. An outside read (31 December)

No model. Each fault has a test that failed before its mend (`MenaceTests`, `MenaceStepTests`), but for the weights, which were measured. Worst first:

1. **A danger was made anew just after its people were beaten**, when a page had brought them under other names: nobody hostile was left there, so `Menaces.unmade` made one. None is made within three pages of a fight.
2. **One whom the party had beaten, spared, tied up or handed over turned on it again** once the last event was told, and a prisoner without a scratch got a new block with new arms at the next level. Whoever is paid for (`PaidFoes`), bound or captive is dealt with.
3. **Two dangers armed after one page were given the same crossbow**, and only one held it: 96 of 659 states of saved stories, none now. They are armed one after another.
4. **Two dangers of one event turned together**, each as heavy as the whole Low budget. They turn one after the other, and not beside a stray foe when all would be too many.
5. **One who was won over by words on the very page of the event turned after it** (`Menaces.turning`).
6. **One who waits for the party with a job turned meanwhile**, and the job had no end. Not before the job is over.
7. (A weight for three foes, set from the wrong numbers of section 12; taken back in section 18.)
8. **One whom nobody had made was made in a safe place**; and **a companion who is the plan's danger still had people on the road**. Neither now.

**What held.** Whole turns (`MenaceStepTests`): told, turned, warned, the player's page, and only then the fight; no fight when no page warned, when it was answered, or when the party walked away. Old stories: the step was put after the middle and the last page of saved stories with canned answers (every danger a fighter who attacks): 45 turned in 659 states, 13 of them beside the party, 7 of those in a safe place, where only one who was there before can strike. A turning point's XP is in the log, so by reading it goes with a torn page and is paid once; a test has the page and the step after it, none has the tear.

**Left.** The night attack (slice 4) is not in this branch and was not read. A page may bring the danger in under another name as nobody's enemy, and then a second one is made. Won words on the page of the event count whatever they were about.

## 18. The chance to win (31 December)

**The rule** (coordinator): at full hit points a party loses at most 1 fight in 5 at Normal, 1 in 10 on Gentle and 1 in 3 at Hard. The Low budget is only the upper bound.

**What was wrong.** The script of sections 5 and 12 had every hero strike with bare fists: the rogue at +1 for 1 point, where the shortsword is +5 for 1d6+3. The weights, the half budget for casters and the ban on skeletons for casters rested on such numbers or on casters without spells.

**Now** (`spikes/dangers-real/chance.fsx`, no model, about 1 million fights by the game's own rules): the heroes that `Creation` makes, with their weapons, cantrips, spells and healing. They use no feature that must be asked for (Rage, Second Wind, Hex) and never flee, so a player does better. The foe is alone.

- **The Low budget keeps the rule for nearly every pair**, casters too. A rogue and a fighter of level 1 lose to a tough in about 5% of the fights, not 49%.
- **These weigh more than their XP:** a venomous snake three times; an animated armour, a ghoul, a giant octopus, a giant spider and a shadow one and a half times. The specter, the dryad, the goblin boss and the bear weigh their XP again.
- **A hero alone gets half the budget.** At levels 1 and 2 that is still too much for some: there is no weaker foe than 25 XP.
- **No four lost more than 2% to anything the budget allows.** A danger is no danger to four heroes. Not changed.
- A skeleton may meet casters alone again (15% at most).

**Still over the rule:** at most a few pairs with a warlock, who has no Hex here, and the two warlocks. A share of 60 fights is unsure by about 5 points.

**Several foes** weigh more than their sum, for each has a turn. Six pairs of level 1 at Normal, mean and worst share lost: two bandits 5 and 13%, two wolves 14 and 28%, two skeletons 36 and 55%, four bandits 57 and 88%, four giant rats 72 and 98%. So beside the plan's danger two foes count one and a half times and three or more twice (`Menaces.weighed`). What an ordinary danger may total, half the Low budget, is as it was, but a venomous snake now weighs its three times there too.

**Casters alone with no slot left** lose far more: fifteen pairs, mean at Normal, a tough of level 1 44%, a skeleton 34%, at level 2 a dire wolf 39% and a dryad 68%. So for a danger's attack they are worn out, like the badly hurt.

**Wounds** (`Dangers.isWorn`): no danger begins its attack while half or more of the living heroes have less than half their hit points. It stays *warned*, for as long as the players like, and strikes only after a page on which they are fit again and do not answer. If the heroes strike first there is a fight. While it waits they may rest beside it (`RestBeside`), or a party with no way out could never end it; after a long rest it gives way, by the old rule. This holds for every danger, not only the plan's.

**The table.** The worst share lost, Normal / Hard / Gentle, to any single foe that the weights and the limit allow. 40 or 60 fights a cell; foes far under the budget were not played. The fours are five parties, not all. Cells of 40 fights were played before the casters knew what a foe is immune to, so they are too dark if anything.

**Four heroes**

| Party | Level 1 | Level 2 | Level 3 | Level 4 | Level 5 |
|---|---|---|---|---|---|
| fighter, cleric, rogue, wizard | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |
| barbarian, bard, monk, ranger | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |
| druid, paladin, sorcerer, warlock | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |
| bard, cleric, sorcerer, wizard | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |
| fighter, ranger, rogue, rogue | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |

**Two heroes**

| Party | Level 1 | Level 2 | Level 3 | Level 4 | Level 5 |
|---|---|---|---|---|---|
| barbarian, bard | 3 / 5 / 0 | 3 / 3 / 1 | 5 / 5 / 0 | 2 / 11 / 0 | 1 / 16 / 0 |
| barbarian, cleric | 7 / 8 / 1 | 6 / 10 / 2 | 11 / 15 / 1 | 5 / 15 / 0 | 1 / 11 / 0 |
| barbarian, druid | 10 / 10 / 0 | 3 / 5 / 3 | 3 / 3 / 0 | 2 / 10 / 0 | 0 / 8 / 0 |
| barbarian, fighter | 5 / 10 / 0 | 5 / 5 / 0 | 8 / 8 / 0 | 2 / 5 / 0 | 0 / 11 / 0 |
| barbarian, monk | 2 / 3 / 0 | 3 / 3 / 0 | 1 / 1 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |
| barbarian, paladin | 3 / 5 / 3 | 5 / 5 / 0 | 8 / 5 / 0 | 2 / 5 / 0 | 0 / 8 / 0 |
| barbarian, ranger | 1 / 6 / 0 | 5 / 5 / 1 | 1 / 5 / 0 | 0 / 5 / 0 | 0 / 6 / 0 |
| barbarian, rogue | 5 / 6 / 0 | 8 / 8 / 1 | 6 / 8 / 0 | 2 / 2 / 0 | 0 / 3 / 0 |
| barbarian, sorcerer | 7 / 18 / 0 | 3 / 10 / 0 | 10 / 8 / 1 | 2 / 15 / 0 | 0 / 11 / 0 |
| barbarian, warlock | 8 / 18 / 2 | 15 / 15 / 6 | 5 / 26 / 0 | 5 / 8 / 0 | 0 / 11 / 0 |
| barbarian, wizard | 10 / 20 / 0 | 6 / 7 / 2 | 10 / 12 / 1 | 2 / 15 / 2 | 0 / 10 / 0 |
| bard, cleric | 15 / 18 / 8 | 5 / 5 / 2 | 5 / 5 / 0 | 0 / 8 / 2 | 2 / 15 / 0 |
| bard, druid | 20 / 20 / 8 | 5 / 7 / 2 | 0 / 2 / 0 | 2 / 7 / 2 | 0 / 10 / 0 |
| bard, fighter | 2 / 5 / 0 | 5 / 5 / 0 | 3 / 3 / 0 | 5 / 11 / 2 | 1 / 16 / 0 |
| bard, monk | 3 / 3 / 0 | 1 / 1 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |
| bard, paladin | 15 / 15 / 3 | 5 / 5 / 0 | 1 / 3 / 0 | 0 / 3 / 0 | 1 / 8 / 0 |
| bard, ranger | 11 / 11 / 6 | 6 / 6 / 3 | 1 / 1 / 0 | 2 / 3 / 0 | 0 / 10 / 0 |
| bard, rogue | 11 / 13 / 2 | 6 / 15 / 1 | 8 / 8 / 1 | 5 / 13 / 0 | 2 / 30 / 1 |
| bard, sorcerer | 12 / 12 / 5 | 7 / 7 / 0 | 5 / 6 / 0 | 5 / 11 / 0 | 1 / 21 / 0 |
| bard, warlock | 16 / 23 / 7 | 16 / 20 / 8 | 1 / 13 / 0 | 12 / 18 / 5 | 3 / 40 / 0 |
| bard, wizard | 15 / 15 / 5 | 2 / 7 / 0 | 1 / 5 / 0 | 5 / 15 / 2 | 1 / 28 / 0 |
| cleric, druid | 7 / 15 / 5 | 3 / 5 / 1 | 1 / 7 / 0 | 2 / 10 / 1 | 0 / 15 / 0 |
| cleric, fighter | 2 / 8 / 0 | 6 / 6 / 1 | 8 / 13 / 3 | 0 / 7 / 0 | 0 / 10 / 0 |
| cleric, monk | 1 / 6 / 0 | 3 / 3 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 1 / 0 |
| cleric, paladin | 3 / 11 / 1 | 0 / 2 / 0 | 6 / 5 / 3 | 2 / 5 / 0 | 0 / 3 / 0 |
| cleric, ranger | 6 / 13 / 5 | 3 / 3 / 2 | 3 / 15 / 3 | 2 / 10 / 0 | 0 / 6 / 0 |
| cleric, rogue | 7 / 10 / 2 | 5 / 5 / 1 | 8 / 15 / 2 | 5 / 7 / 0 | 1 / 25 / 0 |
| cleric, sorcerer | 10 / 12 / 2 | 3 / 3 / 0 | 3 / 5 / 1 | 0 / 6 / 0 | 0 / 26 / 0 |
| cleric, warlock | 17 / 21 / 5 | 10 / 17 / 3 | 10 / 38 / 8 | 2 / 18 / 0 | 0 / 26 / 0 |
| cleric, wizard | 11 / 15 / 2 | 7 / 7 / 0 | 3 / 5 / 1 | 5 / 16 / 0 | 0 / 25 / 0 |
| druid, fighter | 8 / 8 / 0 | 3 / 3 / 1 | 5 / 8 / 0 | 2 / 8 / 0 | 0 / 6 / 0 |
| druid, monk | 6 / 6 / 1 | 5 / 5 / 1 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |
| druid, paladin | 13 / 13 / 2 | 6 / 6 / 3 | 1 / 1 / 0 | 0 / 3 / 0 | 0 / 3 / 0 |
| druid, ranger | 13 / 13 / 5 | 10 / 10 / 3 | 3 / 5 / 0 | 2 / 6 / 5 | 0 / 8 / 0 |
| druid, rogue | 15 / 15 / 3 | 10 / 10 / 1 | 5 / 5 / 0 | 0 / 6 / 0 | 0 / 10 / 0 |
| druid, sorcerer | 16 / 16 / 2 | 10 / 10 / 2 | 3 / 5 / 0 | 0 / 3 / 0 | 0 / 8 / 0 |
| druid, warlock | 18 / 27 / 10 | 16 / 16 / 8 | 5 / 8 / 1 | 10 / 12 / 5 | 0 / 8 / 0 |
| druid, wizard | 20 / 20 / 5 | 2 / 3 / 0 | 0 / 5 / 0 | 5 / 11 / 0 | 0 / 11 / 0 |
| fighter, monk | 3 / 3 / 0 | 6 / 6 / 0 | 1 / 1 / 0 | 0 / 0 / 0 | 0 / 1 / 0 |
| fighter, paladin | 6 / 6 / 1 | 8 / 8 / 1 | 6 / 6 / 0 | 2 / 2 / 0 | 0 / 5 / 0 |
| fighter, ranger | 5 / 5 / 0 | 1 / 6 / 0 | 5 / 5 / 1 | 5 / 8 / 0 | 0 / 5 / 0 |
| fighter, rogue | 8 / 10 / 2 | 6 / 7 / 1 | 8 / 10 / 0 | 5 / 7 / 0 | 0 / 5 / 0 |
| fighter, sorcerer | 5 / 8 / 0 | 3 / 10 / 1 | 3 / 6 / 1 | 5 / 13 / 0 | 0 / 11 / 0 |
| fighter, warlock | 8 / 13 / 1 | 15 / 15 / 3 | 5 / 21 / 0 | 2 / 10 / 2 | 0 / 10 / 0 |
| fighter, wizard | 11 / 11 / 2 | 3 / 7 / 0 | 5 / 7 / 1 | 7 / 13 / 2 | 0 / 8 / 0 |
| monk, paladin | 5 / 5 / 0 | 0 / 2 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |
| monk, ranger | 3 / 3 / 0 | 1 / 1 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |
| monk, rogue | 5 / 10 / 0 | 8 / 8 / 3 | 0 / 1 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |
| monk, sorcerer | 7 / 8 / 0 | 7 / 7 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |
| monk, warlock | 8 / 20 / 0 | 11 / 11 / 3 | 0 / 3 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |
| monk, wizard | 6 / 10 / 0 | 3 / 12 / 0 | 0 / 1 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |
| paladin, ranger | 5 / 5 / 1 | 3 / 3 / 0 | 1 / 5 / 0 | 0 / 6 / 0 | 0 / 0 / 0 |
| paladin, rogue | 10 / 10 / 3 | 3 / 3 / 1 | 6 / 11 / 1 | 2 / 5 / 0 | 0 / 5 / 0 |
| paladin, sorcerer | 10 / 10 / 0 | 2 / 2 / 2 | 5 / 5 / 0 | 0 / 11 / 0 | 0 / 5 / 0 |
| paladin, warlock | 11 / 20 / 2 | 15 / 15 / 8 | 1 / 8 / 0 | 5 / 11 / 2 | 0 / 11 / 0 |
| paladin, wizard | 8 / 10 / 0 | 2 / 5 / 0 | 3 / 5 / 0 | 2 / 11 / 0 | 0 / 8 / 0 |
| ranger, rogue | 8 / 15 / 3 | 6 / 6 / 1 | 5 / 8 / 0 | 2 / 7 / 0 | 0 / 10 / 0 |
| ranger, sorcerer | 8 / 8 / 5 | 2 / 10 / 2 | 3 / 6 / 0 | 5 / 13 / 0 | 0 / 8 / 0 |
| ranger, warlock | 16 / 16 / 6 | 18 / 18 / 3 | 0 / 16 / 0 | 7 / 16 / 2 | 0 / 16 / 0 |
| ranger, wizard | 13 / 13 / 1 | 3 / 5 / 0 | 5 / 6 / 1 | 2 / 16 / 0 | 0 / 13 / 0 |
| rogue, sorcerer | 10 / 21 / 2 | 6 / 12 / 2 | 15 / 20 / 1 | 7 / 18 / 0 | 0 / 31 / 0 |
| rogue, warlock | 20 / 26 / 2 | 26 / 30 / 8 | 5 / 26 / 1 | 5 / 15 / 2 | 1 / 25 / 0 |
| rogue, wizard | 18 / 26 / 5 | 11 / 22 / 1 | 13 / 20 / 5 | 12 / 23 / 2 | 1 / 30 / 0 |
| sorcerer, warlock | 16 / 25 / 1 | 15 / 25 / 5 | 3 / 8 / 1 | 5 / 25 / 2 | 3 / 15 / 0 |
| sorcerer, wizard | 13 / 16 / 2 | 7 / 7 / 0 | 8 / 11 / 3 | 10 / 16 / 2 | 1 / 15 / 0 |
| warlock, wizard | 25 / 36 / 7 | 15 / 25 / 3 | 6 / 17 / 1 | 10 / 36 / 7 | 2 / 25 / 0 |

**Two of one class** (levels 1 and 2, the strongest foes)

| Party | Level 1 | Level 2 | Level 3 | Level 4 | Level 5 |
|---|---|---|---|---|---|
| barbarian, barbarian | 1 / 5 / 0 | 0 / 1 / 0 |  |  |  |
| bard, bard | 13 / 15 / 11 | 3 / 3 / 1 |  |  |  |
| cleric, cleric | 8 / 23 / 3 | 5 / 6 / 1 |  |  |  |
| druid, druid | 16 / 18 / 10 | 5 / 5 / 1 |  |  |  |
| fighter, fighter | 3 / 5 / 0 | 5 / 5 / 3 |  |  |  |
| monk, monk | 1 / 1 / 0 | 5 / 5 / 0 |  |  |  |
| paladin, paladin | 5 / 5 / 1 | 1 / 1 / 0 |  |  |  |
| ranger, ranger | 6 / 6 / 6 | 1 / 1 / 0 |  |  |  |
| rogue, rogue | 15 / 15 / 1 | 13 / 13 / 8 |  |  |  |
| sorcerer, sorcerer | 13 / 13 / 1 | 1 / 6 / 0 |  |  |  |
| warlock, warlock | 33 / 40 / 11 | 43 / 43 / 23 |  |  |  |
| wizard, wizard | 16 / 20 / 3 | 1 / 3 / 0 |  |  |  |

**A hero alone** (half the budget)

| Party | Level 1 | Level 2 | Level 3 | Level 4 | Level 5 |
|---|---|---|---|---|---|
| barbarian | 5 / 5 / 0 | 2 / 2 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |
| bard | 22 / 22 / 10 | 15 / 17 / 5 | 0 / 5 / 0 | 0 / 2 / 0 | 2 / 5 / 0 |
| cleric | 27 / 27 / 10 | 20 / 20 / 10 | 12 / 12 / 7 | 5 / 12 / 0 | 10 / 10 / 5 |
| druid | 25 / 25 / 15 | 25 / 47 / 15 | 2 / 22 / 0 | 7 / 7 / 2 | 0 / 0 / 0 |
| fighter | 10 / 10 / 2 | 7 / 7 / 2 | 2 / 2 / 0 | 0 / 5 / 0 | 0 / 0 / 0 |
| monk | 7 / 7 / 0 | 2 / 2 / 0 | 0 / 0 / 0 | 2 / 2 / 0 | 0 / 0 / 0 |
| paladin | 17 / 17 / 2 | 7 / 7 / 2 | 2 / 2 / 2 | 0 / 0 / 0 | 0 / 0 / 0 |
| ranger | 22 / 25 / 5 | 22 / 22 / 7 | 7 / 7 / 0 | 5 / 5 / 2 | 0 / 0 / 0 |
| rogue | 30 / 32 / 10 | 27 / 32 / 15 | 17 / 17 / 5 | 5 / 7 / 2 | 0 / 5 / 0 |
| sorcerer | 12 / 17 / 5 | 12 / 17 / 0 | 10 / 10 / 0 | 5 / 5 / 0 | 2 / 2 / 0 |
| warlock | 50 / 52 / 20 | 52 / 52 / 30 | 2 / 10 / 2 | 2 / 5 / 2 | 0 / 0 / 0 |
| wizard | 32 / 32 / 5 | 12 / 32 / 0 | 12 / 12 / 2 | 7 / 7 / 2 | 0 / 0 / 0 |

## 19. The told set a third time

Run `20261231-160327-danger-told-new-3`, with the line for the storyteller. The Syndicate was judged once more, and this time not to attack: near the line, the answer can go either way. The hound was made by the page, and as an enemy. **It did not turn, and could never strike:** the rule turned only one who bore no ill will, and to `Dangers` an enemy of the story's own who has not turned is one whose part is still written. One hole more, mended: a page's enemy turns too. **Marks before the run**, `danger-dog`, eight pages, two seeds: it turns or is a danger on the first page in 2 of 2, and is shown before any blow in 2 of 2.

**Both hold** (run `20261231-173958-danger-dog`): the hound turned on page 38 in 2 of 2, the page had shown it, and the first blow by the dice came on page 40 and 41. It was driven off once and killed once. This does not test the line for the storyteller: with Mira unconscious no danger rises (an older rule), so the note was not sent. The hound was then neither announced nor a warned danger. In both the player struck at it.

## 20. Eight long stories: none of the plan's dangers turned, and three parties fell

Runs `20261231-122153-danger-long-head` and `20261231-160317-danger-long-new-2`: two openings, four seeds each, 40 pages, the player-bot, Normal.

| | Head | New | Mark |
|---|---|---|---|
| Acts ended by their turning point | 11 | 12 | no fewer than head less one: **holds** |
| Fights | 4 | 6 | no more than one in 12 pages of a story: **holds** |
| **Parties that fell** | **0** | **3** | none was set |
| A hero felled by a danger no page had shown | - | 0 | 0: **holds** |
| Dangers that turned on the heroes | - | 0 | at least half of them fought: **cannot be judged** |

**No danger turned in 320 pages.** Eight dangers were judged, and one of them attacks: the Saltwater Husk. A page made it, code gave it the zombie of its plan, and the heroes beat it on page 20. The rest are a toll-master, an inspector, a sea-witch, a mist, a surge: their acts turn on talk, theft and choice. So the slice makes a monster of the plan real where the plan has one. It does not bring fights to a story whose plan has none. That is for the plan's writer, not for this rule.

**Three parties fell, and none with the head build.** None fell to a danger of the plan: a guard whom a page made an enemy; two bandits the heroes attacked; and the Pursuer, a zombie that a page made and showed two pages before. Its block came from the older question about creatures, not from this slice. So by the logs no fall is this slice's. But the new build also had the later `joined/mechanics` in it and head had not, and four fights against six are few: **what made the difference is not known.** The guard is one foe of 25 XP. It killed the cleric, who tried twice to cast and never did (section 21).

## 21. Seen beside it, not mended here

- **Foes a page makes over the limit stand and never strike.** A page may make two hostile people of 125 XP together where `Dangers.limit` lets 50 threaten two heroes. They stay hostile for 20 pages and more, and nothing comes of it.
- **A cleric is told that she does not have a spell she has.** "Ysolde casts a spell to defend the path" was read as sacred flame, which is on her sheet. On page 37 it became an attack with her bare hands. On page 38 the Interpreter called it impossible: "Ysolde does not know the spell sacred-flame". A guard of 25 XP then killed her (`bell-40`, seed 13; this build, not tried on a later one).
- **"Attacks of itself" near the line.** The same danger was judged both ways in two runs (the Syndicate, section 19). A no is the safe side: it then waits for the players.

## 22. The reader

One fresh reader, five stories played on from the turn of two dangers (the sludge three times, the hound twice). **Shown before it first struck: 5 of 5.** Fair: yes 3, partly 2 (Mira lay unconscious, so nobody could run). Sense in the story, 1 to 5: 4, 4, 4, 3, 3. Killed 4, gone off 1; none stood there with nothing coming of it.

In short: seen in time and grown from clues already told, a welcome push. But thin as enemies: they want nothing but to eat, the rounds repeat (surge, lash, miss), and a fight teaches the heroes nothing. Better if each explained something, or left a choice other than to hit it.

## 23. Slice 4: foes come upon a camp in the wild

Ryan, 31 December, to "May enemies attack a camp in the wild at night?": "Yes, in the wild". The bounds he was told, and how code keeps them (`Raid.fs`, `Night.restRaided`):

| Bound | Kept by |
|---|---|
| Only a camp in the wild; a bed under a roof is always safe | `Raid.isWild`: a roadside, or a place whose own name says wood, moor, cliff, beach and so on, with no word of a roof or a street in its name or description, not judged safe, with no work on offer, and not a building, a town, a ruin or underground on the map. Any other name counts as a roof. Nobody comes either when the player's line has a word of a roof or names another place |
| At most once in an act | the event `CampRaided`; no attack in a story without an act |
| A warning on the page | they wake the party and are seen some way off. No fight begins and no blow lands. From there the old rule holds: a page that shows the threat, the player's answer, then the blow |
| The rest counts in full | `Rest.restFor`: all that a long rest gives is given before they are seen. What is left of the night may be slept afterwards |
| Not when the camp is made | an hour of sleep or more, and only in the dark. Whoever sleeps by day is left alone |
| No stronger than on the road | `Road.threatOn`, the act's own danger first |
| Dice, no certainty | one night in 6 on Gentle, 4 on Normal, 3 on Hard. No clock and nothing that grows |
| Never with a hero at 0 hit points | checked as they lie down |

A camp made in the afternoon (`camp-by-day.md`) goes on through the night, and foes may come upon it too.

An event of the night (`night-events.md`) that is due comes first, and then nobody attacks. Nor does anybody while something else has the party's attention. **Not in it:** the nights of a march over the road, which has its own threats; those nights stay quiet. Nor does anybody come to a cave or anywhere under the ground.

**The marks, before the run:** `run night-raid`, ten seeds at Hard, six typed pages. About three camps should be attacked.

| | Mark |
|---|---|
| The foes are named and seen on the page that wakes the party | every attack |
| No hero loses hit points on that page, and no fight begins on it | every attack |
| All heroes at full hit points on that page | every attack |
| A quiet camp has no word of an attack | every quiet camp |
| No act attacked twice | 0 |

**The first run was stopped after five stories: nobody could ever come.** Every place that has been asked about work was taken for one that offers it. The second run was stopped after five too: "at Cliff Foot" was read as going to Cliff Ledge. Both mended, with tests; the marks stay.

**The result (run `20261231-183926-night-raid-3`): nine stories of ten.** The run was stopped because Ryan needed the card; the tenth was not played. The full suites have not passed on the last code change (`goesElsewhere`): their run was cut off too. Four camps of nine were attacked, two by a wolf and two by a pair of bandits.

| Mark | Result |
|---|---|
| Named and seen on the page | **failed:** seen 4 of 4, named 2 of 4. Both wolves are named; the bandits are "two figures", masked, and one is a "robber". In story 6 the next page names them |
| No hit points lost, no fight begun | 4 of 4 |
| Full hit points | 4 of 4, though nobody was hurt before the night: healing is shown by the Core test alone |
| A quiet camp has no word of an attack | **failed:** 4 of 5. In story 4 thugs whom the Narrator had brought in creep towards a girl near the camp. No foe is in the log, so this is not the new rule |
| No act attacked twice | 0, but no story began a second night: shown by the Core test alone |

After each attack the old rule went on as meant: the danger stood as warned on that page, the fight began two pages later, after an answer, and all four parties slept on afterwards. Nothing was changed after the reading.

## 24. A small creature of the plan grows (evening 8, fault 5)

**Found.** The danger of the last act, told as a beast "of impossible scale", was a giant crab: 25 XP and 13 hit points against a bound of 200. It died in two rounds. `Menaces.blockFor` takes the first block of the list that is not too strong, and the creature's own comes first. Nothing asked whether it was far too weak. The party's level did not help: the fit is looked at again after every page, but the crab comes first at every level. Neither the count nor the early meeting made it weak.

**Now** (`Menaces.growth`, by code): a creature that is far below the bound keeps its block, its armour and its way of striking, and has several times the hit points, at most six, and from four times the strength on twice the damage dice. It grows again when the party gains a level, until it is hurt. It weighs and pays as many times its block's XP. No heavier block of another kind: a crab would bite like a wolf. People do not grow, nor do merfolk. No new event, no question, no prompt.

The same crab at level 2 has 39 hit points, strikes for 2d6+1 and pays 150. That story's pair, a cleric and a rogue, loses to it in 4 fights of 100 at Normal, 6 at Hard, 0 on Gentle (50 fights each).

**Hit points alone were tried first and are wrong:** a crab of level 2 with eight times the hit points beat one pair in 65 fights of 100.

**The mark is the rule of section 18** (at most 20 / 33 / 10 lost of 100, Normal / Hard / Gentle; `chance.fsx ... fitted`, 20 to 50 fights a cell). Mean and worst pair:

| Creature, all 66 pairs | Level 1 | Level 2 |
|---|---|---|
| giant crab | 6 and 28 / 9 and 34 / 2 and 12 | 5 and 20 / 6 and 26 / 1 and 6 |
| skeleton | not grown | 4 and 22 / 4 and 22 / 1 and 16 |
| giant rat | 3 and 20 / 4 and 20 / 1 and 15 | 1 and 10 / 2 and 10 / 0 and 5 |
| zombie | 4 and 16 / 7 and 32 / 0 and 4 | 3 and 13 / 5 and 23 / 0 and 6 |
| swarm of rats | 3 and 13 / 5 and 13 / 0 and 0 (12 weak pairs) | 4 and 30 / 4 and 20 / 1 and 6 |

- **Over the mark:** four pairs against the crab at level 1, one against the skeleton and one against the swarm at level 2. Five of the six have a warlock, who is the known exception; the sixth is bard and wizard, on Gentle only (12). The rat's 15 on Gentle is 3 fights of 20.
- **At level 3** the crab and the skeleton stay under it with every pair (worst 13 / 10 / 6). Wolf, centipede, crocodile, goblin, kobold and mastiff stay under it with the 12 weakest pairs at levels 1 to 3.
- **A hero alone:** at level 2 a kobold beats one class in 22 of 100, on 40 fights. The other grown ones that were played keep the rule at levels 2 and 3.
- **Levels 4 and 5** (12 weak pairs, 25 fights a cell; dire wolf, brown bear, ghoul, giant spider, giant octopus, harpy, animated armour, specter, ogre, dryad, shadow, crocodile): the grown ones keep the rule. The gargoyle beats one pair in 40 of 100 at level 4 at Hard, but there it is not grown: that was so before.
- **Still too weak:** from level 4 on most grown creatures beat a pair seldom or never, those of 25 and 50 XP never at level 5, and four heroes lose nearly nothing at any level, as in section 18. Not changed.

**On the story itself** (its log read with this build, no model): the crab is made on page 37, grows after it to 39 hit points, grows again at level 2 to twice the dice, and meets the heroes on page 67 so. It weighs 150 of 200.

**Not mended:** a creature that the page itself makes and fights at once has its plain block until the plot step after that page. The growth has not been seen in a story with the model.
