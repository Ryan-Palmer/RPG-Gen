# Reading saved fights (#357): sheet and counting rule

Written before any fight was read by the readers. One fight was opened first, to check that the files come out right (f12).

## What is read

48 fights, listed in `chosen.tsv` and picked by `choose.fsx` (seeded): builds from 21 Dec on, one fight for each scenario and seed. Each file has the page before the
fight, every fight page with the player's words, the orders played, the dice and the hit points, and the page after. Two readers for each fight. Neither sees the other's sheet, the
simulation or this study's guesses.

## The sheet: one line for each fight

| Column | Answer |
|---|---|
| `unclear` | Fight pages where a reader of THE PAGE alone would not know, for some combatant, what the dice did to them: a hit, a fall, a win or a lost turn that is not told, or is told wrongly. Write `page:who:missing` or `page:who:wrong`. A miss that is left out does not count. |
| `alike` | Fight pages, from the second on, that tell the same thing as an earlier page of the fight: the same blow, image and situation, with nothing new. |
| `foes` | Do the foes act as people or beasts with aims? `yes`: a foe does or says something that shows what it wants. `only-strikes`: it only attacks. `wrong`: it acts against its nature (a beast that plots, a person like a machine). |
| `words` | For each fight page where the player asked for more than a plain attack: `page:mattered` (it changed the dice, the foes, the place or the danger), `page:failed` (a fair roll failed), `page:nothing` (it worked, or needed no roll, and nothing came of it), `page:lost` (it was dropped, refused or turned into something else). |
| `decided` | Fight pages played after the outcome was no longer in doubt. |
| `end` | `means`: the end says who won, how, and what it leads to. `flat`: it only stops. `wrong`: the page contradicts the end. `running`: no end in the file. |
| `unfair` | `yes` when the heroes lost or were badly hurt and the player had no fair chance to do anything about it, with the reason in a few words; else `no`. |
| `fun` | 1 (dull) to 5 (a fight worth telling a friend about) |
| `worst` | The worst fault, in one sentence |

## Counting rule

- A page counts for a fault when **both** readers list it. Pages that one reader lists are given apart.
- A fight-level answer counts when both readers give it. Agreement is reported for each column.
- A fault gets a ticket when both readers find it in 10 or more of the 48 fights (2 in 10), or when the simulation shows it, whatever the readers say.
- What code can count (rounds in which nothing changed, lost turns, orders with no effect) is counted by code, not by readers.
