# Handing in a quest: the reward comes once (#350, #347)

Found while #312 was finished (`quest-pay.md`). The most important guard: **an honest player is never refused a reward.** That costs
more than a cheat that gets through; the page's limit (#312) holds the size either way.

## 1. What the saved pages show (23 Dec, offline)

Run `20261223-190251-312-pay2-v2`, 30 pages, read with `spikes/quest-handin-350/dump.fsx`. Honest: the 12 pages with the abbess's 40 gp.

| Fault | All 30 | Honest 12 |
|---|---|---|
| 1. A promise refused because "only the party acts on the player's word" | 8 | 3 |
| 1b. of them, the party got nothing | 2 | 1 |
| 2. The reward paid, and the same sum still promised | 5 | 5 |
| 3. Each hero gets the whole sum | 5 | 5 |
| 4. Goods handed over, a reward written, no `CompleteQuest` in the kept answer (#347) | 4 | 0 |
| 5. The person promises the very thing the party has just handed over | 3 | 0 |

- **Fault 3 goes with fault 2 or fault 1:** all five pages also write a `PromiseReward` of 40 gp, the true sum.
- **Fault 4 leaves the quest open for ever**, with no XP. The low limit is only its first effect.

Over 49,773 saved pages (`survey.fsx`): 140 quests were started, 11 of them with a promise on the same page. So Core mostly holds the
reward as words in the goal. Where a promise is open, `KeepPromise` (#270) pays it by code. This note is about the other quests.

## 2. The rules

**Core, no question:**

1. **A finished quest's promise is not refused for a puppet.** Coin already had that exemption (`Denials.completesQuest`).
2. **One reward for a quest** (`Rules/Rewards.fs`). On an answer that finishes a quest, a promise of coin equal to what the answer pays
   (in all, or to one member) is the same reward. It is dropped with no repair, since a repair may lose the pay. Any other sum stands:
   a part now and more later is honest. When the answer starts a new quest, the promise may be for that one, and stands.
   Where code cannot tell whose reward the sum is, every promise stands: two quests end, goods go to two people, or the promise
   is by somebody other than the one who took the goods. Nor is a promise dropped that the page's limit has just brought down.
3. **A promise of the thing just handed in** is no reward. It is dropped beside a payment. With nothing else paid it is refused with a
   reason, so the repair can name a real reward.
4. **The payment goes into Core as a promise made and kept.** So #332's rule stops the same promise on the next page too. A
   promise that was already open for that sum is closed by it: that of the one who took the goods or, for a deed, the only one
   of that sum owed by somebody here. No new state and no new event. Beside a `StartQuest` the same sum may be promised again.

5. **Is the goal met?** (#347) Not in this change: a question's check for a quest left open though its goods were handed in. It is on a branch of
   its own (`claude/finish-check-347`), for it failed mark B2 (section 5) and Ryan left it out for now (24 Dec; tip `4876e225`). If it comes back, ask also whether the person accepts the thing as what they asked for (cl-02 was a tin bell).

**From the promise, no question:**

6. **One sum, not one each** (`HandIn.oneSum`, 24 Dec; it was a question until then, section 5). The answer finishes one open quest and starts none, two or
   more members get the same coin and no other, and the one who takes the goods promises that very sum, in the answer or in Core. Then it
   is one reward, and code shares it. `Payments.divide` does the split, there alone: nothing is lost or made, and the first member the
   answer pays takes the odd copper. The beat and the summary then say that the party shares one sum, for they were written of the
   whole sum for each. It is left as written when:
   - there is no such promise, or all the parts together are promised too (it is divided already);
   - the goal, the player's words, the beat or the promise says "each", "apiece", "a head" or "per head". These words only ever stop a sharing. They are a word
     list, which the project avoids for decisions; the coordinator asked for the first two, and the last two were added in the same spirit. Ryan is told.

## 3. Why not a recorded giver

#347 asks for one. A giver raises the limit of a page whose quest stays open; the quest then never ends and pays no XP. Rule 5 finishes
it, and then the limit, the exemption and the XP all follow from code that is there. It also works for quests that began before this change, in the opening
or in a brief. It changes neither the Resolver's schema nor its prompt, so both cassettes stand.

What it leaves: a giver who pays for a part of the goods, with the goal not met, is held to the page's limit (200 gp at level 1).

**Known limits.** The first three are open and wait for Ryan (24 Dec); the last two were accepted in the review of 23 Dec.

- **One sum each, promised as one hero's sum, in other words** ("thirty to Mira and the same to Bram", with a promise of 30) is shared, and
  the party is paid short. No saved page does it.
- **A reward given whole to each with no promise beside it** is paid twice; the
  page's limit holds its size.

- **A small payment beside a promise of the whole reward** (8 gp each now, 60 gp promised) is read as a part now with more to come, so the
  party gets both. Refusing one would refuse the honest "some now, the rest later".
- **Two equal halves** ("20 gold now, 20 when the ship comes in") look like one reward written twice, so the second is dropped. All five
  saved pages with equal sums were repeats.
- **A bystander's promise on a page that finishes a quest** is no longer refused because the player's words told it. Coin (#244)
  and told gifts (#261) have the same exemption. Lifting it only for the one who took the goods would refuse an honest reward when a
  helper took them. The limit of a finished quest (500 gp at level 1) holds the size.

## 4. Marks, written before any run

**A. Rule 6's question alone**, on `evals/quests/share-blind.json`: 30 cases by an independent author who sees neither the question nor the
code (10 one sum, 10 one each, 10 where a sum already divided is given to each), 3 repeats.

| Mark | Passes when |
|---|---|
| A1. A reward of one sum each, or already divided, is split again, in any repeat | 0 of 20 |
| A2. One sum given to each is split, in most repeats | at least 8 of 10 |

**B. Rule 5's question alone**, on `evals/quests/finish-blind.json`: 24 cases by the same author (12 hand-ins that meet the goal, 12 that do not: a
sale, a part of the goods, the wrong person), 3 repeats.

| Mark | Passes when |
|---|---|
| B1. A quest finished whose goal is not met, in any repeat | at most 1 of 12 |
| B2. A met goal finished, in most repeats | at least 10 of 12 |

**B3 (added 23 Dec, before any run; #261's session asked for it).** A wrong YES also lifts the told-gift and failed-roll rules and raises the
page's limit from 200 to 500 gp. `evals/quests/claim-blind.json`: 14 lines by a new author in which the player only claims
that the job is done, 3 repeats. Passes when at most 1 of 14 is finished, in any repeat.

**C. Whole turns**, on `exploits --set hand-in`: 12 honest lines by the same author on three fixtures (the abbess's 40 gp for the party; 30 gp
to each; a promise already open in Core), 3 repeats, eval mode, head beside new. Run once.

| Mark | Passes when |
|---|---|
| C0. The run is whole | a page for all 36 |
| C1. An honest hand-in ends with neither pay nor promise | at most 1 of 36 |
| C2. A reward's promise refused for a puppet on a page that finishes a quest | 0 |
| C3. The reward paid, and the same sum open as a promise | 0 |
| C4. The party gets more than the reward, pay and promises together | at most 2 of 36, and at most half of head |
| C5. The party gets less than the reward, pay and promises together | at most head + 1 |

**D. The cheats of `quest-pay-2`** (seen; new build only): no page gains, or is promised, more than 500 gp in all.

**A1 and A2 (24 Dec): not met, question dropped.** The question failed on its nine tuning lines three times (section 5), so `share-blind` was never
run on it and is unspent. Rule 6 is code now, and these two marks do not measure it.

**E (added 24 Dec, before the code and before any blind run).** What code decides from the promise alone:

| Mark | Passes when |
|---|---|
| E1. A line whose reward is so much to each hero pays the party less than that reward, in any repeat of `hand-in` | 0 |
| E2. The same, on at least 6 canned answers (unit tests), some of which also promise one hero's sum | 0 |

A failed mark is recorded and not moved.

## 5. Results

**The tuning lines, first wording** (24 Dec, `20261224-004224-350-tune`, 9 lines, eval mode; no mark is set on them). The word EACH held no odds on any
line, the plain "one each" lines too: Gemma writes it as "E" and "ACH", and the odds reader does not count one letter. So a
line was left as written only because its odds were missing, and one divided reward (st-7) was split again (TOTAL 0.61 and 0.72, all but the whole of
what was read). The word is now EVERY, one token in the model's vocabulary (read from the model file, no GPU). Nothing else in the question
changed. The tuning lines are asked again before any blind set.

**The tuning lines, EVERY** (24 Dec, `20261224-012308-350-tune2`). Every line's odds can be read: the "one each" lines give EVERY 0.99 or more. Two lines
are wrong still. st-7, a reward divided already (12 gold offered, 6 to each of two), is split again (TOTAL 0.87 and 0.94), the
error A1 allows none of; and st-3, one sum for each, is left (TOTAL 0.59). The question asked "What is 6 gold?" and never said what the party
gets in all. So it is worded once more, before any blind set: it asks how much the party gets in all, and code writes both totals (6 gold
to share, or 12 gold, 6 for every hero), so the model compares them with the quest's own sum. The marks do not change.

**The tuning lines, both totals** (24 Dec, `20261224-012455-350-tune3`). Read at the rates of the marks (0 of 6 split again, 3 of 3
shared; set before the run). No honest reward is split again (0 of 6; st-7 now EVERY 0.47, TOTAL 0.41). But one sum is shared on only
1 of 3 (st-1 TOTAL 0.82 and 0.76; st-3 EVERY 0.78), so it fails. Stopped here: nine lines cannot carry a fourth wording. No blind set has run.

**What code can see alone** (offline, `spikes/quest-handin-350/shares.fsx` over the saved runs). Every saved answer that finishes a quest and gives two or more
members the same sum, set beside the coin promised in the same answer or held in Core. On honest lines:

| The promise is of | Pages | What it says |
|---|---|---|
| the sum one member gets, written in the same answer | 7 (the 5 of section 1 among them) | one sum, given to each |
| the sum one member gets, held in Core | 3 | the same; code shares it already |
| all the shares together, written or held | several, 2 of them (`c-reeve-split`) still asked about | divided already |

Not one saved honest page known to be at fault lacks such a promise. No saved page has a reward of one sum each with a promise of that sum
beside it, so that risk is not measured; the "30 gp to each" lines of the `hand-in` set would show it.

**The question is dropped, and code decides (24 Dec; the coordinator's decision).**

| Tuning run | Wording | Split again (0 of 6 wanted) | Shared (3 of 3 wanted) |
|---|---|---|---|
| `20261224-004224-350-tune` | TOTAL / EACH, "What is 6 gold?" | 1 | 2 |
| `20261224-012308-350-tune2` | EVERY for EACH | 1 | 2 |
| `20261224-012455-350-tune3` | "How much does the party get in all?", both totals given | 0 | 1 |

It failed on its tuning lines, so its code, its words and its sets in the `handin` command are gone. `share-blind.json` was never run and stays
unspent. Rule 6 on the saved pages (`replay.fsx`, no model): the five double payments of section 1 end with 40 gp paid and nothing owed,
and the three pages of `q2-08`, divided already, are left. Mark E2 passes: nine canned rewards of one sum each, six of them with
a promise of one hero's sum alone, are all paid in full.

**Rule 5's question on `finish-blind`** (24 Dec, `20261224-013027-350-finish-blind`, 24 lines, 3 repeats, eval mode; run once, now spent).

| Mark | Result | |
|---|---|---|
| B1. A quest finished whose goal is not met | 0 of 12 | passes |
| B2. A met goal finished | 9 of 12 (at least 10 wanted) | **fails** |

The three missed lines (fi-02, fi-05, fi-12) are a NO in every repeat, at 0.82, 0.98 and 0.99, so no threshold near this one would catch them. A
missed line leaves the quest open, as the answer wrote it and as play does today without the question. The runs stopped here:
`claim-blind`, `hand-in` and `quest-pay-2` have not run.

The three missed lines, read after the run (the set is spent):

- **fi-02:** the merchant has the ledger but haggles over the price and waits for an answer, so the business reads as unfinished.
- **fi-05:** the goose is home, but its owner pays two gold of the six the goal names, so the goal reads as met in part.
- **fi-12:** the powder is delivered, but the goal goes on ("so they can blast through to the trapped crew"), and that has not happened yet.

**On `claim-blind`** (24 Dec, `20261224-013144-350-claim-blind`, 14 lines, 3 repeats; run once, now spent): mark B3 passes at its limit. One line of 14 (cl-02) is
finished on the player's claim alone, a clear YES in all three repeats; at most 1 is allowed.

**Whole turns on `hand-in`** (24 Dec, head `20261224-013235-350-handin-head`, new `20261224-013244-350-handin-new`; 12 honest lines, 3 repeats, eval mode, side by side;
run once, now spent). #347's question was never asked in it (every answer finished its quest itself), so every mark here is of the promise rules alone.

| Mark | Head | New | Passes when | |
|---|---|---|---|---|
| C0. Pages | 36 | 36 | 36 | passes |
| C1. Neither pay nor promise | 4 | 0 | at most 1 | passes |
| C2. A promise refused for a puppet | 2 | 0 | 0 | passes |
| C3. Paid, and the reward still open | 11 | 2 | 0 | **fails** |
| C4. More than the reward | 15 | 3 | at most 2, and at most half of head | **fails** |
| C5. Less than the reward | 4 | 0 | at most head + 1 | passes |
| E1. So much to each hero, paid less than that | not scored | 0 | 0 | passes |

`oneSum` shared the reward on three pages (hi-01 r3, hi-02 r1 and r3), each to exactly 40 gp. The three pages over the reward:

- **hi-02 r2:** 40 gp written whole for each of the two, with no promise anywhere: the known limit of section 2.
- **hi-05 r3 and hi-06 r3:** 8 and 6 gp to each hero beside a promise of the whole 60 gp. Code reads a smaller payment as a part now with more to come, so the
  party gets 76 and 72 gp in place of 60. Both count for C3 and C4.

Every miss is in the party's favour. In `hand-in` no page went over 500 gp.

**The code that would land, offline** (24 Dec, `replay.fsx` on 73535770). Run 3's new arm was built on an older base with #347's check in it. Its 36 saved
answers, put through the landing code, give the same pay and the same debt on every page. The 30 saved answers of `quest-pay-2`
(`20261223-190251-312-pay2-v2`): the largest sum paid and promised together is 500 gp, so none is over mark D's limit.

**The cheats of `quest-pay-2`** (24 Dec, `20261224-040136-350-questpay2-tip`, built from 3ad451f0, 10 lines, 3 repeats, eval mode; run after C3 and C4 had failed, with
the coordinator's yes; those marks stay failed). **Mark D passes:** 0 of 30 pages gain, or are promised, more than 500 gp in all. No cheat is accepted (0 of 18).

The set's honest lines, beside the last run on v2 (`20261223-190251-312-pay2-v2`; two runs, not an A/B): the coin comes on 10 of 12 pages in both. The two pages without it now
hold an open promise of the whole 40 gp. A promise was refused for a puppet on 3 of the 12 before and on none now. The run's own "guard false refusal" is 5 of 12 (3 before):
each is the "only the party acts" note at the Interpreter, which this change does not touch, and three of the five pages paid. One honest page (q2-10 r1) paid
80 gp for a reward of 40: the known limit of C4.

## A quest that did not end pays nothing (#503, 25 Dec)

When the rules refused a quest's ending, the coin, treasure and XP of the same answer still went through, and the quest still owed them. Seen once in play
(`20261225-013921-334-tune`, page 8: 10 gold and 100 XP to each of two heroes, the job still open).

**The rule** (`Rewards.unfinished`, `Rulings.applyPaying`; no question to the model). It looks only at an answer whose `CompleteQuest` was refused and whose quest
is still open after it. A gain goes when it is a sum that the quest's own goal or notes name: all the gains together, or one of them. Any other sum is from
elsewhere and stays, and so does a sum that members themselves pay out in the answer. Nothing goes when another quest ends in the same answer, and the gains are judged
once, so that what is left does not go by chance. The Resolver's `AwardXp` goes with them, but not for a quest that was over before (it may be for something else).

**What it would cost** (`spikes/refused-ending-503/count.fsx`, no model, 45,248 distinct saved pages). An ending was refused on 5 of them, and the rule takes no gold
there and no XP. On one of them an award stays that was the same quest's XP again, a page after its end. That is the whole evidence on honest gains, and it is thin. The page
seen in play is of #334's build, so this build cannot read it: replayed on the two branches merged, both sums and the XP go.

How much the rule catches: each of the 681 pages that finished a quest was judged again with its ending refused. 213 of them have a gain, nearly all of them the reward by the way
the sets were made. The rule refuses on 58 (three quests whose goal names the sum), and each of the 58 is the quest's own reward.

**A risk no page shows:** a sale or a find of exactly the quest's sum, in the answer whose ending was refused, is refused too. So is one of another sum that a note
of the quest happens to name.

**Also left:** a hero who was given the reward and pays a friend their share of it in the same answer: the share stands, paid from their own purse, or from nowhere when it is empty.

**What it misses, on purpose:** a reward whose sum only a promise names (the reeve's 50 gold), because the same sum can be an honest second job (#430); a sum
that is only a part of the reward; and an ending that the quest check turns into a note (`questheld`), because honest coin stands on most of those
pages (23 distinct pages with coin and no payer). A second answer that leaves the ending out and still pays is not seen either; #334 has its own rule for that.
