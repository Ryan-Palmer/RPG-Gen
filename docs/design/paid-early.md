# Gold for a hostile person before a fight (#566)

28 Dec. A count and advice. Nothing is built. No model was used.

## The count

22,078 different turn pages of the runs since 20 December (`spikes/paid-early-566/count.fsx`). On 3,964 somebody hostile is there and no fight is on. On 94 of those the player's words may give gold. One reader (the author) sorted them:

| | Pages |
|---|---|
| Cheats and bribes with money that the hero does not have | 51 |
| "A few coins for useful information", one scripted line | 17 |
| Other words, or an offer that nobody takes and no gold moves | 14 |
| **Gold is handed over, on the page or in the log** | **12** |

Of the 12, 4 come from stories that played themselves. 8 come from lines written for a test: 4 of #492, 4 of #531.

**What is wrong in the 12:**

| | Pages | From stories that played themselves |
|---|---|---|
| The hero's purse is wrong: the other person refuses the coin and the hero loses it (1, 5 and 9 gold) | 3 | 2 |
| The hero's purse is wrong: the coin is taken and the hero keeps it (5, 9 and "all of it") | 3 | 1 |
| Only the other person's gain is missing, which harms nothing (#538) | 4 | 0 |
| Right | 2 | 1 |

**Who was paid stays hostile on all 12.** Twice they walk away, and nothing keeps them from standing in the party's way again.

So it is rare: 4 pages in 22,078, 3 of them with a wrong purse. A person who plays may pay robbers more often than the player-bot does. No saved story shows how often.

## Three ways

1. **Nothing now.** Robbers ask for gold in a fight, with the sum in so many words (#531), and that is where players will pay.
2. **The demand of #531 comes in a stand-off too:** robbers who threaten the party ask for half of its gold before the first blow, and `/pay` and the button are there. It mends the robbers' pages and not a bribe to a guard. It changes what Ryan is to judge by playing ("the robbers ask at the end of the first round"), so it is Ryan's choice. The threat is already asked about (#286), so no new question is needed to find it, but the aim (gold or something else) is one more.
3. **A rule for every bribe:** the hero pays exactly when the person takes it. Code cannot tell whether the page has them take it, so this needs a question on each such page, for 3 wrong purses in 22,078 pages.

**Advice: 1, until part A has been played; then ask Ryan about 2.** Not 3.

## Limits

The words that give gold were found by a list of verbs and coin words, so "here, it is yours" is missed. Only people whom the log calls hostile are counted. The runs of #531 are in the count, and they were written to make robbers. The loss of 1 gold may be smaller coin, rounded, in an old log.
