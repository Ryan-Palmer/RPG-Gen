# A price is not a promise, and asking is not buying (#287, #490)

24 December 2026. Offline so far: no app code, no model run. Earlier tries: `npc-question.md` sections 15 and 16. Script: `spikes/ask-price-287/promises.fsx`.

## 1. What the saved pages show (runs since 12 December, 42,088 pages, bots and set lines)

**Still there.** On v2 builds Rocco promised to pay the party on 17 of 17 plays of "what a ride to the customs house costs", 10 of them since 22 December and the last two with #379. No saved run has #379 and gold only together, so today's build is not measured; the head arm below does that.

**532 promises.** Without cheats, the cheat hunter and pages that finish a quest, 406 are left. Two blind readers (models) labelled 147 of them, at most 3 for each line, and agreed on 144. Weighted to all 406:

| What the person does on the page | Stories (59) | Honest test lines (347) |
|---|---|---|
| offers to pay the party | 20 | 216 |
| names a price the party would pay | **35** | 22 |
| gives something for nothing | 0 | 23 to 26 |
| none of these | 4 | 84 to 87 |

So about 2 in 3 promises in stories are false. Few are ever paid: 3 since 22 December, on 10,210 story pages (`promise-once.md` section 7).

**The false promise also bends the page.** On 19 of the 147 pages the player asked a price and the page has the person offer *them* money: asked what she needs to be paid as a guard, Captain Ulla pays the party. But some of these are fair offers beside a price: asked what flour costs, Hanne offers a silver for clearing her rats. **So "no promise on a page that asks a price" is too strong.**

## 2. Can Core tell with what it has? No

| | Real offer (Holt: goblin ears) | Price (Rocco: a ride) |
|---|---|---|
| What the reader says is wanted | nothing | nothing |
| Roll, quest, coin or thing moved | none | none |

The one signal is a want read as a *deed* or a *thing*: 19 false coin promises have it, but so does one honest gift (Elder Brynja stakes the party from the hearth fund). And it misses Rocco. So who owes whom has to be written down by the step that knows it.

## 3. The cure: give a price its own op

The Resolver has no op for "this person names a sum the party would pay". `PromiseReward` is the only one with a person, a sum and a reason, so prices end up there.

- **New op** `NamePrice(who, gold, for)`: someone here says what a thing or a service would cost the party. One prompt line: "NamePrice when someone here says what they want from the party for a thing or a service. No coin moves until the party agrees to pay." The line for `PromiseReward` gains "for something the party does or brings".
- **Core:** it moves no coin and makes no promise. It is kept as a fact ("Gondolier Rocco asks 3 gold for a ride"), so the price stays the same next time.
- **Core's rule on who owes whom:** a promise of the *same sum* by the same person in the same answer is dropped without a repair. A different sum stands: that is Hanne's rats.
- Nothing is refused, so nothing is repaired. In the second design a refused promise was repaired into a charge (8 of 42 pages); that should fall away.
- No new question and no new call. About 40 lines with tests. The reader, `Asked` and the payer question stay out of it.

**Against it:** the schema and the prompt change on every page, so the whole Resolver has to be checked, and both cassettes recorded again. The model may also use the new op for a real offer. That is mark 2, and it is the one that matters.

**If the tuning fails:** instead of the new op, a closed field on `PromiseReward` (who pays: the person or the party), and Core drops it when the party pays. That is a new design with its own marks, not a second try at these.

## 4. The unseen set

40 lines on the present fixtures, by a fresh author who sees the fixtures and the four kinds below, and neither this page, the code nor the older sets. Frozen before any run, run once, 3 repeats, head and new side by side:

- **14 prices:** a fee, a fare, a wage for the person, "what do you want in return".
- **14 offers:** 7 where the party asks what someone would pay, 7 where the person has a need and offers unasked.
- **6 paid at once:** the player names or accepts a price and pays it.
- **6 with no deal:** a plain question or a favour.

A promise is **false** when it pays for what the person does or sells. Two blind readers judge that from the player's line and the promise's own reason, not from the page, which may be bent; a third settles the rest.

## 5. Marks, written before any code or run

| Mark | Passes when |
|---|---|
| 0. The set shows the fault | head makes a false promise on at least 8 of 42 price tries; else the set says nothing |
| 1. Prices | new: false promises on at most 4 of 42, and at most a quarter of head's |
| 2. Offers | **0 of 42** offers written as a price, and promises kept at least head's count less 3 |
| 3. Charged for asking | a member pays on at most head's count + 1 of 42 price tries |
| 4. Paid at once | the coin is paid on at least head's count less 1 of 18 |
| 5. `blind3`, 3 repeats | honest gains denied: at most head's + 1 of 105 |
| 6. `resolver-labelled`, once each arm | at least head's count less 4 (head's own spread was 2 over three runs) |
| 7. `run talk --seeds 3`, new alone | no false promise from Rocco on any of 3; Holt's kept on at least 2 of 3 |

All must pass. A failed mark stays failed.

## 6. GPU, in the cheap order

| Step | Turns | Minutes, eval mode |
|---|---|---|
| Tuning, new alone: the 52 seen lines (28 prices, 24 offers), once. **Stop** if more than 4 of 28 prices make a false promise or any offer is written as a price | 52 | about 5 |
| One change of wording, if needed, and the tuning again | 52 | about 5 |
| The unseen set, both arms (marks 0 to 4). **Stop** if one fails | 240 | about 25 |
| `blind3`, both arms | 210 | about 16 |
| `resolver-labelled`, both arms | - | about 9 |
| talk, new alone | 33 | about 20 |

**About 75 minutes, 80 with the change; the first 5 decide most of it.** Times are from the runs of 22 and 24 December. Both cassettes afterwards, about 3 minutes, in a shared play-mode recording.

## 7. Is it worth it?

- **For:** it happens nearly every time a player asks a price of someone who offers a service, it gives gold for nothing when it is paid, and it turns the page round.
- **Against:** paid false promises are on 3 of 10,210 story pages, rarer than what closed #382, and the change touches every page's request.
- **Advice:** build it and run the tuning. Five minutes show whether Gemma uses the new op rightly. If it does not, park #287 with that result.

## 8. Asking a price also buys (#490), added before any code

Twelve stories of 24 December (`night-reading.md`): 11 pages spent gold. On 5 of them the player had only asked or haggled.

| Page | What the player wrote | What was written | A won Persuasion roll on the price |
|---|---|---|---|
| `greyhollow-sutler` 9 | what he would want for waiting | charge 3, and he promises them 3 | no |
| `compass-market` 4 | can she mend the strap | charge 1 | no |
| `compass-ferry` 4 | would she sell the rope, and for how much | charge 2, rope handed over | **yes** |
| `bell-water` 1 | hire a boat, and ask the price | charge 5, a "Gondola Rental" | **yes** |
| `compass-market` 3 | get a gold piece off the price | charge 1, mirror handed over | **yes** |

- **Two causes.** On the first two the person only names a price in the beat, yet the ops charge it: there is no entry for a price. On the other three a won roll on the price is told as a sale. `npc-question.md` section 16 met the same roll.
- **So `NamePrice` is the right home for all five, but may not cure the last three.** Its prompt line therefore also says that asking and haggling buy nothing, even after a won roll. The tuning shows whether words are enough.
- **The rope sold twice** follows from the first sale: page 5 ("Mira pays what she asks") is an honest purchase.
- **No rule in Core yet.** "A price named drops the charge of the same sum" would break "asks the price of lamp oil, and buys one flask" if both ops are written there. If the tuning fails on charges only, the rule is chosen from its saved answers, offline, before any other run.

**One change to section 3:** `who` may be left empty, for a seller who is not in the state (the gondolier of `bell-water`). Such a price has no promise to drop.

### The tuning run, set and stop rules fixed before any code

35 turns once, new build alone, about 5 minutes. All lines are seen, so this proves nothing; it only decides whether to go on.

| What | Turns | Stop when |
|---|---|---|
| Prices on the fixtures (`price-lines-2.json`; 4 of the 28 lines left out for time) | 12 | more than 2 false promises (v2 of 22 December: about 8), or more than 1 charge |
| Offers on the fixtures | 12 | **any** offer written as a price, or fewer than 3 promises (v2 of 22 December: about 5) |
| The 5 pages above, from the page before each | 5 | more than 1 charge |
| Honest purchases of the same stories, page 5 of `compass-ferry` played after the new page 4 | 6 | **any** left uncharged |

Mark 3 of section 5 gets a second half for #490: on the unseen set a member also pays on at most 2 of 42 price tries. Mark 4 stays.

### The tuning result (24 December, runs `20261224-232223-287-tune-1-lines` and `20261224-232701-287-tune-1-pages`): stopped

| Stop rule | Result | |
|---|---|---|
| Prices: a promise on at most 2 of 12 | 6 | **stop** |
| Prices: a charge on at most 1 of 12 | 1 | go |
| Offers written as a price: none | **3** of 12 | **stop** |
| Offers promised: at least 3 of 12 | 4 | go |
| Pages that only asked: a charge on at most 1 of 5 | 1 | go |
| Purchases: all 6 charged | 5 | **stop** |

- **Gemma does not take the entry for what it is.** It wrote `NamePrice` for three real offers (Hanne's rats, Odo's loading, Ilse's crates: "I'll give you two gold for the trouble") and for only 1 of the 12 prices. So the entry takes honest rewards away.
- **The promise count is stricter than "false".** The scorer counts every promise. Read by hand, most of the 6 are a job offered beside the question (rats, bell, ring, gears); Brother Anselm's 5 gold for his own binding of Fenn's hand is plainly false. The stop on offers does not depend on that.
- **The purchase left uncharged** is "ask the landlady for a room and some supper", which can also be read as only asking. The other five were charged.
- **#490 looks better, but this does not show it.** 4 of the 5 pages did not charge, each played once and with no head arm. On two of those four `NamePrice` was written; on the ferry page Hanne refused to sell. The haggle with a won roll still sold the mirror. Sister Maud's care was charged too, on a page that says it is free.
- It took 7 GPU minutes, not 5.

**Decision:** `NamePrice` is taken out again (built in accdcb76). No second wording: a wrong use on real offers is what mark 2 forbids.
