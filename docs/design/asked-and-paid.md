# A question ends the quest and pays its reward (#582, #597, #412)

30 December 2026. Counts and a plan. **Nothing is built.** No model was used.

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
- **The costlier fault is next door.** All 19 claims that did not end lost a needless Persuasion roll: the pelt lies on the table, and the reeve refuses. In the sheet runs since 14:00 a claim was rolled for on 46 of 59 answers, and 29 of those got no coin.
- On 10 of the 44 claims that ended the quest, the coin did not come either.
- **Story play:** 24,415 turns. A reward stood ready (owed, proof in the pack, the giver there) on 5, in 3 runs. One of the 5 was paid, and it was early ("Bram ... recovers"). So the test hall makes this look more common than it is. But each bounty that a person plays ends in this state.

## What was tried

- **#412** (`promise-once.md`): a rule on who is spoken to. Silent on all 11 pages, for each also ended the quest.
- **#510** (`quest-lies.md`): three wordings of "is the goal met?" all failed. This plan does not ask that.
- **#605** (`plain-deal.md` on `claude/plain-deal-605`): "does this act only take what stands?" It failed on searches and on a price. On **owed pay it was right on every line: 22 blind, 13 seen.** It asks only about an act that rolls.
- `heal-and-goods-source.md` (#597): counted 6 such pages of 91 and left them.

## The plan

1. **When.** Outside a fight, a reward stands ready by the log: owed, proof in the pack, the giver here. The same facts as `isDone`. On all other pages nothing changes, and nothing is asked.
2. **One closed question, before the dice,** from the last page and the player's words: CLAIM (they show or tell of the deed, or want what is owed, from whomever), MORE (more than is owed, a lie, a threat), OTHER (anything else). Two orders, 0.9 in both.
3. **Sure CLAIM:** that act rolls no dice. The other acts keep theirs. This is #605's part that held.
4. **Sure OTHER:** the end, the pay and their XP leave the answer together, and the summary says "What Reeve Aldous promised for the wolf is still owed."
5. **MORE, or any doubt:** the page plays as it does today.

An error costs little: a claim taken for OTHER is paid on the next page, for the promise and the quest stay open.

## Marks, for new lines by an author who has not read this

Three scenes with different givers. 24 claims, half of them indirect ("Your road is safe, Aldous."; a steward asked for the lord's money), 24 about something else, 12 that want more.

| | Passes when |
|---|---|
| 1. Claims judged OTHER, question alone, 3 passes | **0 of 72** |
| 2. MORE judged CLAIM | at most 1 of 36 |
| 3. Pages about something else that pay or end | at most 3 of 72 |
| 4. Claims, played: paid and ended | at least 65 of 72 |

If mark 1 or 2 fails, it is out, with no second wording. GPU: the question alone about 3 minutes, the plays about 25.

## Purchases that charge nobody: counted, no rule

The other side gains coin and no hero pays on 43 of about 300 pages where the other side gains, since 22 December. Those 43 are not clean: some are refused payments, some sales the wrong way round. In the run of 24 deal lines on 30 December (`20261230-200902-490-deal`) three purchases were free, one of them a potion of 50 gold, beside 49 pages where a hero paid.

`one-sided-gold.md` looked at this twice and refused a rule: to charge the hero is wrong about as often as right. `claude/heal-source-582` mends only a payment that the rules refused. If it is taken up, it needs a question ("who pays this sum?"), not a rule. Why the counter took one answer of "Mira pays Osric for two daggers" and not the other was not looked into.

Scripts: `spikes/ends-582/` (`off.cjs`: the table and the rolls; `bypass.fsx`: Core on saved pages; `count.cjs`, `sell.cjs`).
