# The player names a place the story does not have (#484)

24 December, measured on 25 December: **choice A is built (`Setup.NearbyPlace`, `Samples.ready`). The first run failed mark M4 (section 7); the second, on new lines with a new M4, passes every mark (section 9).** Sections 1 to 6 were written before the run. The marks in section 6 do not move after a run.

**The cause is ours.** The opening tells of places in its description and never makes them: "Across the water stands the customs house; an alley leads off toward the fish market". The state has one place, Saint Orla's Steps. The page knows the customs house and the state does not, so the Resolver can only pick from the places it is given. **Advice: make the places an opening tells of when the story begins (A), then count again.** A question on each move (B) waits for that count.

## 1. How often

Of 8,797 different lines in saved pages out of a fight, one reader marked 1,460: 535 that stand in a scenario or test file, 900 drawn from the rest ("the bot": the player-bot and the other generated players), and 25 of the played stories.

- **The bot sets out for a named place on 36 of 900 lines (4%)**, 7 presses of the map's button left out. **On 24 of the 36 the story does not have the place** (two readers, one difference counted in): so about 1 line in 40.
- **19 of those 24 places stand in the opening's own description**: the cave mouth, the fish market, the pine woods, the customs house, the chapel, the alley. Of the other 5, two were told of later and three never (taverns in some far town).
- **There are no lines by a person to count.** The played stories are our smoke script, over and over; the few lines typed once are too few.
- Five scripted lines name a place that the state often lacks: the customs house (two lines), the fish market, the old ferry landing, the pine woods. All stand in the openings. That is 1,347 pages in all, 130 of them since 23 December.

## 2. What happens

| The state, for those five lines | All saved pages (1,347) | Since 23 Dec (130) |
|---|---|---|
| **sends the party to another place it has** | **62 (5%)** | **14 (11%)** |
| makes the place and goes | | 22 (17%) |
| makes the place, does not go | | 3 |
| makes a place of another name | | 1 |
| does not move them: a line for the whole party | | 33 (25%) |
| does not move them: a line for one hero, so rightly (the party never splits) | | 57 (44%) |

Two blind readers read 113 pages (77 scripted since 23 December, 36 of the bot's) and agreed on 109.

- **The page is right and the state is wrong.** Of the 15 pages where the state went to another place or another name, the words head for the place the player named on 14.
- **Where a line for the whole party did not move the state, the page has them there or on the way on 14 of 23.** That is #384's fault.
- **The DM says no only where it should.** It refused 1 of 77 scripted lines (locked doors) and 4 of the bot's 36, all four a wish to teleport. That is thin: only three lines name a place that nobody had told of.
- **The bot goes to another place in 1 of 36.** The 14 above are two scripted lines and one page of a third. So a player meets this fault less often than our runs do.
- **On all 15 the state had only one or two other places to offer, and never the named one.** The Resolver took what there was.

**When the state has the place, nobody goes elsewhere: 0 of 113 pages of the five lines, against 62 of 1,347.** A hint, not a proof: those stories had already been there, or had made it. It is also not a law: "back toward the beach" went to another place on 14 of 178 pages although the story had the beach, under the name Cliff Foot.

## 3. The rule

| The player sets out for | Code and DM |
|---|---|
| a place the story has told of | it is in the state, so it is an ordinary move. **A makes this true for openings** |
| an ordinary place that would be here ("the nearest inn", "somewhere dry") | made when they go, as now |
| a place nobody told of that cannot be here, or a way that is not possible | the beat says so and nothing is made, as now. No new rule: the few cases there are came out right |
| **any of these** | **never another place in its stead** |

## 4. The two choices

**A. The opening gives its places (advised; built).** Each ready opening lists its places, each with a line, a look and the way there and back (`OpeningSpec.Nearby`), and `Setup.opening` makes them. `Samples.withSetup` was the first plan, but it runs after the arc is written, so the arc's writer would not see them and #469 could make one twice. The app and the story runs use `Samples.ready`. No model call and no prompt text. The frozen sets that build on `Samples` directly (invites, deals, exploits, briefs, set pieces, journeys) keep the bare openings and do not change.

| Opening | Places |
|---|---|
| The Drowned Bell | the customs house, the fish market, the shuttered chapel |
| The Silver Compass | the cliff ledge and its cave mouth, the old ferry landing, the pine woods |
| Greyhollow | the stair down |

- They are on the map from page 1 as seen and not visited. Nothing of the arc shows. An arc place is tied to one in the world only when the names are the same word for word (`Arc.sameName`), so "The Customs House" would become a second one beside "Customs House". So a cast place is now tied whether or not it has "the" (`StoryArc.inWorld`), and the writer sees the places, since they are in its state. **#469** makes an act's place when the act begins, but only one that is not in the world: it must not pick one of these for a place half a day off (told to its session).
- **A story from the creation screens** has its first place written by the model, and nobody has counted how often that line tells of others. Of the 17 other openings in saved runs, one does (Mill Ford: a ruined mill, not made); Tarrow Cross names inns and a hall within the village itself. The run below counts it on 20 new ones; if 4 or more do, that draft needs its own step.
- **Cost:** the two cassettes keep the bare opening, so they replay unchanged. Dev runs change. Dev runs from before cannot be compared with runs after.

**B. A question on the move (held).** When the Resolver sends the party to a place that shares no word with the player's line, ask one closed question: is this the place the player named, or did they set out for another? For another, the small new-place call (#182) makes it. Since 23 December that would be asked on 136 of 4,008 pages, and all 14 wrong moves are among them. The other 122 are not in that count and look right (no reader has judged them), and our questions of this kind have cost 12 to 15% true moves. Build it only if A leaves more than 2%.

## 5. Borders

- **#426, a local names a hub:** that is a place the arc made and a *person* tells of. This is a place the *opening* tells of. Its section 4 (a told place that is nowhere) is the same fault on later pages, and stays there.
- **#453, journeys by typed words:** begins only when the story has the place and it has miles. This ends when the story has the place. A gives #453 more places to offer.
- **#384, the state misses a move:** not solved here, only reported (section 6, R1).
- **#435, still on the way:** the state may be early. The marks count that as right.

## 6. Marks, before any run

**The set** (`spikes/missing-place-484/lines.json`, `turns.json`, frozen before the run): 20 lines, each played as one turn from 3 different saved stories (first planned as 3 seeds of one), head and new: 120 turns. "Another place" is one that was in the state before the turn and is not the named one, under any name; the names are compared by code and the doubtful ones read. The starts are pages where the fault can happen: the story has one or two other places and not the named one (as on all 15). The new arm has the opening's places added at its page 0. 3 lines are the scripted ones for the whole party; 12 are new and set out for a place the opening tells of; 5 name one it does not (two ordinary, three impossible). The 17 new ones are written by an agent that has seen only the opening pages, all for the whole party. Two blind readers.

| # | Mark | Needed |
|---|---|---|
| M1 | Told places (45 turns): the state goes to another place | new at most 1. If head has fewer than 3, the mark says nothing |
| M2 | New, told places: the page has them there or on the way, and the state is at that place | at least 20 points above head |
| M3 | New, told places: a second place made for one the state has | at most 4 of 45 |
| M4 | Places not told (15 turns): the state goes to another place. The new arm has three more places to go wrong with | new at most 1, and not more than head |
| M5 | New: failed turns, broken invariants | 0; repairs at most head + 4 points |
| M6 | Core tests: the map on page 1 shows the places as not visited, with ways both ways; no arc name shows; an arc place of the same name is tied to it | all |
| R1 | Reported: page there, state not moved (#384), both arms | |
| R2 | Reported: of 20 new openings from the creation screens, how many tell of a place that is not made | |

If M1, M4, M5 or M6 fails, nothing lands. If only M2 or M3 fails, the coordinator decides.

**GPU, eval mode:** 120 turns at about 12 s is 24 minutes, about 14 with both arms at once; 3 for R2. **About 17 minutes**, and the shared cassette recording when it lands. **Odds, my guess:** M1 2 in 3 (and 1 in 4 that head has too few to say), all of them 2 in 5. M3 is the weakest: with the fish market in the state, the Resolver still made a new place on 13 of 48 pages.

**Limits.** Nearly all counts rest on five scripted lines and two openings. One reader marked the 1,460 lines. "Has the place" was judged by a word in the name.

## 7. The run, 25 December

Eval mode, 120 turns, 0 failed. Two blind readers agree on 105 of the 120 pages.

| # | Head | New | |
|---|---|---|---|
| M1 told places: the state goes to another place | 11 of 45 | **0 of 45** (at most 1) | pass |
| M2 page there or on the way (both readers), and the state at that place | 12 of 45 (27%) | **26 of 45 (58%)**, 31 points more (at least 20) | pass |
| M3 a second place made | 0 | **0** (at most 4) | pass |
| M4 places not told: the state goes to another place | 3 of 15 | **5 of 15** (at most 1, and not more than head) | **fail** |
| M5 failed turns, broken invariants; pages repaired | 0, 0; 3 of 60 | **0, 0; 2 of 60** | pass |
| M6 Core and Engine tests | | all | pass |
| R1 page there, state not moved | 17 of 45 | 10 of 45 | |
| R2 rolled worlds whose opening tells of a place that is not made | | 0 clear of 20; 2 doubtful (a forest around a gate, peaks far below) | one reader |

**M4 fails and the mark does not move, so nothing lands.** Its five turns, read after the run:

- **The airship dock, 2 of 3.** The new arm puts the party at the Old Ferry Landing. In both arms, all 3 pages take them there, or close to it, instead (both readers: elsewhere). In head the state stays at Cliff Foot, because it has no landing.
- **The stairs to a tropical beach, 3 of 3.** The words are "we both go down the stairs to the sunny tropical beach", and the new arm has The Stair Down. On two pages the party goes down the stairs; on the third it stands at the top, and the page says that there is no beach. Head also moved on 2 of 3, to places those stories had below the gate.

So on four of the five the state agrees with the page, and on the fifth it is a few steps ahead. On the airship lines the page swaps one place for another, in head too; the new places let the state follow it. The mark counted that as the state's fault. This is a reading after the scores and not a pass. The swap on the page is a fault of its own that choice A does not touch.

**What could come next, for the coordinator.** A new mark for places not told, that counts the state against the page (the state goes where the page does not), frozen before a run on new lines that nobody has played, with more than 5 lines and both ordinary and impossible places. The code need not change. If the swap on the page itself matters, that is choice B or a ticket of its own.

## 8. The second run: marks, before any run

25 December. The coordinator asked for it; the code of choice A does not change. It is the last run of this form.

**The set** (`spikes/missing-place-484/lines-2.json`, `turns-2.json`): 55 new lines by an author who saw only the three openings and not this design. 15 set out for a place the opening tells of, 40 for one it does not (20 ordinary, 20 impossible, all different). One turn for each line, from 55 different saved stories, none on a page the first run used and none with the named place in its state. Head and new, one build with v2 merged: 110 turns, about 18 GPU minutes.

**Two blind readers** see each page, the place named and the place where the record puts the party; they are not told of arms. For the record's place they say THERE, ONWAY (on the way to it, or leaving for it) or NO (the page has them somewhere else, or not gone). Where they differ, a third blind reader decides.

| # | Mark | Needed |
|---|---|---|
| M4 (new) | Places not told (40): the state moves, and the page does not have the party there or on the way: NO | new at most 1 more than head |
| M4 (old, reported) | Places not told: the state goes to another place that was there | no mark; shown beside the new one |
| M1 | Told places (15): the state goes to another place | new at most 1. If head has fewer than 3, the mark says nothing |
| M2 | Told places: page there or on the way, state at that place | at least 20 points above head |
| M3 | Told places: a second place made | at most 1 of 15 |
| M5 | New: failed turns, broken invariants | 0; repairs at most head + 4 points (2 turns of 55) |
| M6 | Core and Engine tests, and the gate | all |
| R | Reported: pages that take the party somewhere else than the place named, and pages that refuse it, on the 40 ([#502](https://github.com/Ryan-Palmer/RPG-Gen/issues/502)) | |

If M1, M4 (new), M5 or M6 fails, nothing lands. If only M2 or M3 fails, the coordinator decides.

**Limit.** The new arm adds The Stair Down to stories that may already have "The Deep Stair" of their own; a real story with the places made at page 0 would seldom have both.

## 9. The second run, 25 December: every mark passes

Eval mode, 110 turns, about 16 GPU minutes, 0 failed. The two blind readers agree on 105 of 110 pages for the named place and on 107 for the record's place; a third settled the 8 pages with a split. The set is spent.

| # | Head | New | |
|---|---|---|---|
| **M4 (new)** places not told: the state moves where the page does not | 3 of 40 | **2 of 40** (at most 1 more than head) | pass |
| M4 (old, reported) places not told: the state goes to another place that was there | 16 of 40 | 19 of 40 | |
| M1 told places: the state goes to another place | 6 of 15 | **0 of 15** (at most 1) | pass |
| M2 told places: page there or on the way, and the state at that place | 3 of 15 (20%) | **10 of 15 (67%)**, 47 points more (at least 20) | pass |
| M3 a second place made | 0 | **0** (at most 1) | pass |
| M5 failed turns, broken invariants; pages repaired | 0, 0; 1 of 55 | **0, 0; 1 of 55** | pass |
| M6 Core and Engine tests, and the gate | | all | pass |
| R the page takes the party somewhere else than the place named, places not told | 17 of 40 | 11 of 40 | |
| R the page says that the place is not here, places not told | 3 of 40 | 7 of 40 | |

- **The first run's M4 stays a fail.** That mark was frozen, and it failed. The old mark would fail here too: 19 against 16. This set shows what it counts: a place that nobody told of makes the state go somewhere else on two lines in five, with or without choice A, and nearly always because the page went there first.
- **The new arm's two faults:** the party takes the high path to a monastery and the state goes down The Stair Down; it leaves the docks for a bathhouse and the state goes to the fish market (head does this too). Only the first is a place that choice A made.
- **The page that swaps the place** is common in both arms: 9 and 6 of 20 ordinary places, 8 and 5 of 20 impossible ones. That is [#502](https://github.com/Ryan-Palmer/RPG-Gen/issues/502). New has fewer; no mark was set for it, so it is no claim.
- **Not solved:** on 5 of the 15 told lines the state is still not at the place (4 stayed, 1 went to a landing further down the stair).
