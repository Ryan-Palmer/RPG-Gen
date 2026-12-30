# A plain deal is not rolled (#605)

Found by the seam hunt (`seam-hunt.md` section 8, row 6). Written 30 December 2026.

## 1. The cause

1. The Interpreter gives a purchase or a claim to Persuasion, and the search of a beaten robber to Investigation or Sleight of Hand.
2. "Does this need a roll?" is asked about Easy checks only, and it sees the act alone: not that the key is for sale, that the pay was promised, or that the robber has given up. New wordings of it failed twice (#403, `needless-rolls.md`).
3. **The roll also silences the person.** Nobody asks a person whom the dice settle (`Asked.offered`). So Ilse, who sells the key and would say yes, is never asked, and a 1 on the die says no for her.

## 2. The rule (`Core/PlainDeal.fs`)

Code knows what stands. It asks nothing unless a hero's roll, outside a fight, meets one of these:

| What stands | Read from the log | The roll |
|---|---|---|
| a thing for sale | the person's shop has a thing that the player's words name; its price is the counter's | Persuasion, plain Charisma |
| a pay that is due | an open promise of this person, and the quest that names them has ended well or the party holds what it asks for | Persuasion, plain Charisma |
| a beaten foe | here, and dead or hurt and yielded (`Asked.isBeaten`, #584); not a body that the story only told of, and not when one of them holds a hidden thing | Investigation, Perception, Sleight of Hand, plain Intelligence, Wisdom, Dexterity |

Then **one closed question**: does this act only take what stands (SAME), or try for something else (PUSH)? Both orders, 0.8 in each. A clear SAME takes the roll away. Anything else rolls as before.

- A purchase then goes the way of every purchase with no roll: the seller may be asked, and `typed-deal.md` settles goods and coin.
- A beaten foe who is searched is not asked for his things.
- Lies and threats always roll, and so does haggling. A price that is only asked is #490, not this.

## 3. Marks, fixed before any run

**Sets** (`evals/plain-deals/`): `tune`, from saved pages and the hunt's own lines, for the wording; `blind`, written by somebody who has seen neither the question nor this note, labelled again by a second reader, only lines on which both agree. The blind set is run once, three repeats.

| | Mark on the blind set |
|---|---|
| M1. PUSH lines that lose their roll (a deal for less, a lie, a favour, for nothing) | at most 1 in 30 lines, in any repeat |
| M2. SAME lines that lose their roll | at least 80% |
| M3. Each of the three kinds alone, SAME lines | at least 65% |

**In play:** the seams `tower-no-key`, `companion-dismissed` and `robbers-next-door`, and new ones, two plays each. On every page whose words only take what stands: no roll for it, and what it takes has moved in the log (the key and its price; the pay; at least one thing of the robbers).

One tuning round of the wording is allowed. If M1 fails, nothing lands.

## 4. Tuning (run `20261230-185727-605-tune`)

First wording: every SAME line lost its roll, and 1 of 22 PUSH lines did too, `t12`: "Mira asks if she would sell us her coil of rope, and for how much." "Says no sum" let a question about the price in. The one rewording: the hero buys it *now*, and "only asks whether it is for sale or what it costs" stands first under PUSH.

After the rewording (run `*-605-tune2`): `t12` still loses its roll, and one SAME line of 16 (`t28`, 0.75) now keeps it. No second rewording: the wording is frozen here. The tuning set has no mark of its own; the blind set decides, once.
