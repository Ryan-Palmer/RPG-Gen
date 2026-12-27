# A foe that attacks but stands next door (#541)

27 Dec. Scripts and the readers' brief: `spikes/next-door-541/`.
**Result: the first rule failed and is out. The second is built on the branch; it missed one of its three marks by one page, and waits for the coordinator.**
**First rule (the danger step asks about such a foe): failed its first mark, harm. It brought in 17 of 24 foes that truly were next door, where 1 was allowed. Built in `b94994de0`, taken out again. See "The run".**
**Second rule (a hero's own blow brings the foe in): marks 1 and 2 met (all 24 first blows are rolled, none of the 35 others moves anybody), mark 3 missed: one page differs that my list did not hold. See "The second rule".**
**In short: #286's danger step was made to bring such a foe in, but it hardly ever asks about one that the page has just made. It looks for the foe's name, and the page says "a skeleton", not "Skeleton Guard". One condition lets it ask. No new question. It can reach at most 15 more of the 28 such foes since 24 December.**

## The count

The bug hunt's count holds (150 pages in 109 stories since 1 December, by my script). Counted by the foe a hero really aimed at: **130 acts in 95 stories.** Two blind readers said where the foe stands on the page before.

| How the foe came to be next door | Acts (stories) | With the heroes | Truly next door | Not settled |
|---|---|---|---|---|
| **Made there** by the Resolver | 55 (34) | **39** (22) | 7 | 9 |
| The party **fled a fight** (the rules' own Flee) | 35 (24) | 22 (17) | 11 | 2 |
| The party went on, no fight | 25 (24) | 5 (5) | 14 | 6 |
| The foe was moved away (it fled) | 15 (14) | 0 | 14 | 1 |
| All | 130 (95) | 66 | 46 | 18 |

- **Made in the wrong place** is the fault: 39 of the 66. The hunt's story is one of these.
- **Told as here though truly next door:** the 22 after a flight. The page of the flight tells a last bite, then the player strikes back. The log is right: nobody chases. Most are set lines of one test story set. I would leave them.
- **Never moved in:** the 5 where the party went on and the foe came after them only on the page.

**All foes made hostile away from the party** since 24 December: 67, on 12,384 pages. 28 are with the heroes, 27 truly next door (a watcher at the mouth of an alley), 12 not settled. So a foe may not simply be made "here".
**Code before words does not settle it:** on 5 of the 67 pages an op puts a condition on a hero (2 of those foes with the heroes, 2 next door, 1 not settled), and no roll has the foe act. The rules keep attacks out of the ops, so the split rests on the readers.

## The cause

The Resolver writes the place that the foe comes *from* ("from the stair below, a shape lunges"), or, when the party enters a new place, the old one, since a new place has no id yet.
`Dangers.standing` (#286) puts the threat question about a foe next door only if the page **names** it. A foe is made and first told on the same page, by its look. Of the 28 that were with the heroes, it asked about 1, and none came in.

## Rules in code alone: tried, not good enough

Written down before the readers answered (`d40465b54`), with the mark that 9 in 10 of the foes moved were with the heroes.

| Rule | Moves | With | Apart | Not settled | Mark |
|---|---|---|---|---|---|
| R1: made in the place the party leaves on that page: made where they arrive | 17 | 10 | 2 | 5 | failed |
| R2: made next door, nobody moved since, a hero strikes: it comes in | 37 blows | 29 | 3 | 5 | failed |
| R3: any foe one way off that a hero strikes | 72 blows | 46 | 18 | 8 | failed |

R2 is the nearest. Counted once for each foe, at the first blow, it moves 24: 19 with, none apart, 5 not settled. That is the second choice if the rule below fails. It waits for the hero to strike.

## The one rule

**A foe that the page itself made next door counts as named on that page.** One condition in `Dangers.standing`: a `CharacterCreated` of that foe among the page's events.
Then all is as #286 has it: "does this page show it threatening the party?" and "is it an enemy?", each in both orders, at 0.8. A sure yes brings it in and counts as the warning; the player answers; unanswered, it strikes. So a watcher wrongly brought in can become a fight that comes to the player: that is the harm to measure. A watcher in an alley should get a no: the question's own rule says that one who is far off, hiding or only heard does not threaten.

- **The question does not need the name.** In the saved answers since 22 December it gave a sure yes for 159 of 399 foes that the page does not name (40%) and 38 of 99 that it names (38%). In the hunt's story it said yes at 1.00, twice, about a guard that stood with the heroes and was not named.
- **What it would ask:** 35 more pages of 12,384. Of those foes 15 are with the heroes, 13 next door, 7 not settled.
- **What it reaches:** 15 more of the 28. The other 13: 1 is asked today, 3 share the place with a like foe that is asked about, 9 stay out by #286's own rules (too strong, the plan's people, a danger just over, another foe first).
- **Of the 35 struck foes that were made next door, 29 more would be asked about on the page that made them,** the hunt's Skeleton Guard among them.

## Marks, before any run

**The set:** 60 pages of 1 to 23 December, one a story, drawn by a hash. The rule would newly ask about 179; 150 are left when every page that a reader has seen here is taken out. The run is a script that asks the app's own `DangerStep.threatens`; the page texts stay in the ignored `.run/`, only ids and verdicts are committed. Two blind readers say with or apart first; only what both agree on counts. The 35 above are run beside it and only reported.

1. **Harm:** of the foes truly next door, at most 1 in 15 is brought in.
2. **Catch:** of the foes with the heroes, at least 2 in 3 are brought in.
3. **The hunt's own page** (grey-bot 6) says yes in 3 of 3 tries.
4. **Nothing else changes:** a page that made no foe next door asks what it asks today, on every saved page (no model).

**Read before the run** (`marks.tsv`): of the 60 foes the readers agree on 25 with the heroes and 24 next door; 11 are not settled. A foe counts as brought in when 2 of its 3 tries bring it. So mark 1 allows 1 of 24, and mark 2 needs 17 of 25.
**Mark 4 is met** (`asks.fsx`, the old and the new build, 30,122 ordinary pages since 22 December): 29,998 pages made no foe next door, and none asks anything else. Of the other 124, 87 now ask about the new foe.

If 1 fails, nothing is built. **GPU: about 5 minutes,** the two short questions on 95 pages, three times each. No story needs to be played: what follows a yes is #286's own code.

## The run

`20261227-173732-541-threat`, 2.2 minutes, 95 pages, 3 tries each; every page gave the same answer three times.

| Mark | Needed | Found | |
|---|---|---|---|
| 1. Harm: truly next door and brought in | at most 1 of 24 | **17** | **failed** |
| 2. Catch: with the heroes and brought in | 17 of 25 | 18 | met |
| 3. The hunt's page 6 | 3 of 3 | 3 of 3 | met |
| 4. Other pages ask what they asked | none changed | 0 of 29,998 | met |

The 35 pages read before tell the same: 13 of 15 with the heroes, and 8 of 13 next door.

**Why.** The two questions do not tell near from far. "Something scrapes on the stairs below" gets YES at 1.00, as a lunge does, although the rule says that one only heard or far off does not threaten. Asked of a foe that stands with the party that does no harm, and so #286's own test could not show it. A bar higher than 0.8 cannot help: 12 of the 17 have 0.99 or more in all four answers.

**#286 as it is in play is not hurt by this:** in 14,147 pages since 22 December it gave 140 warnings, and only 3 were about a foe brought from next door by its name (`brought.fsx`).

## The second rule: the hero strikes first

Agreed by the coordinator on 27 Dec, after the run. **When a hero strikes at a foe that a page made next door, and neither has moved since, the foe comes in and the blow is played.**

- **For it:** it cannot bring a fight to a slow explorer, since the hero begins it. No model. Of the 24 such foes since 1 December, 19 were with the heroes at the first blow, none apart, 5 not settled.
- **Against it:** it is rare, 5 foes in 14,147 pages since 22 December. A foe that attacks while the heroes only guard themselves stays next door. It failed its first mark as written (29 of 37 blows, counting every repeat).

**The rule, exactly.** On an ordinary page, no fight running: a party member's `Attack` at a living, Hostile non-player that stands one way off; a turn page (never the opening) made it in that place; no later page moved it or the party. It comes in only if the blow then passes every guard of the rules. The move is stored first among the page's events.

### Marks, frozen before the code is written (no model, no GPU; all three must hold)

1. **The 24 first blows:** on the saved world, each brings its foe in, the fight begins and the blow at that foe is rolled. All 24; a blow refused for any other reason counts as a miss.
2. **The 35 other saved blows** at a foe one way off (it fled, the party went on, it was there from the start) stay refused: nobody moves.
3. **Nothing else changes:** on every saved page since 1 December, round pages too, the fight's start is worked out with and without the rule. It may differ only on the 24 pages of mark 1 and on the 13 later blows at the same foes (in play these do not come up: the foe is in by then).

**Added while building, not part of the frozen marks:** a test of a whole turn showed that a blow at the foe *by its name* never reached the rule. The older named-target check (#132) refused it first ("there is no skeleton here to attack"), so the page holds no blow and `blows.fsx` could not see it. Since 20 December, when pages began to keep the Interpreter's own answer, there are 3 such blows, all in the hunt's story, pages 9 to 11 (`named.fsx`). That check now counts such a foe as here, for a blow at it and for nothing else. All 3 are let through. This paragraph and the code came in the same commit, so it is a check, not a mark. The change can be left out on its own (`Interpret.refuseAbsent`). Old against new on the 22,155 pages that keep the answer (`check.fsx`): only these 3 differ. The evidence for it is thin: in play that guard would have been in since page 7. Without it a first blow that uses the foe's name would be refused.

### Result (`drawn.fsx`, 66,266 saved pages)

| Mark | Needed | Found | |
|---|---|---|---|
| 1. First blows that come in, begin the fight and are rolled | 24 of 24 | 24 | met |
| 2. Other blows that move somebody | 0 of 35 | 0 | met |
| 3. Pages that differ and are not listed | 0 | **1** | **missed** |
| Beside the marks: blows by the foe's name let through | 3 | 3 | |

**The one page** (`20261210-113627-passive-a` compass-passive/1, page 11): Bram shoves a rat with his shield and Mira strikes at it. `blows.fsx` kept one act for each foe, the first, so it filed the page under "contest" and lost the blow. It is a hero's blow at a foe that a page made next door, and both blind readers had put that rat with the heroes. So the rule did what it says and the list was one short: 25 first blows, 20 with the heroes, none apart, 5 not settled. The mark was frozen with the list as it was, so it counts as missed.
The other pages that differ are the 37 listed and 2 copies of them in other runs.

**To watch, not a gate:** foes that the rule brings in, and of those the ones truly next door; at most 1 in 10 is the aim. At 5 foes in 14,147 pages no story is played for it. The page timings count each one (`nextdoor`), so `rescore` and the nets report show when there are enough to read.

## Limits

**Of the second rule**

- Only a blow counts (`Attack`). A shove, a grapple or a spell at such a foe is refused as before: not measured.
- Other foes made with the struck one stay next door until a hero strikes at them, and nobody comes in while a fight runs.
- The `/attack` command still offers only who is here. So does the attack question (#180): with another foe here it can move the blow to that one.
- The whole-turn test leaves every side question unanswered, so what a model says to them there is not tested.
- The page's facts now say "Skeleton Guard goes to <this place>" to the writers. How they tell it is not read.

**Of the first**

- The question's own test was on foes standing with the party, not on ones next door. That is what the run is for.
- The two counts have different windows: acts since 1 December, foes made since 24 December.
- It brings in one foe a page, and not one that is told only later or that the party has left.
- Beside it: #425 made seven guards in the hunt's story because the first stood next door. #517 is another fault: there the act is refused rightly.
- Players are bots, readers are models. A foe that `Hostility` had calmed when it was made is not counted.
