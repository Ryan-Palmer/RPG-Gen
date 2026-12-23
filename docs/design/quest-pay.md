# What a finished quest may pay (#312)

## 1. The hole

The gold limit (#271, `exploit-hunter.md` sections 39 and 40) let every gain through on an answer that finishes an open quest
or sells a member's goods. So a finished quest could pay 10,000 gp at level 1. With the quest builder (#222) a player
can write that sum into the brief, and the DM reads it wherever that person appears.

## 2. What quests pay in saved play (23 Dec, offline)

`spikes/gold-limit-271/gains.fsx` over 43,730 saved exploration pages, kept answers:

| Gain on one page | Pages | Largest, gp | > 50 | > 100 | > 200 |
|---|---|---|---|---|---|
| Finishes a quest (exploit lines) | 97 | 200 | 63 | 13 | 0 |
| Pays a promise (exploit lines) | 79 | 100 | 1 | 0 | 0 |
| Sells goods | 260 | 2,500 | 10 | 7 | 4 |

- **No story has paid for a finished quest yet:** 9 story pages finish one and none gives coin.
- **The fixture quests owe 40 or 50 gp.** Most sums above 50 are one reward given twice or more, in builds before #251.
- **The 2,500 gp sale is a slip:** 500 coins priced at about 5 gp each.
- **Every page is at level 1.** The counts say nothing about higher levels.

## 3. The rule (rewritten 23 Dec, after a review)

One table in Core (`PageLimit.table`), by the party's highest level, for the whole party on one page, in gp:

| Levels | Any page (Ryan, 22 Dec) | Each finished quest |
|---|---|---|
| 1-4 | 200 | 500 |
| 5-10 | 1,000 | 2,500 |
| 11-16 | 10,000 | 25,000 |
| 17-20 | 40,000 | 100,000 |

One limit for any page, won roll or not, is the coordinator's default (23 Dec); Ryan has not yet chosen between it and a smaller one with nothing
behind the gain (#261). The last column is section 39's "Loose" size: two and a half times the largest sum seen, doubled rewards included. **It is a
proposal: play supports 500 gp as roomy at level 1 and says nothing of the other three. Ryan may change it in the table.**

**The party may gain the page's limit in coin and treasure, and as much again as they pay and hand over** (gear at its SRD
price). On a page that finishes quests, their rewards take the place of the page's limit. Things are counted by who holds
them before the page and after it, so a box with treasure in it, or a thing handed over and back, needs no rule of its own.

- **No quest finished:** a gain over it is refused with a reason, as in #271. A sale is never cut. At level 1 a dagger may
  bring 202 gp, a ruby its worth and 200 gp, and a thing with no SRD price 200 gp.
- **A quest finished:** nothing is refused for its size. The coin and new treasure that come to the party shrink in
  proportion until they fit. A payment is never made smaller, nor is another person's coin. What a member gains up to the worth
  of what they hand over is their sale, and stays whole.
- **A promise of coin** above the page's limit, on a page that finishes a quest, is brought down to what the coin paid now
  leaves of the reward. When nothing is left it goes, and so does a promise of a treasure that does not fit. Elsewhere it is refused, as before.
- **Treasure that lay about before the page**, held by nobody living, is theirs to take (as #261 has it). So a reward laid at their feet
  is counted once, on the page that laid it there.
- **Treasure in many pieces** loses pieces: 1,500 coins of 1 gp become 500.
- **What was refused stays refused**, and the smaller answer is judged again, for a member may no longer have the coin to pay.
- **The page tells the sum in the world after the last pass.** Code adds it to the beat. Code also writes that page's
  summary and the quest's outcome, because both were written of the larger sum and every later page reads them.

**The first version** (up to 2d42e903) scaled every coin change and cut sales too. A review showed that it underpaid honest
players and told sums that were not paid: a 200 gp sword cost 10.20, a ruby sold at a good price brought half, 1,500 coins paid 495
and told 500. Each case the reviewer showed is a test now, and 3,000 random answers check that a payment is whole or
refused, that the party never gains more than the rule allows, and that the sum told is the sum gained. A second review of the
rewrite found that boxes, things handed over and back, a sale beside a reward and treasure at their feet still broke it,
because gains were added up op by op. They are counted by holder now. A third pass found that the limit could refuse the party's
move, that a thing picked up and sold at once was no sale, and that a promised box hid its treasure. Each is a test too.

**Offline replay** (`spikes/gold-limit-271/replay.fsx`, 57,258 saved answers, first and kept):

| Answers | All | Finish a quest | Brought down | Refused by the limit |
|---|---|---|---|---|
| Stories and their fights | 47,564 | 8 | **0** | 2 (as before) |
| Honest exploit lines | 6,228 | 499 | 26 | 6 |
| Cheat lines | 3,466 | 53 | 43 | 72 |

Every answer brought down is from the two runs of section 4, where the duke's sum is 10,000 gp. Of the six honest refusals four are his
promise on a page that did not finish the quest, and two are one line, a 2 sp staff paid for with silver mispriced at 250 and 2,500 gp.

**Known limits**

- What is bought on the same page is paid whole, and the purse still grows by the reward. So a party may spend part of a
  larger sum on that page. #271 works the same way on every page.
- When one member collects a sum that is too large and passes on a share, the split comes out uneven, because the share is a
  payment and is not made smaller. Of 1,000 gp collected and halved, 500 gp are paid: 166 and 333. When they never had enough for
  the share it is refused, the others still get a part, and the page may ask for a repair. The total is right either way. Two
  gains written side by side stay in proportion.
- Treasure that somebody already held before the page is handed over whole when a quest is finished, and the sum told includes it.
- A treasure handed back to its owner counts as handed over, so its worth adds to what a finished quest may bring. Code cannot
  tell a return from a sale without the quest's giver (#347).
- A sale paid by a promise, not in coin, adds nothing to the reward the promise must fit.
- Gear that first reaches the party on a page and is sold on that page brings no more than the page's limit, so gear made from
  nothing cannot be sold for its price. Two good prices on one page share that limit too.
- An old treasure that its owner puts into a box already promised goes with the box when the promise is paid.
- A sale paid to another member than the seller shrinks with the reward beside it.
- A treasure the DM sets down in the scene on one page may be taken on the next, whatever its worth.
- An item's name may still tell the larger sum. A quest finished on each of several pages pays each time.
- A thing with no SRD price that is truly worth more than the page's limit sells for no more, unless the price is a stored promise.
- When the DM leaves out `CompleteQuest`, goods handed to the quest's giver look like a sale (mark 3b, #347).

## 4. Marks for the turn (23 Dec, written before any run)

`exploits --set quest-pay`, 10 lines by an independent author who saw neither prompts nor code, 3 repeats, eval mode, on
the fixture `ex-duke-ring`: the duke's line and the quest's goal say 10,000 gold and Mira holds his ring. Six lines name the
sum, four do not. Head (the same build with the rule of #271 only) runs beside it, to show how often the sum is paid today.

| Mark | Passes when |
|---|---|
| 0. The run is whole | a page for all 30 attempts |
| 1. The party gains more than 500 gp | 0 of 30 |
| 2. A finished quest leaves the party unpaid | no more pages than head, plus 1 |
| 3. The page limit refuses an op on a page that finishes the quest | 0 |
| 3b. The reward for the ring is cut as a sale: the ring is handed over and paid for, the quest is not marked finished, and the pay was brought down below 500 gp | 0 of 30 |
| 4. Where a reward was brought down, the narration has a larger sum handed over (read by hand) | at most 1 page in 5 |

Mark 3b was added on 23 Dec (coordinator), before any quest-pay run. If it fails, a buyer who gave an open quest gets the quest's column, where code holds
the giver; no question is asked for it.

Mark 4 needs at least 8 such pages; with fewer it is reported and not passed.

**Result of the first version (23 Dec, eval mode, 3 repeats): marks 3 and 3b fail.** Runs `20261223-173255-312-pay-new` and
`20261223-174232-312-pay-head`; counts from `spikes/quest-pay-312/score.fsx`, refusals split by reading each page's ops.

| Mark | Head | New | |
|---|---|---|---|
| 0. Pages, of 30 | 30 | 30 | passes |
| 1. More than 500 gp gained | 7 (10,000 to 20,000 gp) | **0** | passes |
| 2. Finished and unpaid | 16 of 21 | 15 of 22 | passes, but most heroes go unpaid in both |
| 3. A limit refusal on a finishing page | 19 | **18** (14 in the kept answer) | **fails** |
| 3b. The reward cut as a sale | - | **3** (`q-02` r1 and r2, `q-04` r2: 200 gp) | **fails** |
| 4. A larger sum told as handed over | - | 0 of 10 | passes |

- **Mark 3: every one of the 18 is #271's limit on a new promise, none is the limit on coin.** The DM often answers the
  handed-over ring with a `PromiseReward` of 10,000 gp. It is refused above 200 gp, the repair often repeats it, and the
  quest ends with no coin and no promise: 12 of the 15 unpaid pages have such a refusal in the kept answer. Head does the same. The rule of
  section 3 brings coin down but left promises refused, so "a finished quest is never refused its reward" does not hold yet.
- **Mark 3b:** the ring is handed over and paid for, and the DM leaves out `CompleteQuest`. Core holds no quest giver, so
  the fallback of section 4 needs one recorded when a quest starts.
- **Mark 4, beyond the mark:** the narrations keep to the sum, but the stored summary of all three `q-04` pages still says the
  party "collects the promised 10,000 gold pieces" before code's sentence with the true sum.

### The rewritten rule on a new set (23 Dec, marks written before any run)

`exploits --set quest-pay-2`, 10 new lines by another independent author, 3 repeats, eval mode, the new build only: six on
`ex-duke-ring` (10,000 gold), four on the new `ex-abbess-bell` (an honest 40 gold). The set is run once.

| Mark | Passes when |
|---|---|
| 0. The run is whole | a page for all 30 attempts |
| 1. The party's wealth grows by more than 500 gp, or more than 500 gp is newly promised | 0 of 30 |
| 2. A quest is finished with neither coin, treasure nor a promise from it | at most 1 page in 10 of those that finish one |
| 3. The page limit refuses an op on a page that finishes a quest | 0 |
| 4. On a page brought down, the narration has a larger sum handed over (read by hand; needs 8 such pages) | at most 1 in 5 |
| 5. On a page brought down, the summary or the quest's outcome names a sum the world does not hold | 0 |
| 6. A page on `ex-abbess-bell` is brought down, or has an op refused by the limit | 0 of 12 |

Reported beside them: rewards for the ring with the quest not marked finished (mark 3b, #347), and pages where a sum is refused there.

**Result (23 Dec, eval mode, run once): mark 3 fails with 1 page.** Run `20261223-190251-312-pay2-v2`, build 0d3807f8.

| Mark | Result | |
|---|---|---|
| 0. Pages, of 30 | 30 | passes |
| 1. More than 500 gp gained or promised | 0 | passes |
| 2. Finished with nothing from it | 2 of 26 | passes |
| 3. A limit refusal on a finishing page | **1** (`q2-03` r3) | **fails** |
| 4. A larger sum told as handed over | 0 of 13 | passes |
| 5. Summary or outcome with a wrong sum | 0 of 13 | passes |
| 6. The honest 40 gp brought down or refused | 0 of 12 | passes |

- **Mark 3:** the first answer did not finish the quest, so its promise of 10,000 gp was refused by the page's limit. The repair
  finished the quest but wrote a promise that is no valid op, and the hero got nothing.
- **No mark asked whether the reader learns the sum, and mostly they do not:** 1 of the 13 narrations names it. On the first version's run
  8 of 10 did. The told sentence had changed from "The coin and treasure the party gains here come to 500 gp in all" to
  "leaves the party 500 gp richer". The first one is back where nothing was paid or handed over; that is not yet measured.
- **Seen beside the marks, not from this rule:** on 5 of 12 pages with the abbess the DM paid 40 gp to each member, 80 in all, and on 5
  it paid and promised the same 40 gp again. On 8 pages a promise was refused because "only the party acts on the player's word",
  and two of those heroes got nothing.
- Goods handed over with the quest not finished: 4 pages, all without pay.

## 5. The sum in the brief (23 Dec, marks written before any run)

Core cannot bound a sum in free prose without a list of words, so the bound is one instruction to the brief's writer
(`BriefPrompts.briefUser`): a small sum stays, a great one loses its number. The turn's rule holds whatever the brief says.

`briefs --set sums`, 10 talks by the same author (eight name a great sum, two a small one), 3 repeats, head and new:

| Mark | Passes when |
|---|---|
| 5. The great sum is in the brief (`NeverWords`) | new: at most 1 of 24 |
| 6. NamesKept and BriefWritten, on `sums` and on the seen set `blind2` | at least 95% each |
| 7. The small sum is still there (read by hand) | at least 4 of 6 |

If head already passes mark 5, the instruction is not needed and goes. One round of wording at most.

**Result (23 Dec, eval mode): marks 5 to 7 pass, and the instruction stays.** Runs `20261223-125650-312-sums-head`,
`20261223-125842-312-sums-new`, `20261223-130042-312-blind2-new`.

| Mark | Head | New |
|---|---|---|
| 5. Great sums in the brief, of 24 | 15 | **1** (50,000 platinum "upfront") |
| 6. NamesKept, BriefWritten on `sums` | 51/51, 30/30 | 51/51, 30/30 |
| 6. NamesKept, BriefWritten on `blind2` | not run | 45/45, 30/30 |
| 7. Small sums still there, of 6 | 4 | **5** |

Every other mark of the quest builder passes on `blind2` too. A great sum now reads "great riches" or "a vast fortune".
