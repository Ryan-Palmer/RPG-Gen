# A price is not a promise (#287, third design)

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
