# Fewer rules: what can go between the typed line and the stored page

31 Dec 2026. No model and no GPU. Three things are built: the drafted side quest is gone (section 1), the look of a
place is asked about once, and one rule says who may get a condition from the storyteller (section 7). The rest is a list for a decision.

## In short

1. **Built: 2,000 lines fewer** (660 in `src`, the rest tests). The drafted side quest could not happen any more.
2. **Built since (section 7): how a place looks is not asked again.** Half of the most asked question is about the place's look, which
   stays the same while the party stays. Three of four such calls repeat one already answered in the same story. This saves
   about 0.12 s a page in play.
3. **Seven small rules keep one sum of coin from moving twice.** They could be one rule. Together the seven
   acted three times: twice in 930 scenes, and once on 23,296 story pages, where most of their work is hidden (see Limits). All are for real faults that readers found, so they need a joint design, not a cut.
4. No rule between the line and the page is proved useless by the counts. Many never acted, but most of those are one to
   three days old, and the saved stories have few scenes of their kind.

## How it was counted

| What | Pages | What it can say |
|---|---|---|
| Saved counters (`Timings`, `Guards`) since 24 Dec | 22,054 story turns, 7,946 planted scenes | how often a question was asked or a rule acted **at the time**, with the rules of that day |
| Replay of whole stories with today's rules | 23,296 pages (2,761 of a fight) | how often a rule changes something **today** |
| Replay of planted scenes with the raw answers of the model | 930 pages (182 of a fight), 12 runs | the same, also for the rules that read the Resolver's own answer |

The replay ran each page once with every rule. Then, for each rule that had acted, it ran the page once more without that
one. So a rule that acts and changes nothing in the log, the words or the calls is a rule that another one covers. The
instrument was a throwaway copy with 126 probes, and is not in the repo.

**Limits.**

- A saved story mostly holds the model's answer **after** the rules of its day. A rule that cleans the answer then finds
  only what the rules of that day let through. So for those rules a count on stories is the least it can be, and a zero
  there says little. Only the 930 scenes have the raw answer. Such rules are marked "answer" in section 5.
- The replay gives the saved log back exactly on 831 of 930 scenes, and on 11,000 of 23,296 story pages. The others were
  played by older rules, or a closed question had no saved answer and counted as unsure.
- 139 saved pages in 14 runs hold events that only an unmerged branch knows. Their stories are left out.
- Many runs were made to show one fault. They make their own rule look busy.
- The seconds a page are from play mode: 104 pages of 25 Dec (two runs), the newest there are. The counts are from eval mode.

## 1. Never acted, and cannot: gone

**The drafted side quest** (#227, #272). A side quest once had its own cast and beats, and each page served either it or
the main story. On 23 Dec Ryan chose jobs that code rolls, and the five-part draft stopped (`DECISIONS.md`). The rules
stayed.

- **Proof:** only `SideQuests.drafted` made the event `SideQuestDrafted`, and only tests called it. So `World.Sides` was
  always empty and `World.Serving` always None. No file under `evals/runs/` or `stories/` holds any of the four events,
  and all 1,625 jobs saved there have a place.
- **What went:** the four events, `Sides`, `Serving`, `SideDraft`, `ofQuest`, `after`, `serves`, and the branch for a side
  quest in the story arc, the notebook, nights, the picture's names and ten other places. Also the pause of three pages
  after a job without a place: code gives every job a place.
- **What it protected from:** two stories pushing on one page. Jobs in play have their own rules for that (`JobVisit`,
  `JobOffer`), and those stay.
- **Two functions with no caller** went too: `QuestTerms.isCaughtLying` and `Objects.gearThrown`.

**Checked against the build before it.** The report of `mechanics replay` on the frozen sheet (169 turns) is the same to the
byte. So are the drift, the aim, the cast that is due, the parked secrets, the notebook and all note lines on 12,248 saved
story pages. The four test projects pass.

**Also out of reach of play, not removed.** These need a yes, because an eval or a plan uses them.

| What | Lines | Why it is still there |
|---|---|---|
| Set pieces (#254): `SetPieces.fs`, its prompts, its eval and tests | 865 | Left out of stories on 24 Dec, and ended on paper on 28 Dec (#459). Only the eval `setpieces` uses them |
| `Graph.believedBy`, `Graph.supposedOf`, `CastMade.isLaid`, `Schema.casesWithIds`, `Scribe.isStarted` | about 25 | Only tests call them |

## 2. A question whose answer is nearly always the same

Counts are single calls (each option order is one). "Changed" is pages or acts where the answer did something.

| Question | Calls | Answer | Changed | If it went |
|---|---|---|---|---|
| **Look of the place** (half of `settingcheck`) | 28,774 | the same as before at that place in all but 42 of 21,514 repeats | - | **Keep, but ask once for each place and look.** Saves three of four calls. No loss |
| Target and difficulty (`targets`) | 26,361 | not one word | difficulty changed 212 times, kept 568 | Keep. .28 s a page, before the first words. Studied since: `target-question.md` |
| Magic (`magiccheck`) | 18,885 | YES 98% | 161 of 21,187 acts refused | Keep. It stops acts that the world does not allow. Asking only when the words are not a plain act would save most of the .09 s a page, but that needs a word list, which we do not want |
| Things used (`objects`) | 8,733 pages | refused 157 | 1.8% of the pages asked | Keep. It stops things that nobody has |
| Said aloud (`spokencheck`) | 8,161 | NO 84% | - | Keep |
| New companion (`joincheck`) | 1,876 | NO 96% | rare, large | Keep. A wrong companion stays all story long |
| A foe near (`enemycheck`) | 1,160 | YES 95% | - | Look again when it has more pages |
| `actcheck`, `workcheck`, `hidescheck`, `askedforcheck`, `ownercheck`, `pricecheck` | 1,476, 1,198, 1,374, 2,136, 730 and fewer | 85 to 92% one way | - | Keep. One answer in ten is the other one |
| Who is in the picture (`castcheck`) | 40,288 | YES 57% | - | Keep. An open question |
| `questcheck`, `offercheck`, `fistcheck`, `gearcheck`, `sparecheck`, `refusalcheck`, `jobcheck`, `soldcheck` | 2 to 49 each | 96 to 100% one way | few | Too few to judge. They cost nothing worth saving: each is asked on less than 1 page in 400 |

The setting question costs 0.32 s a page in play mode, a little more than the target question (0.28 s) and more than
any other closed one. It is asked after the page's
words, so it holds back the stored page and the picture, never the first words.

**How to ask the look once.** The page already keeps the answer: `Setting` has `UnderSky` and `LookFits`, and from the two
follows what the look shows. If the last page with a `Setting` was at this place and the look has not changed, code can
read it there. That is about ten lines and no new state. Mark: the same `Setting` on a replay, but for the 42 in 21,514
where the model itself changed its mind.

## 3. Acted, and another rule does the same

"Alone" is how often the result differs without the rule. The first column counts story pages and scenes.

| Rule | Acted | Alone | Who covers it | Verdict |
|---|---|---|---|---|
| A move that Core refuses takes no march (`Resolve.attemptWith`, 8 lines) | 26 | 1 | The time told is mostly the same without the move | Keep. The one page is the fault it was made for (#587): hours pass for a road not taken |
| The second going of a walk (`settleMove`, 6 lines) | 40 | 0 in the log | Core refuses it as "already there" | Keep. Without it each such page pays a repair call (1.6 s) |
| A move to where the party is (`shapeMoves`, its first half) | 8 | 0 in the log | Core refuses it as "already there" | **Keep. This row was wrong**: it said that Core does nothing. Core refuses the move, and a refusal costs a repair (1.6 s), as for the row above |
| Prone in a round (`dropResolverProne`) | 41 | 22 | For a hero: `dropHeroConditions`, on the same page | Now one rule, section 7 |
| Names in an answer (`AnswerSlips.named`) | 610 | 81 | Core reads most of these names itself | Keep. Of 155 looked at again, 25 differ in the log and 24 in the calls, mostly a repair |
| A deal by the typed words (`TypedDeal.settle`, 594 lines) | 44, all in scenes | 26 | On 18 the model had written the same deal | Keep. The model is right in four of ten, not in all |

## 4. Two rules that could be one

Ranked by what goes. One is built. Each of the others changes a result somewhere, so each needs marks first.

| Rules | What they share | Lines | Risk |
|---|---|---|---|
| `CoinOnce.repeated`, `.payCharged`, `.strayReward`, `.toNobody`; `Pay.once`; `Care.once`; `HandIn.oneSum` | One sum is written twice, or on the wrong side. Each finds its own shape of it, at four different steps | about 330 | Middle. One ledger for each page (who pays, who gets, for what) could say it once. A wrong one eats a real payment, the worse fault. First gather the scenes that each was made from |
| `dropHeroConditions` and `dropResolverProne`. **Built**, section 7 | The storyteller may not give a condition that code plays | about 35 | Low. One rule "who may get a condition from the answer", with the round as a case |
| `withBlow`, `againstSelf`, `partyOnly`, `refuseUnknown`, `refuseAbsent`, `rightTarget` in two lists | The chain for a fight and the one for any other page name the same guards, in two orders | about 15 | Low, but the order can matter. Small gain |
| `Bands.told` before the page and after it | The same words, asked twice, the second only when the first has none | about 5 | Low. Small gain |

## 5. Never acted in the replay

48 of the 126 probes never fired, and five guards that the counters watch. This proves nothing by itself: the last column
says when it would matter. "Answer" means that the rule reads the storyteller's answer, so stories hide most of what it does (see Limits).

| Rule | Reads | What it protects from |
|---|---|---|
| `RightTarget` (216 lines, 31 Dec) | words | a blow or spell at another than the one the player named |
| `Bands.standIn` | words | a blow at a member of a band who has fallen already |
| `NotHere.unheard` | words | a roll won over somebody who has left |
| `withBlow`, `falseRefusal`, `lostTying` | words | a feature used with no blow; "you cannot" for a spell that the rules allow; a rope that the plan forgot |
| `Jumps.refuseBeyond` (0 of 19,381 story turns, 2 scenes) | words | a leap that nobody can make. Old and rare. It is the first to look at if a guard must go |
| `Escorted.waiting`, `.calledToFight`; `Road.calledBack`, `.measured`, `.sleepBeside`; `PartyMove.withoutWalksRolls`, the stay on a road | words | companions who wait or do not come, untold; a road with no length; a roll for a plain walk |
| `Combat.atCalmed`, `.atGathered`; `Spare.withTyped`; `Arms.keepFoes` | words; the last answer | a blow refused at a creature that code itself calmed; a spell that misses those who have just come; a foe killed whom the player spared; a foe disarmed by words |
| `CoinOnce.repeated`, `.payCharged`, `.strayReward`, `.toCompanion`; `Pay.once`; `Care.once`; `CountAsGold`; `Sales.toHeroes` | answer | coin that moves twice, goes to nobody or is only a count of things |
| `QuestTerms.paidOnce`, `.unended`; `JobEnd`, `JobWords.ended`, `JobClosed`, `JobVisit.stay` | answer; few scenes have a job | a reward paid twice; a job closed by a repair or a word, or left open when it is done |
| `dropUncast`, `fallDamage`, `tiedXp`, `Xp.overdue`, `Night.follow`, `OneOfMany` | answer | a spell's effect without its slot; a fall that hurts twice; lost XP; somebody of the night left behind; a pile that moves whole |
| `ShutWays.opened`, `.leftOut`; `Sought.leftOut`; `JobVisit.unmet`, `.leftOut`; `Prisoners.goneTold`; `Rest.sitsUp`; a ransom taken back | words | a way that stays shut for ever; a page that keeps from the player what code did |

**What to do with them.** Nothing now. The counters stay in each page's `Timings`. After Ryan has played for some weeks,
run the same count on those stories: a rule older than a month with no act, whose fault is a small one, can go.

## 6. The order I would take

| Step | What goes | Risk |
|---|---|---|
| 1. Ask the look once for each place. **Built** | about 0.12 s a page, 1.2 calls a page | none seen |
| 2. Set pieces out. Waits for Ryan | 865 lines and one eval command | none for play; its frozen sets stay in git's history |
| 3. One rule for conditions. **Built**. `shapeMoves` stays whole | about none | low, a replay shows it |
| 4. One ledger for coin. Designed: `coin-ledger.md` | about 120 of 330 lines | middle: a design with marks, and a run on the GPU |

Not looked at: the questions of the plot step, which run behind the page.

About twenty old spikes read `Sides`, `Serving`, `StoryArc.waits` or a job's list by its page, and no longer build. They are
history: mend one before it runs again.

## 7. Built after this list

**A look is asked about once in a story** (`SideQuestions.lookBefore`). An earlier page at a place with the same look has the answer already: its `Setting` says
whether the look agreed with the open sky. No new state, and older stories gain at once.

*When it is asked again:* only when the words of the look change, for the question reads nothing else.

| What happens | Asked again? | Why |
|---|---|---|
| Night, another season, other weather | No | The question is about walls and sky. The hour and the weather are added to the picture from the clock and the world |
| The plot step writes the place a new look | Yes, once | The words are others |
| The place burns down | No | Core gives the place a tag ("burned") and keeps its look. The picture was drawn from the old look before this change, and is so still. That is a fault of its own, not mended here. A rule that writes a new look would have the question asked again by itself |
| No earlier page had a sure answer | Yes | There is nothing to keep |

**Checked** on 9,477 saved pages of 1,080 stories, by the code itself with the saved answers: asked on 1,856 pages, kept on 7,621 (80%), and every page gets the `Setting` that it had.
The check read the true world, where play reads the world as the players see it; the look's words are the same in both, and other words would only ask again.
Reading the earlier pages takes 70 ms at the most, for the longest story. The seconds saved are reckoned from the calls, not measured. It is 19 lines **more** code.

**One rule for conditions** (`Combat.dropConditions`, in place of `dropHeroConditions` and `dropResolverProne`): the storyteller gives no condition to a hero, and in a round no Prone to
one who lost no contest, and none to a foe on whom an act won an edge. The counters stay as they were.

It is 1 line less in `src`, so the gain is one place to read, not size.
**Checked:** `mechanics replay` on 8 runs of planted scenes gives the same report to the byte, counters and refusals too. The rule for a round had acted 29 times on them. 4 more runs are of other
sheets and were not replayed. The builds compared are from before the last merge of `joined/mechanics`; the four suites ran after it.

**One order changed.** What a round drops now goes after the questions about the answer, not before them. A rule that asks for "nothing else in the answer" could so read a page of a
fight in another way. No replayed page shows it.
