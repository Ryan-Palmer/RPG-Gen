# One roll for a shared act (#440)

**Built on 24 Dec, for the coordinator's gate.** `Core/Rules/Helping.fs`, on its own: it helps today's prompt. The new
sentence of `invented-acts.md`, for which it was made, failed its marks and does not land.

## 1. The fault

"We knock on the chapel door" makes two heroes roll Perception for one knock. With the new sentence that happens on about 30 of 75
unseen lines, and today on 3. A table asks for one roll, with help.

## 2. The rule

When two heroes make the same skill check for the same act, the one with the better chances (bonus, conditions, exhaustion) rolls once, with Advantage (the SRD's
Help action). The other hero's act stays in the plan as `Help`, right after the check. The Resolver reads "helps Mira with that
check: SUCCESS" (or FAILURE), never "no roll needed", which reads as a success. Coin and things won by the check may go to either hero.

**The same act** means all of these, and otherwise both roll:

- the same skill, DC and thing it is made against, and neither asked at Disadvantage;
- the same words, but for the hero's own name, "a", "the", "and", "to", "he", "she", "they", "attempts" and "tries". So "searches
  the crates" and "searches the barrels" are two acts, and so are "her pack" and "his pack", and two people asked;
- once for each hero: an act that one hero has twice is not joined.

**A roll each, always:** Stealth, Athletics, Acrobatics, plain ability checks, saves, contests, attacks, anything in a fight, a hero who
cannot act, two who tend the dying, a typed command, and an ask to join the party (its own roll decides it).

## 3. Marks (frozen before the reading)

Offline, no model: the 150 plans of the new sentence, and every saved page of the eval runs since 20 December (`joins.fsx`). The player's
own stories are not read. One blind reader gets 60 different joins, among 25 pairs of rolls that the rule leaves apart (`questions.md`).

1. At least 54 of the 60 joins are one act.
2. No join on the 25 "each hero must do it" lines where the reader says that each needs a roll.

## 4. Results (24 Dec, no model)

**Both marks pass** (`reading.jsonl`). The reader called all 60 joins one act, for which a table asks one roll. On the "each hero must" lines
the rule joins only two heroes who search the same place, and the reader wants one roll there. Of the 25 pairs left apart, the reader
wanted a roll each in 23; the other two are shared searches told in different words.

**After the reading a review made the rule stricter.** It found a coin refused to the helper who had won, "her pack" joined with "his
pack", and two different questions joined through a third, vaguer one. The words must now be the same. This joins nothing new: 58 of the 60 are still
joined, all of them read as one act.

| Plans | Checks | Rolls saved |
|---|---|---|
| New sentence, 150 plans | 232 | 40, so 192 remain |
| Today's sentence, the same lines | 187 | 3, so 184 remain |
| Eval pages since 20 December, 21,416 | 22,023 | 144 |

Checks here are counted after the code checks, so a very easy one is not in them.

**What is left.** With the new sentence both heroes still roll for one act on 11 of the 50 lines that are not "each must" (28 before the rule,
2 with today's sentence). Most are Athletics (a lever, a rope) or two heroes using different skills or words.
