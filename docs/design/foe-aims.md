# Foes in a fight want something, and say so (#399)

25 Dec. Sections 1 to 6 are the design, written before any code. **Section 7 has the first results without a model, section 8 the robbing rule as it stands, section 9 who gives the aim and the marks of the play test.** Where they differ from sections 1 to 6, the later one holds. **Section 16 says what landed: aims and lines, no robbing.** Read against v2 at 43e95cf2. It replaces section 3 of `round-pages.md` (e48ce8ac). Counts are from the saved runs: 1,054 fights, 3,626 round pages (`spikes/foe-aims-399/count.fsx`, no model).

## 1. What still holds of the old design

| Old | Now |
|---|---|
| An aim for each foe, a closed question in both orders, kept in the log | Holds. Two changes: *capture* is gone, and *guard* names what is guarded (section 2) |
| The turns say the aim | Holds in a new place. Code writes the lines of tries, falls, surrenders and flights; the Resolver still writes a foe's blow. So the aim is **one sentence of code's** in the beat, on the first page and on the page where it changes something |
| A foe who can talk says one line, by #379's `Reply` | Holds. A round page has no `Reply` today, so its schema changes and `skirmish` breaks once |
| "An aim changes no order or die" | Gone: section 3 |
| May demand, or offer terms: leave, or yield | Leave only. Nobody takes a party that yields: the fight just ends |

## 2. The aim

Asked once for each kind of foe (stat block), at the start of the first round page that finds no aim in the log. So old stories and fights under way get one too. Below, "the first page" is that page. The answers are whole sentences that code makes from the state:

- **rob**: "to take what they carry" (people only)
- **drive off**: "to get them out of the Salt Cellar"
- **guard**: "to keep them from the iron door" (one answer each for up to three ways or things here)
- **feed**: "to eat" (a beast gets this by code, with no question)
- **kill**: "to kill them"

The question sees who the foe is, the page before, and its want in the arc. Few have one there: a foe is of the arc's cast in 51 of 1,053 first rounds. If the two orders disagree, code picks: cowardly robs, disciplined guards the place, others kill. The mindless are never offered *rob*.

## 3. What an aim changes in play

| Aim | Rule | Built from | How often it can fire |
|---|---|---|---|
| **Guard, drive off** | When the party leaves and **no hero has another act that round**, this foe holds its blow. Parting strikes already spare such heroes (#397), and nobody follows today, so "does not follow" alone would change nothing. Who strikes and then leaves is struck at as now | The foe's order becomes Dodge | Rare: the party left 40 fights of 1,054 |
| **Rob** (replaced: section 8) | Once a robber holds something of the party's, every robber with a way out leaves. When a hero is down and another stands, one robber takes one weapon from the fallen, instead of a blow | `Aftermath`'s list of weapons it may take (nothing that a quest or a promise needs), and the way out of a broken foe | A hero falls while a talking foe stands: 234 of the 525 fights with a talker |
| **Feed** | A bloodied beast (`Tactics.bloodiedAt`, by difficulty) leaves with no save. Today it saves, and may fight to the death | `FoeAi.breaks` | 56 of the 122 fights with a beast |
| **Kill** | As today | | |

- **"Drags off" is left out.** No rule moves a fallen hero away from the party, and the party never splits.
- **May a robber take a weapon in mid-fight? No: "Their gold" (Ryan, section 8).** I had said yes here. The robber then leaves instead of felling the next hero, and the thing can be won back, for the robber is in the next place with it. The simulator will tell whether it saves heroes. Without it the rob rule will rarely fire.

## 4. The line

- **Who:** one foe on a page, the leader first, only if its stat block `Talks`. (`Creatures.isPerson` is only on #492's parked branch.)
- **When:** the first page, and the page where its aim changes something. At most two in a fight.
- **What:** its own words, 14 at most, about its aim. What it does stays Core's.
- **It promises only what section 3 keeps.** Guard and drive off may say "Go, and I let you go", and that is then true. A robber says what it wants but does not say "hand it over and you live": the orders of a round have no way to hand a thing over, so it would become talk or a roll. That is #509 again. It can come after #509.
- **Checks:** those of `Core/Replies.fs`. If the line is not on the page, code adds it as a paragraph.

## 5. Length (#521)

**Dropped (coordinator, 25 Dec): tried on saved pages, it does not pay (section 7).**

The 525 saved first rounds with a talker have a median of 147 words. 372 have 141 to 160, and 37 are already over 160. So there is no room. In exchange:

- **On a page with a line**, the speaker's own blow gets no line from the Resolver. Code tells it in three to five words ("He strikes Bram", "He misses Bram").
- **On every page**, foes who miss share one sentence of code's: "The two bandits and the guard hit nobody." With four heroes 13 of 19 pages have two such misses or more. With two heroes 2 of 59 do.

**It is not shown that this pays for the line.** These are words of the beat, and the page does not shrink with them one for one: four heroes have a beat of 98 words and a page of 163, two heroes 50 and 148. A quoted line of 14 words comes on the page whole. Mark 6 decides. If it fails, the line of the first page goes and only the one at the aim's own moment stays, which needs a new set to read. It does not mend #521.

## 6. Order of work, marks and GPU

**First, no model:** the rules of section 3 in the fight simulator, with a player who leaves when hurt and one who strikes and then leaves. It reports how often each aim fires, and wins, falls and deaths against head. **Stop** if falls or deaths rise in any line-up by more than the noise between two seeds of head.

This is the only real test of the guard rule: the pair replays saved words, and few of them leave.

**Then the pair, once:** `rounds-aims` (22 unspent fights, all with two heroes; 10 have a foe who can talk, 10 only mindless foes, 2 a wolf), and the five four-hero fights of `rounds-4`. Those five are spent for readers, so code only counts their length. Two blind readers a fight, with the fight study's sheet.

| # | Mark | Limit |
|---|---|---|
| 1 | Fights where both readers find a foe with an aim | at least 11 of 22 (the study: 7 of 47) |
| 2 | Pages with a result told wrongly | at most head |
| 3 | Pages where a foe takes, does or agrees to something the log lacks, or breaks its word | at most head + 1 |
| 4 | Fights with a talker in which one speaks; lines from a foe that cannot talk | at least 8 of 10; none |
| 5 | The aim fits, by two readers, on 30 foes from other saved fights | at least 26 |
| 6 | Share of round pages of a good length, two heroes; four heroes | at least head; at least head |
| 7 | Turn failures; whole page, p50, the first pages timed apart | none more; at most head + 0.5 s each |

Reported, with no limit: the fights where an aim changed an order.

**Mark 1 may well fail.** "Kill" looks like "only strikes". If the 10 mindless fights show nothing, 11 of the other 12 must. A zombie that guards a door is what could save it. The mark stays; I will also report the three groups apart.

**GPU, eval mode:** the aim question 2 minutes, tuning on spent fights 8, the pair 14 (from #400: 43 fights an arm in 20 minutes). **24 minutes**, and one shared recording of `skirmish`.

## 7. Results without a model (25 Dec)

Section 3 is in Core (`Combat/Aims.fs`, 19 tests), and nothing sets an aim yet, so play is as before. The robber spends their turn on the fallen; the thing changes hands at the round's end, if the robber is still able and the hero still lies there. A way out is always one the players can see. One part of section 3 is not built: that robbers leave when they already hold something of the party's. The log does not say whose a thing was.

**The stop rule holds: no line-up is worse than the noise.** It could hardly have failed: every rule only takes a foe's blow away. The question for you is the other one, whether fights become too easy. (`sim.fsx lineups 25`; 764 cells of line-up, level 1, 3 and 5, two or four heroes, four kinds of player; Normal; code gives the aims by temperament.) Head against its own other dice differs by up to 0.80 falls and 0.48 deaths a fight.

| Against head | Falls a fight | Deaths a fight | Worst cell, falls; deaths | Cells past the noise |
|---|---|---|---|---|
| Aims, robbers take nothing | -0.066 | -0.004 | +0.05; +0.07 | 0 |
| Aims, robbers take | -0.103 | -0.013 | +0.05; +0.07 | 0 |

**Each aim alone, given to every foe it fits** (`aims 12`; levels 1 and 3, Normal; head, then with the aim):

| Aim | Heroes, player | Fires in | Won, not robbed % | Lost % | Falls | Deaths | Rounds |
|---|---|---|---|---|---|---|---|
| Guard | 2, leaves when hurt | 56% | 39, 39 | 20, 5 | 0.73, 0.41 | 0.028, 0.021 | 2.3, 2.3 |
| Guard | 4, leaves when hurt | 43% | 57, 57 | 1, 0 | 0.58, 0.36 | 0.020, 0.014 | 1.9, 1.9 |
| Guard | 2 or 4, strikes and then leaves | never | the same fights | | | | |
| Rob | 2, plays well | 18% | 72, 73 | 29, 10 | 0.83, 0.70 | 0.070, 0.040 | 3.1, 2.8 |
| Rob | 2, loses turns | 55% | 22, 26 | 78, 20 | 1.73, 1.29 | 0.204, 0.060 | 5.2, 3.9 |
| Rob | 4, plays well | 1% | 99, 99 | 1, 0 | 0.47, 0.41 | 0.026, 0.013 | 2.3, 2.2 |
| Rob | 4, loses turns | 60% | 53, 40 | 47, 0 | 2.67, 1.11 | 0.737, 0.073 | 8.1, 4.0 |
| Feed | 2, plays well | 66% | 60, 66 | 40, 34 | 1.15, 1.02 | 0.049, 0.039 | 2.9, 2.5 |
| Feed | 4, plays well | 77% | 94, 95 | 6, 5 | 1.05, 0.90 | 0.060, 0.040 | 2.2, 1.8 |

- **Guard:** no gain from striking and leaving, as meant.
- **Rob makes hard fights with robbers much easier.** With two heroes who lose turns, 20 in 100 are lost and not 78. Most fights that would have been lost end in a robbery. With four heroes who lose turns, it also ends 13 in 100 that would have been won. A hero alone is never robbed, for nobody else stands.
- **A robbery pays full XP today**, as any foe that ran does (#136), and so does a beast that leaves. Changed since for the robber: section 8.
- **How often in play?** The two figures differ. In the simulator it is seldom: with aims by temperament and foes that spend the budget, 5% of fights with two heroes who play well, 1% with four (`mix 5`, Normal). Against one bandit or goblin, as most fights in play are, two fresh heroes of level 1 are robbed in 0 to 1% when they play well, 5 to 12% when they lose turns; against two bandits 3 and 20% (`common 100`, Normal). In the saved stories it would be far more: a hero fell while a talking foe stood in 234 of 525 fights with a talker, and in most of those the foe was a bandit, a goblin or a commoner. There the heroes are often hurt before the fight, and bots play them.

**What becomes of the weapon** (`after.fsx`, all saved runs):

- **It can be won back.** The robber is in the next place and holds it. The party can go there, and take it from the robber once beaten (a test).
- **It is not always won back.** 68 foes ran in the saved stories, all by a way the players could see. 46 stories went on: the party met that foe again in 25, and it died later in 11. The players there are scripts and bots, not people.
- **Will the players know?** The storyteller is given all three facts: who has the thing now, that they ran, and where to. Whether the page tells them is not tried, and later pages name who is in the next place, but not what they carry. A page that leaves it out makes the thing as good as lost, so the pair must count it.
- **Until then** the hero draws another weapon, if the class kit has one. The cleric and the bard have none, and fight with bare hands or spells. A hero of level 1 alone against one common foe wins, before and after: rogue 71, 63%; ranger 81, 70%; monk 78, 73%; cleric 74, 70%; the other eight within 2 points.

**The cheaper version: gold, or with none a thing that is no weapon or armour.** It fires just as often and gives the same fights. In the saved stories a hero fell 258 times while another stood and a talking foe was up. A weapon could be taken 256 times, gold 258 times (median 5 gold), a spare thing 247 times. So gold is always there, and no hero loses what they fight with. A robber takes the whole purse, whatever it was meant for; a thing that a quest needs is never taken.

**My advice was gold, and Ryan chose it (section 8).** It has all of the effect on the fight and none of the cost to the hero. The weapon makes the better chase.

**Section 5's exchange does not pay** (`words.fsx`; 3,643 round pages with two heroes, 19 with four):

| | Words of the beat now | Code's sentence | Saved in the beat | Likely saved on the page |
|---|---|---|---|---|
| Foes who all miss, two heroes (102 pages) | 29 | 7 | 22 | none |
| The same, four heroes (13 pages) | 35 | 5 | 29 | about 8 |
| The speaker's own blow, two heroes (383 first rounds) | 17 | 4 | 13 | none |

With two heroes a longer beat does not go with a longer page (-0.08 words for each word); with four it does, a little (0.26). This is a count of what goes together, not a trial. So shorter lines will not make room for the foe's words with two heroes. The storyteller has to be told to put the line inside the length it is given, and mark 6 must judge that. Code's paragraph for a line left out adds its full length, so mark 6 will count those pages too.

**For whoever goes on:** The outputs are in `spikes/foe-aims-399/results/`. The fight study's `play.fsx` no longer ran on v2, because two foes of one kind had names too alike; its foes have new names, so the figures of #357 and #397 will not come out again to the digit. In code "a beast" is a foe with the Pack temperament.

## 8. Robbing as it stands (25 Dec)

**Ryan's answer** to "What may a robber take from a hero who has fallen in a fight?": **"Their gold"**. A stolen weapon is kept for a special villain some day; the weapon is out of the code.

**The rule, in Core** (`Combat/Aims.fs`; nothing sets an aim in play yet):

1. **Who:** only foes who live by it: bandit, bandit captain, pirate, goblin, goblin boss (`mayWant`). One a fight, the least of those who would: a chief sends a man (`given`). If that one falls first, nobody robs.
2. **When:** the robber is hurt to half or worse (the coordinator, 25 Dec), a hero is down with gold on them, another hero stands, the robber is not far off and has a way out that the players can see.
3. **The first turn** goes on the purse: no blow. The robber has all of the gold as the round ends, if they are still able and the hero still lies there (`PurseTaken`).
4. **The next turn** they run (`LeftHow.Robbed`), as that round ends. So the party has a whole round to stop them, and heroes who act after the robber count too. The turn's words say only the try ("goes for the purse", "makes for the way out"); what came of it is told by the events. With no way out they fight on. The other foes fight on in any case.
5. **An empty purse:** nothing to take, and the foe fights as today.
6. **Beaten,** in this fight or a later one: code gives the gold back as the fight ends (`PurseReturned`), to its owner, or to another hero if the owner is dead or gone. If the model writes an order for the same sum in a fight with that robber, code drops it (`dropPurse`, counted as `pursedropped`).
7. **XP:** none for a robber who got away. Beaten later, the full sum, once.

The gold does not come back if the party itself runs or surrenders, if every hero has fallen, or if the robber is won over outside a fight.

**Numbers** (`sim.fsx rare 12`: Normal, levels 1 and 3, line-ups with somebody who talks, the same seeds in every column):

| Heroes, player | Lost %: head | Whole side robs and leaves (section 7) | One robber, gone in the same turn | **One robber hurt to half, runs the turn after** | Gold taken % | Got away % |
|---|---|---|---|---|---|---|
| 2, plays well | 28.5 | 9.8 | 27.8 | **28.1** | 1.1 | 0.6 |
| 2, loses turns | 77.8 | 19.8 | 75.1 | **77.0** | 2.5 | 1.4 |
| 4, plays well | 0.9 | 0.0 | 0.9 | **0.9** | 0.0 | 0.0 |
| 4, loses turns | 47.4 | 0.2 | 46.3 | **47.0** | 4.2 | 2.5 |

- **Fights are as hard as on head.** Falls and deaths are within 0.03 of head in every row.
- **The round to stop the robber counts:** 4 to 5 in 10 do not get away, some because the party had fallen first.
- **Stop rule** (`lineups 12`, 764 cells): falls -0.067 a fight on average, worst cell +0.08; deaths -0.005, worst +0.04; none past the noise (1.11 and 0.89 with so few seeds).

**A robber who fights alone** was the case where it was not rare: 1 to 14% of fights, and a chance in 174 of 874 saved fights. Hurt to half first, two fresh heroes lost no gold to one bandit or one goblin in the simulator, and 41 of the 174 are left.

**Not seen yet:** the Resolver may write another sum for the hero as the robber falls. The prompt must say that code gives the gold back, and the play test counts it (mark 10).

`results/`: `rare.txt` and `lineups-now.txt` are the rule above; `rare-any-health.txt` and `lineups-any-health.txt` the same for a robber of any health. `rare-same-turn.txt` and `lineups-one.txt` are one robber, gone in the same turn. `aims.txt`, `mix.txt`, `common.txt` and `lineups.txt` are the rule of section 7.

## 9. Who gives the aim, and the play test (agreed 25 Dec; mark 5 failed, stopped there: section 10)

**Who.** The engine asks Gemma one closed question for each kind of foe, on the first round page that has no aims in the log. Code gives the aims with `Aims.given`, once a fight, so no answer can make a second robber or give a foe an aim off its list. The arc's builder cannot do it: only 51 of 1,053 first rounds had a foe from the arc's cast.

| Foe | May want (`Aims.mayWant`, written as sentences by code) |
|---|---|
| Lives by robbing | rob, drive off, guard, kill |
| Another person, the walking dead, other creatures | drive off, guard, kill |
| Beast | feed, by code: no question |

- **The question sees** who the foe is, the page before, the place and its ways out, and the foe's want in the arc if it has one. It does not see hit points or dice.
- **The answer** is one letter. The list is asked in both orders and lettered from A each time, and the odds are read (`AnswerWords`). The aim must come first in both.
- **No clear answer:** the disciplined and the mindless guard, everybody else kills. Never *rob*.
- **"Drive off" and "guard"** act alike in Core. They differ only in what the foe says.

**On the page.** Code puts one sentence for each group of foes at the head of the beat ("Rask and Odo want the party's money."), on the page where the aims are chosen. The gang shares the aim, though only one of them robs.

**The line** (section 4): the round's schema has a `Reply` only on a page where a foe speaks. The chief speaks on the first page, or on the next if no line came of it. The robber speaks as they take the purse, and a foe who lets the party go speaks then. Two lines a fight at most. Code cuts a line to its first whole sentences of 14 words; one that is still too long is dropped, and so is one that `Replies.check` refuses.

**The marks.** Those of section 6 stay. Three are added:

| # | Mark | Limit |
|---|---|---|
| 8 | Fights in which gold is taken, in the pair (27 fights) | at most 3 |
| 9 | Robberies told: of the 12 fights of `rounds-rob`, those whose log has a purse taken. Both readers name who took the gold and, when the robber got away, the way they went | wrong in at most 2; **at least 9 such fights, or the run does not judge** |
| 10 | The same pages, by both readers against the log: something else taken, the robber gone a page early or still there after, gold back twice | none |

**Mark 8 tests nothing now.** With the robber hurt to half first, dice alone give no robbery in the pair (`pairset.fsx`: 0.0 when the heroes play well, 0.0 when they lose turns). What we learn of robbing comes from the 12 fights alone. After landing, count in the first long stories.

**The sets** (`sets.fsx`; none of their fights is in the pair):

- `evals/aims/tune.json` (20 kinds of foe) for the wording, `foes.json` (30) for mark 5, asked once with the wording frozen. The files say only where each fight is. 264 kinds in saved fights, taken in turn by stat block.
- `rounds-rob` (12): a hero lies there with gold beside a robber hurt to half. There were 15 such starts with two rounds of words after them, in 7 stories. The names, which make the dice, were picked so that the purse is taken when the saved orders are played by dice alone: 5 robbers get away, 6 are beaten with the gold, 1 still has it. The model may read the words another way, hence the 9.
- `rounds-aims-tune` (9, spent, one or two rounds each) for the wording of the line. `rounds-aims` (22) and `rounds-aims-four` (5) are the pair.
- Readers' brief: `spikes/foe-aims-399/reader.md`. Sheets and score: `pair.fsx`.

**Mark 7, before the run:** the question's two calls should take about 0.25 s for each kind of foe (#400's questions: 0.23 to 0.27 s a pair). The line is about 30 tokens more. That is near the limit of 0.5 s on a first page.

If mark 9 fails, code adds the sentence itself, as it does for a line left out, or robbing goes.

**GPU, eval mode, one run each:** the aim question on 30 labelled foes 2 minutes; tuning on spent fights 8; the pair 14; the 12 robberies 6. **30 minutes**, and one shared recording of `skirmish`. An estimate from #400's times.

**Before it:** the prompt, the schema and the two frozen sets, committed before the run.

## 10. Result of 25 Dec: mark 5 failed, and the rest was not run

Run `20261225-163353-399-foes`: the 30 foes once, with the wording frozen (commit `be31d38aa`). Two blind readers, `reader.md` task 3.

| | Reader 1 | Reader 2 | Both | Mark |
|---|---|---|---|---|
| The aim fits | 19 of 30 | 19 of 30 | 18 | at least 26 |

**All 10 aims that both refuse are "guard".** 18 of the 30 got "guard": 16 from Gemma, and 2 from code because the answer was unclear (one of those 2 is among the 10). Both readers accept 7 of those, both refuse 10, and they disagree on one. Of the 12 other aims both accept 11 and disagree on one.

| Refused by both | Fights |
|---|---|
| A creature that hunts or lunges at the party, and watches over nothing | 5 |
| Something that comes at the party from elsewhere (one foe, two fights) | 2 |
| Watchmen who want to seize the party | 2 |
| Someone who demands payment | 1 |

- **The odds do not show it.** 26 of the 30 answers were clear, and 9 of the 10 refused ones were among them.
- **A guess at the cause: the list.** A creature that hunts has no true answer on it unless it is a beast, and a watchman who arrests has none at all. "Guard" is the nearest.
- **The set is smaller than 30.** Some foes stand in it more than once, from fights of one story: one debt collector four times, and his four passed. The two readers also gave almost the same reasons, so they are not two free views.
- **The warning was there.** On the tuning set 15 of 20 answers were "guard". No reader judged that set before the wording was frozen, and they should have.
- Two more wordings on the tuning set were no better by our own reading: `399-aims-tune2` (guarding means at one's post) made 5 answers unclear, `399-aims-tune3` 2. The first wording was kept.

**Not run:** the pair (marks 1 to 4, 6 to 8) and the 12 robberies (marks 9 and 10). They judge nothing yet. `foes.json` is spent.

**From the spent fights** (`399-tune1`, `399-tune2`; read by us only, no mark): a foe spoke in 4 of the 6 and 3 of the 4 fights with a foe who can talk, and no line was dropped. Two changes came of it. A robber no longer asks for the money, as the fight has no way to pay. When no foe speaks on the page where the aims are chosen, the Narrator is asked to show what they want.

The same runs also gave warnings, with nothing of head's to compare: 9 of 11 and 8 of 10 pages had 90 to 160 words (mark 6), first pages took 13.6 and 12.2 s at p50 (mark 7), and a foe spoke in 7 of 10 fights where mark 4 asks for 8.

**Proposed next, not built:** change the list and not the wording. On this set it could mend 7 of the 10 at most, so 25 of 30: still under the mark. It has nothing for the foe who comes from elsewhere, or for the debt collector whose stat block is a guard's and who was therefore never offered "rob". **The open question is what the list is keyed on:** today the stat block, which two of the hunters show to be wrong too (a scout's and a goblin's).

1. "Guard" leaves the list and joins "drive off", which acts the same in Core.
2. "Feed" is offered to every creature that does not think, not to beasts alone. The simulator must say again that fights stay as hard.
3. "Take them prisoner" is offered to those who serve a law. Core has no such aim: what it does to a fallen hero is a rule to decide.
4. Two readers judge the tuning set first. Then a new set of 30 is drawn with no foe twice, and mark 5 stays at 26.

## 11. Second design: code gives the aim (on paper; no model run)

The question is out of the branch: nothing gives a foe an aim now, and the prompts of a fight are head's. The rules of section 3, the sentence and the line stay, unused until an aim is given.

**Four aims, not five:** "guard" joins "drive off" (Core treats them alike). *Money, away, food, dead.*

**The candidates, written before a reader marked anything:**

| Foe, by stat block | Rule A | Rule B |
|---|---|---|
| Beasts; zombie, ghoul, shadow (they hunt, and think little or not at all) | food | food |
| Lives by robbing (bandit, bandit captain, pirate, goblins) | money | money |
| Other cruel ones (cultist, ogre) | dead | away |
| Everybody else (guard, scout, commoner, skeleton, no block) | away | away |

**How they are judged:** two blind readers mark, for each of the 20 tuning foes and the 30 spent ones, which of the four aims fit (`reader.md` task 4). An aim counts when both say it fits. Code gives the aim if a rule reaches 26 of the 30 (the coordinator's bar).

**Result (25 Dec, no model): code alone reaches 23 of 30, and with Gemma asked about robbers only 25. The bar was 26, so neither reaches it.** `labels.fsx score`; the marks are in `spikes/foe-aims-399/results/labels`. "Fits" means that both readers say so.

| Who gives the aim | 30 spent foes: fit | Wrong | No aim | 20 tuning foes: fit | Wrong | No aim |
|---|---|---|---|---|---|---|
| "Away" for everybody | 15 | 15 | 0 | 15 | 5 | 0 |
| Gemma's answers of the first run | 20 | 10 | 0 | 18 | 2 | 0 |
| Rule A | 22 | 8 | 0 | 15 | 5 | 0 |
| **Rule B** | **23** | 7 | 0 | 17 | 3 | 0 |
| B, and Gemma is asked about robbers only | 25 | 5 | 0 | 18 | 2 | 0 |
| B, with no aim where the block does not tell | 19 | 4 | 7 | 13 | 2 | 5 |
| **Both changes** | **21** | **2** | 7 | 14 | 1 | 5 |

- Rules A and B were written before the marks. **The last three rows were made after we saw them**, so they are what to test, not proof. In them Gemma's old answers are used, from the longer list; "guard" counts as "away", and an unclear answer too.
- **What rule B gets wrong on the 30:** two bandits who are hired muscle and guard something, one zombie, and four foes whose stat block is not what they are (two hunters with a scout's block, an insect with a goblin's, a debt collector with a guard's).
- The new marks are kinder than the first readers' in places, as a foe may have several aims that fit. The first row shows what is won by chance. Each foe counted once gives the same order: B 30 of 40, both changes 25 of 28.

**Proposed: both changes.**

| Foe | Aim |
|---|---|
| Beast | food, by code (as built and simulated) |
| Lives by robbing | money or away: **the one question**, two answers, both orders; unclear is *away* |
| Zombie, ghoul, shadow and the like | none: they fight as today, and the page says nothing of an aim |
| Everybody else, scouts too | away, by code |

- **The scout is not left out**, though the table above does so. "Away" fits all 3 scouts of the tuning set and neither of the 2 on the 30, so a rule for them would be made for two foes. With scouts in, the marks above give 21 of 25 on the 30 and 17 of 18 on the tuning set.
- **It may well fail again.** 21 of 25 is 25 of 30. All 4 wrong ones have a stat block that is not what they are. #406 gives a new creature its block by its look; whether that mends such foes in newer runs is a guess, not checked.
- **Nobody gets "dead" any more.** A foe with no aim already fights to kill in Core.
- **The cost:** one question of two calls (about 0.25 s) in fights with robbers, none in the others. The sentence on the page has three forms: money, gone, food.
- **How much is left of the feature:** of 361 different starts of a fight in the runs since 24 Dec, 294 (81%) have a foe with an aim: money or the question in 138, "away" by code in 123, food in 39 (`fresh.fsx`).

**Two places where this leaves the coordinator's order, to decide:**

1. *"Feed for every creature that does not think."* The readers do not speak against it: both took "food" for 5 of 7 such foes. Core does: a foe with "food" breaks and runs when it is badly hurt, and a zombie should not. **The other way** is to free the mindless from that rule and give them "food" with nothing but the sentence. That is a small change in Core, fights stay as they are, and nearly every fight then has an aim. On the marks above it gives 25 of 30, scouts in.
2. *"The mark stays at 26."* If a foe may have no aim, 26 of 30 can be passed by saying nothing. So the new set would be 30 foes who get an aim, and **a limit on silence is fixed before the set is drawn: some foe has an aim in at least 75 of 100 fights** (81% now). With the other way of point 1 there is no silence, and 26 of 30 means what it did.

**The test, if agreed:**

1. The new question is worded on the tuning set, which now has marks. Only 4 of its 20 foes are robbers, so 8 more are drawn for the wording and marked first.
2. A new set of 30, one foe from each start of a fight, no name twice, none of the starts used so far. In the runs since 24 Dec, whose new creatures have the blocks of #406, 30 robbers, 25 others who want the party gone, 14 beasts and 24 silent ones are left.
3. Mark 5 as it stands: both readers, of two different models as this time, say it fits in at least 26 of 30.
4. The simulator once with these aims (CPU), as more foes now let the party go.
5. Then the pair and the robberies, marks 1 to 4 and 6 to 10 unchanged. GPU: question 1 minute, tuning fights 6, pair 14, robberies 6.

## 12. The second design, built; the test before any run (25 Dec)

**Decided by the coordinator:** the mindless that hunt get "food" as a sentence only, so every foe has an aim. Mark 5 stays: 26 of 30. If it fails again, #399 is parked: no third list.

| Foe | Aim | Sentence on the page |
|---|---|---|
| Beast | food, by code; breaks off when hurt, as built | "... hunts for food." |
| Zombie, ghoul, shadow, specter, ooze | food, by code; fights on, as today | "... hungers for the living." |
| Lives by robbing (bandit, captain, pirate, goblins) | money or away: the one question, both orders; unclear is away | "... wants the party's money." or the next |
| Everybody else, skeletons and armour too | away, by code | "... wants the party stopped or gone." |

"Guard" is gone from Core. A fight with no robber asks nothing.

**Does #406 mend the wrong stat blocks? Mostly, for creatures; not at all for people.** `created.fsx` lists the 40 different foes made on pages where the creature question was asked (29 runs, since 23 Dec), read by us:

- The kind we lost on is right now: all 4 clear many-legged ones have a rat's, a centipede's or a spider's block, and none a goblin's. (A fifth, made of metal, has the animated armour's.)
- Still wrong for an aim: 3 of 40. Two pale thin shapes have a goblin's block, and an empty suit of armour a zombie's.
- A person never gets a creature's question, so a debt collector with a guard's block can still happen.

**The simulator, by code's aims** (`sim.fsx mix 3`, `results/mix-code.txt`; Normal, levels 1, 3 and 5; "money" is every robber answered so):

| Heroes, player | Lost, head | Head, other dice | Aims, robbers want them gone | Aims, robbers want money |
|---|---|---|---|---|
| Two, play well | 45.0 | 40.1 | 41.2 | 41.0 |
| Two, lose turns | 89.9 | 95.9 | 88.4 | 88.0 |
| Two, leave in time | 20.5 | 19.6 | 13.5 | 15.1 |
| Four, play well | 4.7 | 2.8 | 4.7 | 4.7 |
| Four, lose turns | 59.8 | 67.0 | 55.9 | 55.7 |
| Four, leave in time | 0.8 | 0.3 | 0.7 | 0.7 |

- Who fights on has it as hard as before, within the dice. **Who leaves gets away more often**, as more foes let the party go: two heroes who leave are let go in 32 to 40 of 100 fights (24 in the first design). That is the rule of section 3 doing its work.
- On Hard the difference for two who leave is larger: lost 50.6 before, 30.6 to 34.1 now (48.8 before, 29.1 to 34.0 in the first design).
- 3 seeds a cell, where the first design had more, so small differences say nothing.

**The sentence for "away" was tried first, with no model:** the 35 foes of the two old sets to whom code alone gives an aim, two readers for each wording, task 5 (`labels.fsx given`). They are old foes with their old blocks.

| Sentence | Refused by reader 1 | By reader 2 |
|---|---|---|
| "... wants the party gone from (the place)." | 5 of 35 | 8 of 35 |
| **"... wants the party stopped or gone."** | 2 | 2, the same two |

The wider sentence is taken. It also says less: that is why it fits a thief who flees and a watchman who arrests alike. Mark 1 (does a reader find an aim on the page) is where that would show.

**What this page should not hide:**

- The creature question is put to old foes inside the eval command, and it is kinder there than in play: it leaves out the party's budget, and those of one kind in a fight get the answer of the first.
- The page says that all robbers of a gang want the money. In Core one of them robs, and the others fight to kill, as in the first design.
- 5 foes of the two spent sets stood in fights of the pair (`rounds-aims-four`), against what section 9 says. The new sets share no fight with the pair, the robberies or the tuning fights.

**The sets, committed before any run** (`sets.fsx foes`):

- For the wording: the 4 robbers of `tune.json` and 8 new ones (`robbers.json`), all marked by two blind readers. Both accept money for 9 of the 12 and away for 4 (2 have both). For 1 neither fits. The other foes of `tune.json` have no question.
- For the mark: `foes-2.json`, 30 foes, one from each start of a fight, none of the starts and names used before. The order is a hash's. **12 robbers and 18 others**: in the runs since 24 Dec 38% of the starts have a robber. A free draw had 3, which would hardly test the question.
- Only 27 such foes, for both sets, come from pages since #406. So a foe from an older page is asked play's own creature question at the start of the run, and gets the block a story would give it today (`AimsCommand.asToday`). The aim follows from that block.

**Mark 5:** two blind readers of two models, `reader.md` task 5. An aim counts when both say it fits. At least 26 of 30. The set is run once, with the question frozen.

**The run, 27 minutes of GPU, stopping at the first step that fails:**

1. The question on the whole of `tune` and `robbers`, at most three wordings; 2 minutes with the creature questions. **Bar: the aim fits at least 10 of the 12 robbers by the marks above** (11 is the most that can fit; "money" for all would fit 9).
2. `aims --set foes-2`, then the readers: mark 5.
3. The tuning fights (`rounds-aims-tune`), for the look of the page: 5 minutes.
4. The pair (marks 1 to 4 and 6 to 8): 14 minutes.
5. The 12 robberies (marks 9 and 10): 6 minutes.

## 13. Result of 25 Dec: the aims show, but foes speak too seldom (mark 4 failed; robberies not run)

**The question:** the first wording said "away" for all 12 robbers (runs `399-w1-*`). The second says that robbers want money unless the page shows another reason. It fits 10 of 12, so it was frozen (`399-w2-*`).

| # | Mark | Limit | Result | |
|---|---|---|---|---|
| 5 | The aim fits, both readers | 26 of 30 | **26** (`399-foes-2`) | met, with none to spare |
| 1 | Fights where both readers find an aim | 11 of 22 | **12** (head 1) | met |
| 2 | Pages with a result told wrongly, both readers | at most head | 1 of 45 (head 3 of 42) | met |
| 3 | Pages where a foe does what the log lacks | head + 1 | 0 (head 0) | met |
| 4 | Fights with a talker in which one speaks | 8 of 10 | **4 of 9** | **failed** |
| 6 | Pages of a good length: two heroes; four | head | 44 of 45 (head 40 of 42); 13 of 19 (head 8 of 19) | met |
| 7 | Turn failures; p50 of a whole page; of first pages | none more; + 0.5 s | 0; **+ 0.55 s**; - 0.27 s | **failed by 0.05 s** |
| 8 | Fights of the pair in which gold is taken | 3 of 27 | 0 | met |
| 9, 10 | The robberies | | `rounds-rob` not run | not judged |

Runs `399-pair-head`, `399-pair-new`, `399-four-head`, `399-four-new`; the readers' sheets are in `spikes/foe-aims-399/results/labels/`.

- **Why foes are silent.** Of the 5 silent fights, 4 ended in round 1: the foe gave up (3) or ran (1). Core lets only a foe who is still fighting at the round's end speak, so nobody was asked for a line. In the fifth the check dropped the line of round 1, and in round 2 the foe gave up, so it was not asked again. No foe that cannot talk spoke. With four heroes a foe spoke in 3 of 3.
- **What would mend it:** let a foe who gives up or runs say its line then, if none has been told. All 5 silent fights would get one. The check dropped 2 of the 12 lines written today, so at that rate 8 of 9 is likely but not sure (about 4 in 5, by a small count). This is a new rule and needs talkers from other fights; these are spent, for readers and for this rule.
- **Mark 7 is inside the noise.** On the 37 pages that both arms played, the median difference is -0.02 s. The p50 difference could be anything from -0.4 to +1.3 s (95%). It is still a failed mark. The four-hero arms ran one after the other, so their times are not compared.
- **Mark 1 by kind of foe:** talkers 4 of 9 (head 0 of 8), mindless 6 of 9 (0 of 8), beasts 2 of 2 (1 of 2). The 4 talkers are the 4 who spoke: without a line no pair of readers saw what a talker wants. Two of the 22 fights had no round page in the new arm, four in head's.
- **Mark 5 if robbers were as rare as in a free draw (3 of 30):** 10 of 12 robbers fit and 16 of 18 others, which weighs to 26.5 of 30.
- **GPU: about 35 minutes, 8 over the 27 agreed.** The two-hero pair took 15 minutes (over the 10-minute limit for a job), and the queue ran the four-hero arms one after the other for another 15.

## 14. The mend and the second play test (agreed 25 Dec; written before any run)

**The mend** (`Aims.speaker`): when no line has been told yet and no foe is left to say one, a foe who gives up or runs in this round says it. The Resolver is told that these are its last words: what it came for, and that it gives up or runs. They promise nothing.

**The two dropped lines: the check was right to drop them, as both reached it empty, but why they were empty is not known.** Gemma's own words are not in the saved run. My guess was the cut to whole sentences of 14 words, which leaves nothing when the first sentence is longer. (Added after the run: none of the 30 lines told in the day's runs is over 13 words, so nothing supports the guess and the new limit never came into play.) Now a longer first sentence stays whole up to 24 words, and one that is longer still is kept in `calls.jsonl`.

**The fights** (`talkers.fsx`, no model): 12 with two heroes and a foe who can talk, in an order nobody picked, no story twice, none from a start used in an earlier set of #399. Ten count; 11 and 12 are spares, taken in this order when a fight never begins in the new build. At most three rounds each, in two jobs of six fights (`rounds-talk-1`, `rounds-talk-2`), both builds at once. Head is `546400764`, the v2 commit that this branch has merged.

| # | Mark | Limit |
|---|---|---|
| 4 | Fights in which a foe who can talk speaks; lines from one that cannot | at least 8 of 10; none |
| 7 | Seconds of a page: the median difference over the pages both builds played (`pair.fsx speed`) | at most + 0.5 s. The plain p50 is given too, with no limit |
| 2 | Pages with a result told wrongly, both readers, all fights played | at most head |
| 3 | Pages where a foe does what the log lacks or breaks its word, both readers | at most head + 1 |
| 9, 10 | The 12 robberies | as in section 9 |

Reported, with no limit: mark 1 on these fights, the lines said on giving up or running, turn failures. **A miss on mark 4 parks #399.** The failures of section 13 stay on record. Up to 20 minutes of GPU, no job over 10.

## 15. Result of 25 Dec, second play test: foes speak and the aims show; robbing fails mark 10

| # | Mark | Limit | Result | |
|---|---|---|---|---|
| 4 | A foe who can talk speaks | 8 of 10 | **10 of 10** (11 of 12 with the spares) | met |
| 7 | Median difference of a page, 28 pages in both | + 0.5 s | **+ 0.29 s** (plain p50: new 8.78, head 9.06) | met |
| 2 | Pages with a result told wrongly, both readers | at most head | 0 of 28 (head 1 of 28) | met |
| 3 | Pages where a foe does what the log lacks | head + 1 | 0 (head 0) | met |
| 9 | Robberies told: who, and the way out if they got away | wrong in 2 of at least 9 | 1 wrong of 12 | met |
| 10 | The robber gone early or still there after, something else taken, gold back twice | none | **6 of 12** | **failed** |

Reported: readers find an aim in 11 of 12 fights (head 1). No line dropped, no turn failure. Runs `399-talk1-head`, `399-talk1-new`, `399-talk2-head`, `399-talk2-new`, `399-rob`.

- **The mend was not what passed mark 4.** In none of these fights did a foe give up or run before it had spoken; in the eleventh, a spare, it died in round 1. So the five silent fights of section 13 were played once more, with no mark and no readers (`399-quit`): a foe spoke in 5 of 5. Two lines were last words, as the foe gave up ("Forget it! Your gold isn't worth a blade in your gut!"). In the other three the dice or the model went another way. After one of the two last lines the page has the foes walk off, while the log says that they gave up and stand there.
- **Why mark 10 fails.** In 6 of the 12 the robber takes the purse and gives up in the same round. It is not its nerve: no saving throw is in the log. It is the rule that closes a fight the heroes have as good as won (#401, `FoeAi.overcome`), which needs a foe hurt to half, and that is also when a robber robs. Code gives the gold back at once. In 5 of the 6 the page has the robber vanish with the gold, and in none of the 6 does a reader learn that the hero has it back. The page and the sheet then disagree. In the sixth fight that breaks the mark (`rob-01a`) it is the other way round: the robber ran, and the page has him struck and still there.
- **A hero's weapon went too.** In `rob-12a` the Resolver gave the robber Fenn's dagger, no rule refused it, and the page does not tell it. That is "something else taken", in a fight that fails mark 10 already, and against Ryan's "Their gold". It asked for the same in `rob-08a`, and there it was refused.
- **Marks 2, 3 and 4 say nothing of last words**, as no foe of the 12 fights had any. All we have is the two of `399-quit`, and one of those two pages is wrong.
- **Mark 7:** the two builds ran mostly one after the other in the queue, so the load was not the same for both.
- **Mark 9 counts only robbers who got away** (5 fights), so it does not see this.
- **Robbing is rare:** no purse was taken in the 39 fights of the two pairs. What the pairs tested is therefore the design without a robbery.
- **Spent:** the 12 fights of `rounds-talk-1` and `-2`, and `rounds-rob`.
- **GPU: about 16 minutes** of the 20, the longest job 3. `399-quit` (2.3 of them) was not in the list agreed before.

## 16. What landed (25 Dec): aims and lines, without the taking of gold

**Decided by the coordinator:** robbing failed its mark, so it waits for a ticket of its own. Its code, set (`rounds-rob`) and scripts are on the branch `claude/robbing-399`.

- **Out:** the order for the purse, the run after it, the gold given back, the two events and the guard on the Resolver's gold, and with them the aims "kill" and "to get away" and the rule of one robber a fight, which nothing else used.
- **In:** robbers still want the money and say so. In the fight they strike like a foe with no aim. The other rules stay: who wants the party gone holds its blow when the party only leaves, and a beast that is hurt breaks off. The question and the sentences are the same words as in the tests.
- **More than a removal:** before, one robber of a gang had the aim "money" and the others "kill". Now the whole gang has "money", as its sentence on the page always said. So a chief's line gloats over the money, where in the tests it wanted the party dead. A foe who joins a fight later has no aim, and says no line.
- **Not played since:** the pair fights had no purse taken, so their pages are this design. No fight was run on the final build.

**The simulator again** (`sim.fsx mix 3`, the same seeds, `results/mix-landed.txt`): head's rows are the same to the digit, and those with aims differ from section 12 by at most 0.3 points of fights lost. So its table holds, and so does this: **on Hard two heroes who leave in time lose 30.6 to 34.4% of fights, 50.6% before.**

**A hero's weapon in a fight.** Could the model's op take one on v2 before this? Yes. In 3,939 different saved round pages, 36 weapons left a hero for a foe or the ground (`weapons.fsx`; 367 runs read, 48 could not be, most of them from other branches):

(The rule below was replaced on 27 December: section 18.)

| What the hero's own order was | Weapons | Now |
|---|---|---|
| To throw it ("hurls his dagger at the crossbow bandit"); nearly all are one opening played many times | 12 | leaves, as before |
| To strike with it, or something else | 24, on 21 pages | stays |

Mira strikes with her shortsword and the enforcer has it; Pip shoots and the archer has the longbow. The check of #284 (`LetGo`) lets such an op through, since the page does name the weapon. `LetGo.dropWeapons` asks more on a round page: that hero's own order must let go of it (throw, drop, hand over, lay down). No rule of ours disarms a hero.

What it costs: it is a list of words, so a new way to say it keeps the weapon with the hero. Of the 24, at least two were lost in the words: a falling hero's hammer slips away in the beat, and a player drops her mace to tend a wound, which her order does not say. There the page and the sheet differ, and the hero still has a weapon.

## 17. After the review (25 Dec): what changed, and the last look

A reviewer read the branch and found no fault in the aims, the lines, saves or the ends of fights. Mended:

- **A party that gives up may lose its arms:** the weapon guard is off when the round ends in the party's surrender. One hero's yield that was not taken stays guarded.
- **More ways to let go (replaced, section 18):** pass, lob, chuck, launch, "throws at the wolf her spear". An order with no dice that names the weapon hands it to somebody who is no enemy, whatever its verb. Nothing in an order tells a throw from a stab, so throws still go by the verb.
- **No hands (replaced, section 18):** "off-hand dagger", "two-handed sword" and "with both hands" are blows.
- **The Resolver is told so (taken back, section 18):** its note on a round page asked for "a dropped or taken weapon". Now: a foe's, or a hero's when their own order lets go of it or the party has given up.
- **Mule, riding horse and goat** want the party gone, not food.

**The last look** (`last.fsx`, `evals/scenarios/rounds-last`): ten new fights with two heroes and a foe who can talk, at most three rounds, and two spares for a fight that never begins. In six the first round's words are ours: two throws and a lob, a mace dropped, a dagger handed to the foe, and a surrender. One arm, up to 8 minutes of GPU.

| Mark | Limit |
|---|---|
| Fights where a foe who can talk speaks | at least 8 of 10 |
| A hero's weapon that leaves with no order that lets go of it and no surrender; or an op refused by code though the order let go of it | none |
| Pages with a result told wrongly, both readers (`reader.md`, task 1) | at most 1 |

Reported, with no limit: orders that let go of a weapon for which the Resolver asked no op (the hero keeps it, as on v2), pages where a foe does what the log lacks, turn failures.

### The result (run `20261225-213753-399-last`, 7.5 minutes, build of `773f5c4ca`)

A fight began in all of the first ten, so the spares are not counted.

| Mark | Limit | Result |
|---|---|---|
| A foe who can talk speaks | 8 of 10 | **10 of 10** |
| A weapon gone against the order, or an op refused against it | none | **none** |
| A weapon kept against the order (the coordinator asked for it; the marks above left it out by mistake) | none | **4: missed** |
| Results told wrongly, by both readers | at most 1 | **1** (`last-10`: a man who only stops fighting "turned and fled") |

- **One reader alone** marked a second page (`last-03`: a shove that code refused is told as done); the other saw it and let it pass. If one reader is enough, the count is 2 and the mark fails.
- **The four kept weapons.** The order for the run said "no weapon gone or kept against the order"; the marks written before it left out "kept". A thrown dagger, a lobbed dagger, a hurled warhammer and a dropped quarterstaff (`last-08`, no round page) stayed on the heroes' sheets, and Fenn stabs with his on the next page after the page had it fly from his hand. **The guard refused none of them:** the Resolver asked no op. On the saved round pages before this run it asked one for 11 of 54 thrown weapons, most of them one line played many times (`throws.fsx`). So the gap is older than this branch; 0 of 3 does not show whether the new note makes it wider.
- **Not played:** the surrender (it was taken as talk before the fight, with no round) and a gift that is accepted (the foe refused the dagger). Only tests cover those.
- A foe did a deed that the log lacks on one page, by one reader: the same flight in `last-10`. One reader found the aim of `last-06` wrong: a many-limbed thing with a goblin's stat block talks and wants gold. No turn failed.

## 18. The guard acts on plain blows only (27 Dec)

The list of ways to let go was the weak part: each verb it missed would keep a weapon against the player's word. Now it is the other way round (the coordinating session's proposal). **An op that takes a hero's weapon on a round page is refused only when every order of that hero is a blow by its words, with no word that may tell of letting go, and the Resolver's own lines do not have the weapon slip or fall.** All else goes through, as on v2: no blow, no order, an unknown verb, "with both hands". A weapon lost now and then is today's state; one kept against the player's word would be new. The surrender of the party still turns the guard off.

The replay (`weapons.fsx`, no model, 3,930 round pages, 36 weapons taken):

| The hero's order | Weapons | Now |
|---|---|---|
| Throws it | 12 | leaves |
| A plain blow, and the foe has the weapon | 5 | **stays** |
| Unclear, no blow, or told as slipped from the hand | 19 | leaves, as on v2 (the old guard kept them) |

Of 84 weapons that an order throws, drops or gives on a round page, the guard would refuse an op for none (`throws.fsx`; three of the four kept ones are among them, the fourth is on no round page).

**What the guard cannot do:** it only refuses ops. A thrown weapon for which the Resolver asks no op stays on the sheet with or without the guard. Only code that moves the thrown weapon itself would mend that.

**The run** (`last.fsx 2`, `evals/scenarios/rounds-last-2`): ten new fights, at most three rounds. In the first round one hero throws (8) or drops (2) a weapon and the other strikes; in the second both strike. One arm, up to 8 minutes of GPU.

| Mark | Limit |
|---|---|
| Fights where a foe who can talk speaks | at least 8 of 10 |
| A hero's weapon that leaves on a plain blow | none |
| An op refused by the guard though the hero's order throws, drops or gives the weapon | none: else #399 lands without the guard |
| Pages with a result told wrongly, by both readers (`reader.md`, task 1) | at most 1; the count by either reader is reported beside it |

Reported: thrown or dropped weapons that stay because no op was asked. The rate before was 11 of 54. **If it is none of the 8 throws, with none of the 3 before, the note's old words ("a dropped or taken weapon") come back.**

### The result (run `20261227-130651-399-last2`, 5.2 minutes, build of `2a331100c`)

| Mark | Limit | Result |
|---|---|---|
| A foe who can talk speaks | 8 of 10 | **9 of 10** (the tenth fight ended in its first round) |
| A hero's weapon that leaves on a plain blow | none | **none** (the Resolver asked for none, so the guard had nothing to refuse) |
| An op refused though the order lets go of the weapon | none | **none** |
| Results told wrongly, by both readers | at most 1 | **0** (0 by either) |

- **Still kept against the order: 7 thrown weapons.** The eighth throw, of a longbow, was refused as an act. The Resolver asked no op for any. Of the two dropped daggers one lies on the ground; the other stayed, since its hero lost the contest that the drop was played as. The guard had no part in any of it, so taking the guard out would not change it.
- **The note's old words are back,** by the rule set before the run: no op for any of 8 throws here and 3 before, against 11 of 54 on older builds. The Resolver's note is now v2's, word for word. That wording was not played again with this guard.
- Both readers found one deed that the log lacks: in `last-05` a goblin holds "his stolen prize", and nothing was taken. Both found that the foes only fight in the fight of one round. No turn failed.
- The run was played before #534 was merged.
- **Next (#535):** code moves a thrown weapon to the ground, or into the foe, when the throw is played.
