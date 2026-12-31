# Coin once too often, or once too little

31 December, from a third evening played by hand. Four pages where the coin came out wrong on the sheets.

| The line | What the answer wrote | Now |
|---|---|---|
| A hero offers candles to a saddler for two gold | The candles to him, the hero **charged** 2, the saddler paid 2 | **Not mended**, see below |
| "I'll give you three gold for the room and three bowls of stew" | The same charge of 3, twice | Taken once |
| A hero presses two gold into a companion's hand | The hero's charge alone: the coin was in nobody's purse | The companion has it |
| The heroes ask for the promised fifteen | 8 and 7 to the heroes, and 15 to somebody who is no member, from nobody | The heroes' pay alone |

## The rules (`Core/CoinOnce.fs`)

- **`repeated`**: a hero's payment written twice counts once, and so does what the taker gets. Only when the words name that sum once and nothing in them may tell of
  a second payment: "each", "both", "again", "a gold", the number once more ("and three for the stew"; "three bowls" is no sum), the number of times ("for two nights"), another hero, two
  people here. The beat and the summary may name no other sum, and this one once at most; and no two things may come. A word too many in the list only leaves the
  answer as it is. The repeats are kept in the page's log as dropped (`moneydropped`).
- **`toCompanion`**: the charge is the only coin of the answer, the hero has it, nothing is bought with it, and one companion has an act of their own on the page that takes
  coin ("accepts the gold"), and does not pay, hand on, refuse or return it. It runs after the question where the coin is, so coin that the hero keeps goes to nobody. The player's
  sentence is not read: "two gold for Jorn's supper" names Jorn too. Heroes are left out: a sum beside another hero may be a share of a price.
- **`strayReward`**: works on the judged events. A promise is kept, its **whole** sum goes to the heroes, nobody pays anything, and somebody who is no member gets that
  very sum as well. Half of a reward given to a guide stays: then the heroes' sum is not the promise's.

## The sale that charges its seller: not mended

The sale question was asked and SELL had 0.82; it needs 0.9, so the charge stood (the second order was not asked). The 0.96 for PAY on that page belongs to another
question: does the player pay now, or only ask the price. Code has no surer sign. The saddler's counter does not buy candles, so the counter's own path ends at the same question.

0.9 was chosen before the last blind set (sale-direction.md, section 12). At 0.8 the saved sets would turn no payment, but one had 0.77, a refusal had 0.72, and two other
steps use the same mark. So 0.8 is not taken here on one page's evidence. It needs a new blind set, once, with its marks written first.

## Count and replay

13,973 saved answers (12,927 turns with no fight; 197 of them from the evenings by hand). The rules change three, the three pages above. So the count shows that they leave the
rest alone, and not that they find other cases. A hero's lone charge beside a companion's name: 16 on play pages; on one the companion took it (an animal was given coin on another, and is left out).

**A fault of the replay, found on the way.** A story of the server keeps the plot step and the counter in files beside `pages.jsonl`. The first replays by hand read the pages alone, so
people and quests were missing from their worlds. Read a server's story with `Store.load`. The replay of `found-coin.md` was run again so: the same three changes.

## Limits

- A second payment told in words that code does not know is taken once.
- The same coin written for a companion as well as the heroes' pay is left.
- Coin written for a stranger from nobody, with no promise kept, stays (14 other play pages; on many the words tell of a payment whose charge is missing).
- Not played on the model.

A fresh reader broke the first form: a companion who *pays* was given the coin, and "three gold for the room and three for the stew" was taken once. Both are tests now.
