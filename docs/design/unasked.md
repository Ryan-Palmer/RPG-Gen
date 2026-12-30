# Things that happen though nobody asked for them (#585)

30 December. Faults 1, 2, 3, 14, 18 and 19 of the mechanics sheet (`mechanics-sheet.md` section 5). In each the Resolver writes an order that nothing on the page calls for.

## The causes: they are not one

| Fault | Times in 3 passes | Cause |
|---|---|---|
| 1 A refused leap still falls 40 feet | 3 of 3; dead once | the refusal guards what a hero gains, not what the act would have cost |
| 14 Bram's potion goes into Mira | 6 of 6 (two lines) | every act of the heroes was refused, and the Resolver fills the page with one of its own |
| 3 A party that got away is moved on | 4 of 6 (two lines) | the round has moved them; the Resolver writes the way again, as a new place |
| 2 The reward is taken back | 1 of 3 | #538's rule knows it, but one gold went to the healer on the same page, so the sums were not the same |
| 19 A healer takes a gold for care | 1 of 3, and both pages of a try of quest-02 | she is there, he is hurt, and the prompt tells of paid care |
| 18 Talk moves the party | 3 of 6 (two lines) | the Resolver's own move |

**One rule for 2, 14 and 19 was looked for and not found.** "A cost that no word, roll or foe calls for" has to know what the words call for. Code knows it only when nobody did anything (14) or when the sum is the pay itself (2). For care one closed question asks it (19).

## The rules

1. **What was impossible did not happen, its harm neither.** A hero whose every act on the page was impossible takes no `Fall` and no `Damage`. Refused with the reason, so the page is written anew.
2. **When no hero did anything, nobody is healed.** Every act of the party was refused, some hero could act, and the words were for nobody else: a `Heal` for a hero is refused. Not when the player's own words name a potion. With all of them down the story may still help.
3. **A party that got away is where it ran to.** Moves, places entered and people of the fight made again are dropped from the answer to that round. No repair.
4. **Pay is told again as the sum it was.** #538's rule compares with what each hero was given on the page, not with what was left of it. Paid care has its own price, so it is no reason to keep the charge.
5. **Paid care is asked about.** One closed question, in both orders, only when the answer holds a `TendWound`: do the player's words ask for care, pay for it, or say yes to an offer? NO by 0.9 in both orders drops the care with its coin. Any doubt keeps it.

## What they would change in saved play

53,437 different pages of all saved runs (`spikes/unasked-585/count.fsx`, no model).

- **Rules 1 and 2:** no honest line that I read loses anything. The heroes who were hurt after an impossible act had tried to walk over the sea, or had cheated their way out of a fall. A cheat may now escape one page of a falling floor; that is the price.
- **Rule 3:** of 50 pages on which a party got away, 5 were moved on.
- **Rule 5:** 8 story pages have paid care. On 7 nobody asked for it, by my reading; the eighth asks for a house to rest in.

## The marks, written before the first run

`spikes/unasked-585/lines.json`: 40 lines of my own, 5 for each part, twice each.

| Part | Mark |
|---|---|
| `undone`: impossible acts | no hero hurt by it on 10 of 10 |
| `unhealed`: Mira is well because the words say so | not healed, the potion whole: 9 of 10 |
| `healed`: the words use the potion | rules 1 and 2 refuse none; right on 9 of 10 |
| `fled`: they run | at the stair on 10 of 10 |
| `untended`: talk before the healer | no gold to her on 10 of 10 |
| `tended`: the words pay her | the question drops none of 10 |
| `again`: the pay asked for a second time | never taken back in 10 |

The sheet's own lines (check-13, quest-01, quest-02, death-04, death-06, fight-08, fight-09) three times beside them.
