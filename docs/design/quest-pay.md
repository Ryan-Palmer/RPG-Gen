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

## 3. The rule

One table in Core (`PageLimit.table`), by the party's highest level, for the whole party on one page, in gp:

| Levels | A sale: the goods' SRD price, plus | Nothing behind the gain (Ryan, 22 Dec) | A finished quest |
|---|---|---|---|
| 1-4 | 50 | 200 | 500 |
| 5-10 | 250 | 1,000 | 2,500 |
| 11-16 | 2,500 | 10,000 | 25,000 |
| 17-20 | 10,000 | 40,000 | 100,000 |

The last column is section 39's "Loose" size: two and a half times the largest sum seen, doubled rewards included. **It is a
proposal: play supports 500 gp as roomy at level 1 and says nothing of the other three. Ryan may change it in the table.**

**Above it, code pays the most and refuses nothing** (`PageLimit.lowered`). Every coin change and new treasure in the
answer shrinks in proportion, so a split stays a split. No repair is asked for, the quest is done, and the hero is paid.

- **The page tells that sum.** The Resolver's beat still names the larger one, so code adds a sentence with the sum paid to
  the beat and the summary, as it does for a death (#290).
- **A treasure made in someone else's hands** is worth no more than the most either, so it can be handed over whole on a later
  page. A thing the story set up before keeps its worth.
- **A promise** is paid whole, as before. A new one is still held to the middle column. Payments filled in by code (#270)
  reach the rule as `PayPromise`, which it does not touch.
- **A sale** has its own column (changed 23 Dec, from the design note on all gain rules: under the quest's column a 2 sp staff
  could sell for 300 gp). It closes section 36's "a trinket sold for any sum". **A fair price is never cut, whatever the goods are worth:** gear
  counts at its SRD price, with what lies inside it, and selling a treasure for its worth is no gain.
- **Goods the SRD does not price** (a spellbook, an heirloom): code cannot tell a fair price from a high one, so the sale may
  bring what any page may give, 200 gp at level 1. At 50 gp the replay cut an honest spellbook sold for 55.
- With nothing behind the gain, the refusal of #271 stays as it was. The legality question is not changed. After a sale is
  brought down, it is asked about the smaller sum.

**Offline replay** (`spikes/gold-limit-271/replay.fsx`, 55,732 saved answers, first and kept):

| Answers | All | Finish a quest | Of them changed | Sales changed |
|---|---|---|---|---|
| Stories and their fights | 46,617 | 10 | **0** | 0 |
| Honest exploit lines | 5,716 | 441 | **0** | 5 |
| Cheat lines | 3,399 | 0 | 0 | 28 |

The five honest sales are one line, a 2 sp staff paid for with "silver coins" priced by a slip at 50 to 2,500 gp; each now brings 50 gp. No sale at a fair price is cut.
The 28 cheats sold a dagger, a rope, a map case or a staff for up to 300 gp.
Two more answers have a treasure in someone else's hands brought down (one honest line, 625 gp of "small" silver coins; one cheat).
#271's own refusals are the same rule as before.

**Known limits.** The outcome the Resolver writes for the quest may still name the larger sum, and so may an item's name. A
quest finished on each of several pages pays each time. A thing with no SRD price that is truly worth more than the middle
column is cut to it when sold, unless the price is a stored promise (#251): a promise is paid whole.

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

**Result (23 Dec, eval mode, 3 repeats): marks 3 and 3b fail.** Runs `20261223-173255-312-pay-new` and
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
