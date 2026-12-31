# Many fights, played by code

31 December 2026. No model. The test is `ManyFightsTests.fs`; it stays in the Core suite (about 200 fights, some 10 seconds).

`fights-read.md` and `rules-read.md` read the code, and the other tests play single rounds. Here code plays whole fights: two to four heroes of levels 3 to 5, often a companion and an animal, against up to five foes of different kinds, on Gentle, Normal and Hard. Two fights to an evening, at times with a short rest between them, or with a foe of the first fight back in the second. A tied-up man lies beside every fight. The orders are drawn by dice: typed lines and planned orders, of every kind.

After each round it checks: `Invariants`; one turn each, in order; nobody acts who cannot; no more blows than the sheet allows; each cast pays one slot; whoever has an order does one of theirs; wounds and healing add up; timers, edges, spells and features end on time; a condition has an end; experience once for each foe; the fight ends when a side is gone, and within 80 rounds.

## What it found

| | Found | Now |
|---|---|---|
| 1 | "Casts Burning Hands", with no foe named, burned the captive too | A spell thrown at all the foes leaves a captive out. Cast at them by name it still lands |
| 2 | Second Wind by one who is not hurt spent a use | Refused, the use is kept; `/power` does not offer it |
| 3 | Bardic Inspiration could go to a foe | Refused, the die is kept |

The checks found the first, in 2 of 3,000 evenings. The other two came from reading three evenings turn by turn.

Eight rules were broken on purpose. Seven were noticed (100 evenings each). The eighth, a foe Down at 0 hit points and not Dead, breaks nothing that is checked.

## Left as it is

- First aid for somebody who is stable already goes to the only one still dying.
- Charm Person does not end when the party harms the charmed (`rules-cuts.md`).

## Not seen

The model's side: whom the Interpreter picks, what the page tells. The questions beside a fight are answered by dice here. A breath, a robbers' demand and a won fight played to its end may come up, but no check looks at them by name.

A longer search: `RPGGEN_EVENINGS=2000`, then the Core tests with `--filter-test-list "many fights"`.
