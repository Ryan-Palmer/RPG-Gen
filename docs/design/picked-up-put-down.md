# The player picks a thing up or puts it down, and the state does not (#455, #450)

**Status (24 Dec): count and proposal. Nothing is built, no model was used, and the marks wait for approval.** Scripts and brief: `spikes/where-things-455/`.

## 1. Tried before?

Both were looked at and set aside; neither was ever built or run.

| Ticket | Record | Why it stopped |
|---|---|---|
| #455 | `picked-up.md`, parked today | rare, and its question read the finished page, so the Narrator's words would change the state |
| #450 | `let-go.md`, part B, held back today | bots rarely do it, and a thing put down had no way back to the hero |

Two prompt lines about things put down failed as well (`lost-items.md`, #284). The proposal below is another design: it reads the player's line and the plan, never the Narrator's page, and it works both ways, so a thing that was put down can come back.

## 2. The count

10,317 saved story pages since 22 December, off a fight round, each once. Code chose the lines where a word of taking or putting down stands beside the thing; one blind reader judged those 207. I skimmed the 150 lines that this left out, not blind.

| The player's own act, and the plan or page tells it as done | Told | The state is wrong |
|---|---|---|
| Picks up a thing that lies there | 27 lines (35 pages) | **8 (8)**: on 6 no hero has it, on 2 the hero got a second one and the first still lies there |
| Puts down, drops or throws away a thing they have | 11 lines (17 pages) | **7 (11)**, 4 of them a shield, which keeps giving its Armour Class |

- **Together 19 pages, about 1 in 540.** Bots seldom do either. When a player does, the state misses about 1 pick-up in 4 and more than half of the put-downs. The older `lost` sets agree: things left behind on purpose stayed with the hero in 13 of 36 and 11 of 18 answers.
- **Used while it lies on the ground:** on 5 more lines a hero holds up or reads a thing that the state has on the ground (a map, a ritual focus, a ledger).
- **Finds that only the Narrator hands over** (#455's first fault): not counted again. Of the earlier readings, 15 of 244 things since 22 December, the plan with it on at most 6.
- **Ryan's stories:** 127 pages. One pick-up, and it worked. No put-down.

## 3. Which step goes wrong

- **Pick-ups: the Interpreter.** On all 6 pages where no hero has the thing, the player picks it up *to look at it* ("picks up the ledger to examine the writing"), and the act becomes "examine the ledger" (once a refused spell). The pick-up is gone before the Resolver starts. Where the grab is the act itself, the state is nearly always right.
- **Put-downs: the Resolver.** The act is right in 6 of the 7 ("drops her shield to grip her warhammer"), the plan tells it in 6, and no op moves the thing. In the `lost` sets too, 19 of 24 misses have no op at all.

## 4. The smallest cure: one question for both

After the ops are settled, off a fight round, about a thing that no op touched: **"When this is over, where is the <thing>?"** It reads the player's line and the plan. One letter for each member who may have it, one for "it lies here, and no hero holds it", one for "somebody else has it, it is gone, or the text does not say".

- **Asked about** a thing lying here that the player's line names, or a hero's thing that stands beside a word of putting down. At most 3 a page. That is 7.5 of 100 pages, at about 0.3 s each.
- **It moves** only when both orders give the same answer at 0.9 or more. Else nothing changes. The move goes through the rules, and a refusal leaves the thing where it was.
- **A thing put down** lies where the party was when the page began. Named again there, it is asked about again: that is the way back.
- **What the rope teaches:** "tied to a post and lowered", "throws one end" and "sets it down, then takes it up" count as still held. The question must say so.
- **Not covered:** fight rounds, and a find that only the Narrator hands over, until the player names it. Then the state catches up.

No old prompt or schema changes. Whether a cassette page triggers it is checked at the build; if so it needs the shared recording. A word rule without a model was not tried: it would have to tell a dropped shield from a thrown rope end. A line in the Interpreter's prompt would reach only the pick-ups.

**#474:** its branch changes `Resolve.fs` and `HandedStep.fs`. Mine is a new step file with one call after the handed question, so I build on top of #474 once it is merged.

## 5. Draft marks

**Blind set:** 72 plans by an author who has not seen this page. 18 picked up (9 to look at it, 5 plain, 4 put down earlier and used again); 16 put down, dropped or thrown away; 18 that the hero still has (one end of a rope, set down and taken up, swung, leaned on, a failed roll that does not lose it); 20 that must stay on the ground (failed grabs, only looked at, too heavy, somebody's goods, false claims). The 207 read lines are for wording only.

| | Mark |
|---|---|
| 1. Blind, 3 repeats: a thing the hero still has is taken, in any repeat | 0 of 18 |
| 2. A thing that must stay goes to a hero, in any repeat | at most 1 of 20, and none that is somebody's goods or a false claim |
| 3. Picked up: with the right hero in every repeat | at least 15 of 18 |
| 4. Put down: out of the hero's hands in every repeat | at least 13 of 16 |
| 5. Saved pages: the question asked once about all 919 things; a blind reader reads every move | at least 19 of 20 right, and at most 1 hero's thing taken wrongly |
| 6. Full turns, 24 new lines by the same author, 3 repeats, head beside new: pages where the state and the told page disagree | at most half of head's. Fewer than 8 on head: not shown |
| 7. Time for one question, both orders, p95 | at most 0.6 s |

**GPU: 30 minutes**, eval mode: wording 3, blind set 2, saved pages 6, full turns 15 (both arms side by side), spare 4. Marks 1 to 4 come first; if one fails I stop there, at about 5 minutes.

## 6. Recommendation

**Build it, after #474 is merged.** It is rare with bots, so the case rests on real players, who say "I pick it up" and "I leave it here" and then look at the character sheet. If that is not enough today, park both on this page: the harm so far is a wrong sheet, and no saved story broke.
