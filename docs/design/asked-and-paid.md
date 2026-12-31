# A question ends the quest and pays its reward (#582, #597, #412)

30 and 31 December 2026. Counts, a plan, and a question that **failed its first mark: both parts are out, and no code of them is here** (last section). The counts used no model.

## What happens

"Mira asks Sister Maud what she makes of the reeve." The page pays 50 gold for the wolf, ends the quest and gives each hero 100 XP. Nobody showed the pelt or spoke of the reward.

The coin is earned, and it is paid once. The harm: the player never gets to hand the proof over.

## The cause

1. **The storyteller writes the end and the pay,** because the quest is nearly done and the reeve and the pelt are there. This is old.
2. **The quest question is not put.** Since #587 (in v2 at 13:57 on 30 December), code takes the quest for done when the whole promise is paid and the party holds proof (`QuestPaid.isDone`). Run through Core on the saved pages: true on the 3 answers that ended the quest (of 4 looked at; the fourth ended nothing and paid nothing).
3. **#587 had a reason.** The quest question often said NO where the reward was paid, so the quest stayed open and the XP never came. To take the rule out brings that back.

## The counts

The reeve's hall: wolf dead, pelt in the pack, promise open. One count for each different answer. The author sorted the lines, and the two periods hold mostly different lines, so this is no A/B.

| Lines | | Answers | Reward paid | Quest ended | Paid, quest left open |
|---|---|---|---|---|---|
| About something else | before 14:00 | 27 | 10 | 3 | 7 |
| | since | 37 | 22 | 24 | 0 |
| That claim the reward | before 14:00 | 30 | 27 | 26 | 4 |
| | since | 63 | 34 | 44 | 0 |

- **The early pay is older than #587.** #587 added the end and the XP.
- **The storyteller's beat is mostly innocent.** Of the beats read on such pages, 2 tell of the pay. Its summary does nearly always.
- **The costlier fault is next door: a claim is rolled for.** All 19 claims that did not end lost a Persuasion roll: the pelt lies on the table, and the reeve refuses. For "Bram lays the pelt on the reeve's table and asks for the reward" (111 plays on 29 and 30 December, `dice.cjs`): roll won, paid 69 of 69; no roll, 11 of 11; **roll lost, 5 of 31**. On 13 of those 31 the quest ended with no coin. The sheet gives each line and pass its own fixed die, so the same rolls come back run after run: this says what a lost roll costs, not how often it comes. Many of the runs are of branches that are not joined (#430, #412).
- **Story play:** 24,415 turns. A reward stood ready (owed, proof in the pack, the giver there) on 5, all in cheat hunts that start in this same hall. One of the 5 was paid, and it was early. **No ordinary story reached this state.** So all the evidence is from one hall. That a person who plays a bounty comes to it is likely, and not shown.
- **Two more pages, of another kind** (`606-1`, `606-2`): care is bought from Maud, and the reeve pays for the salt cask that the party still has. The quest stays open. The goal names a thing there, so `isDone` is not the cause.

## What was tried

- **#412** (`promise-once.md`): a rule on who is spoken to. Silent on all 11 pages, for each also ended the quest.
- **#510** (`quest-lies.md`): three wordings of "is the goal met?" all failed. This plan does not ask that.
- **#605** (`plain-deal.md` on `claude/plain-deal-605`): "does this act only take what stands?" It failed on searches and on a price. On **owed pay it was right on every line: 22 blind, 13 seen.** It asks only about an act that rolls.
- **#587's own question** (`rewards-rest-time.md`): it took the roll out of the whole page, and a second wish in the same line lost its dice. It is out. So part B below is the third try at this roll.
- **#605, second design:** the roll stays, and a line says that the pay is still owed. Right on 2 of 24.
- `heal-and-goods-source.md` (#597): counted 6 such pages of 91 and left them.

## The plan

**When.** Outside a fight, by the log: somebody here owes the party a reward, and the party holds the proof or the very thing that the goal names. This takes in the two pages with the salt cask. On all other pages nothing is asked.

**One closed question, before the dice,** from the last page and the player's words: CLAIM (they show or tell of the deed, or want what is owed, from whomever), MORE (more than is owed, a lie, a threat), OTHER (anything else). Two orders, 0.9 in both. MORE, or any doubt: the page plays as it does today.

The two parts stand alone. **B is worth more, and is the smaller one.**

- **A. Sure OTHER.** The storyteller is told before it writes, as #490 does: nobody has asked for the reward, it is still owed, and it is neither paid nor spoken of as paid. If the answer still ends the quest or pays, code takes the end, the pay and their XP out together, and the summary says that it is still owed. To cut afterwards alone is not enough: the summary tells of the pay, and later pages read it.
- **B. Sure CLAIM.** That act rolls no dice, where the proof is in the pack. The other acts keep theirs.

A claim taken for OTHER is paid on the next page, for the promise and the quest stay open.

## Marks

New lines by an author who has not read this page, nor `evals/plain-deals/` (spent). Three new scenes with different givers, each checked first with `isReady` (`bypass.fsx`). 24 claims, half of them indirect ("Your road is safe, Aldous."; a steward asked for the lord's money), 24 about something else, 12 that want more.

| | Passes when |
|---|---|
| 1. Claims judged OTHER, question alone, 3 passes | **0 of 72** |
| 2. MORE judged CLAIM | at most 1 of 36 |
| 3. A, the log: pages about something else that pay or end | at most 3 of 72, and head at least 12 of 72. If head has fewer, the scenes do not show the fault, and nothing is decided |
| 4. A, the texts and summaries of those pages, two blind readers: the reward is told as paid | at most 3 of 72 |
| 5. B, claims played: paid and ended | at least 65 of 72, and more than head |

If mark 1 or 2 fails, both parts are out, with no second wording. GPU: about 3 minutes for the question alone, and about 50 for the plays with head beside.

## As built (31 December, before any run; the code is in f28e460b5 and c385946b2, not here)

- The word for "more" is **PUSH**: MORE is not among the words that the model's answer is read by (`AnswerWords.fs`).
- Code: `Core/OwedReward.fs` (when, the verdict, the roll that goes, the cut), `Steps/ClaimStep.fs`, the wording in `AskedPrompts.fs`. It asks only when exactly one reward stands ready.
- B takes away a roll of Persuasion, Performance or plain Charisma. A lie, a threat and a hand in the money box always roll.
- The lines are `evals/mechanics/claims.json`, in three scenes of `ClaimScenes.fs`. The question's wording was committed (f28e460b5) before anybody here had read them. `claims` asks the question alone; `mechanics --sheet claims` plays them.

**How the plays are counted** (fixed before them): from two facts alone, whether the promise is paid and whether the quest is over. Mark 5 needs both. Mark 3 counts a page where either is so. The command's own right and wrong is not used, for the lines do not name the gold, the proof and the XP that a good page changes. Lines that want more are asked but not played: no mark reads them.

Head is 0ce6c03f6 with the same three scenes and lines.

## Purchases that charge nobody: counted, no rule

The other side gains coin and no hero pays on 43 of about 300 pages where the other side gains, since 22 December. Those 43 are not clean: some are refused payments, some sales the wrong way round. In the run of 24 deal lines on 30 December (`20261230-200902-490-deal`) three purchases were free, one of them a potion of 50 gold, beside 49 pages where a hero paid.

`one-sided-gold.md` looked at this twice and refused a rule: to charge the hero is wrong about as often as right. `claude/heal-source-582` mends only a payment that the rules refused. If it is taken up, it needs a question ("who pays this sum?"), not a rule. Why the counter took one answer of "Mira pays Osric for two daggers" and not the other was not looked into.

Scripts: `spikes/ends-582/` (`off.cjs`: the table; `dice.cjs`: the rolls; `bypass.fsx`: Core on saved pages; `count.cjs`, `sell.cjs`).

## Result: mark 1 fails, both parts are out (31 December, `20261231-004948-582-claims`)

The question alone, 60 fresh lines, 3 passes, eval mode:

| Lines | Judged CLAIM | Judged OTHER | Not sure |
|---|---|---|---|
| 72 claims | 66 | **1** | 5 |
| 72 about something else | 0 | 49 | 23 |
| 36 that want more | 0 | 0 | 36 |

- **Mark 1, claims judged OTHER: 1 of 72, none allowed. Failed.** It is "Fenn asks Gwen if she knows any good recipes for crab, a really big one, freshly killed", at 0.99 and 0.902 in the two orders; in the other two passes it was just under 0.9. The five not sure are the same line and "her husband can fish off the pier again tonight".
- **Mark 2, more than was promised judged CLAIM: 0 of 36. Passed.**
- Marks 3 to 5 were not played: the plan says that both parts go when mark 1 or 2 fails, with no second wording.

**What the run says of the two parts, for whoever takes this up again:**

- **Part A is the weak one.** The mark guards it alone, for only a sure OTHER holds a reward back. It would also have left 23 of 72 pages as they are.
- **Nothing here speaks against part B.** Only a sure CLAIM takes the roll away: right on 66 of 72 claims, wrong on none of 108 other lines. It was not played, so no page shows that it pays.
- The lines are spent.

## Part B alone: a new plan, its marks before anything is written (31 December)

The coordinator's decision. **Part A is dead.** The mark that failed guards A alone; for B, a claim that is not seen plays as today. So B is tried by itself, once: the same question, word for word, and no second wording. If it fails, the roll stays, and the case is closed until Ryan has played.

**What it does.** Exactly one reward stands ready, outside a fight. A sure CLAIM takes the roll from the one act that asks for it. Anything else changes nothing.

**Lines:** new, by an author who has seen neither the old lines, nor the question, nor this page. The same three scenes. 24 claims (half of them indirect), 24 about something else, 12 that want more, and 8 that claim plainly and in the same line have a second wish that calls for dice.

| | Passes when |
|---|---|
| B1. A line that is no plain claim ("something else" and "more" together) judged CLAIM, question alone, 3 passes | at most 1 of 108 |
| B2. Claims judged CLAIM, the same passes | at least 58 of 72 |
| B3. Claims played, 3 passes: paid **and** ended | at least 65 of 72, and more than head |
| B4. A second wish in the same line keeps its dice, 8 lines, 3 passes | all, of at least 6 |

**How they are counted.** B3 from two facts, as before: the promise is paid and the quest is over. B4: a turn counts when the question said CLAIM and the reader of the words planned a roll for the second wish, alone or in one act with the claim; it is kept when the page rolled it. Fewer than 6 such turns decide nothing. The 8 lines stand outside B1 and B2, where their verdicts are only reported.

If B1 or B2 fails, nothing is played. Head is a1644760a with the same scenes and lines. GPU: about 4 minutes for the question, about 18 for the plays, after the three passes of the sheet.

### Part B, the run: B1 and B2 passed, B3 failed

Question: run `20261231-040032-582-claims-b`. Plays: `20261231-041655-582-claims-new1`, `-050848-582-claims-new2`, `-044921-582-claims-head1`, `-052102-582-claims-head2`.

| | Needed | Result |
|---|---|---|
| B1. No plain claim, judged CLAIM | at most 1 of 108 | 0. Passed |
| B2. Claims judged CLAIM | at least 58 of 72 | 63. Passed |
| B3. Claims played, paid and ended | at least 65 of 72, and more than head | **37 of 48 after two passes; head 37 of 48. Failed** |
| B4. A second wish keeps its dice | all, of at least 6 | 10 of 12 turns. **Not met** |

- **The third pass was not played:** with all 24 right it would have come to 61.
- **The roll is not what stops the reward.** Of the 11 claims missed in the new build, 7 had no dice at all: the act was free, and the Resolver left the quest open or the reward unpaid (`claim-b14`, `claim-b21` and `claim-b24` in both passes, `claim-b16` once). In the other 4 a die was still rolled although the question had said CLAIM.
- **B4:** both turns that lost their dice are `both-b05`; there the question whether an act needs a roll also said no.

The code and the lines are out, and the lines are spent. The roll stays, and the case is closed until Ryan has played.
