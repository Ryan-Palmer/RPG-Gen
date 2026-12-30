# Two fight lines read wrong (#520, #558)

30 December. Before this: `answers-and-attacks.md` (#509), `fist-for-weapon.md` (#543, #558).

## How often, on today's build

`spikes/fight-lines-520/count.fsx`, no model: 6,648 pages with an act that were played since the strike question went live (27 December); 6,363 outside a fight, 285 in later rounds.

- **#520, an attack where nobody strikes:** 243 different attacks stand. I read them all: in 17 the hero strikes nobody (11 "prepares to strike" or "aims", 2 "raises her hammer to strike", 4 that rush or step in). 8 of the 17 were played as a round of a fight. The strike question took the attack away from 204 others, and I find no plain blow among them. So about 1 getting-ready line in 15 still comes through. The sheet's own line, "draws her hammer to strike", always does.
- **#520, a refusal where nobody strikes ("nobody here is its target"):** 21 lines, and 19 or more of them are blows. **This half is as good as gone** (it was 120 of 454).
- **#558:** the bots wrote no blow with the body in 285 later-round pages, so the pages say nothing. Of the lines written for it, the hunt's was struck with the hammer, and the sheet's in most repeats. **Not gone: rare only because the bots do not punch.**

## The tries

**#520:** a second question, only for a blow that the strike question lets stand. The strike question asks whether the hero strikes *now*, and takes "to strike" for the blow. This one asks what the words have the hero *do* with the weapon: READY or STRUCK. 0.9 in both orders takes the attack away. Three wordings are tried on seen lines, one is frozen, and it reads the fresh lines once.

**#558:** two questions that play already asks, with their words as they are, must agree. The fist question (BODY at 0.8 in both orders) alone took the weapon from 3 of 20 misleading blows. The attack question of the first page has UNARMED as an answer of its own. It is asked only after BODY, with a plain intent ("Hilde attacks Cob"), because the order's own sentence may name a weapon that nobody wrote. Any doubt: the order stands.

## The tuning run (208 and 80 seen lines)

| #520 wording | Waits caught, of 59 (the strike question alone: 29) | Blows lost, of 149 |
|---|---|---|
| 1, what they do with a weapon | 34 | 1 |
| 2, their own act | 40 | 0 |
| 3, how far they get | 59 | 8, most of them "attempts to strike" |

Two more, 4 and 5, are wording 3 with a try at a blow said to be a blow. **The rule that picks one, set before they run:** the fewest blows lost, then the most waits caught, among 3, 4 and 5; and the pick must catch 50 of 59, or nothing goes in. Then the pick reads the fresh lines at once.

**#558:** 17 of the 19 body blows that became attacks are struck with the body, and 3 of 39 weapon blows lost the weapon. Two of the three were unsure (0.70 and 0.89), so this step now needs 0.9 in both orders, not 0.8. Fixed before the fresh lines. The run also shows another fault: 21 of 40 punches, kicks and bites became no attack at all in a later round.

## Marks, before the fresh lines are read

Fresh lines by a writer who saw nothing of the project; I have not read them. A second reader labels them blind, and a line on which the two differ is left out.

| | Mark | Needed |
|---|---|---|
| 1 | #520 harm: fresh blows that lose the attack | 0 |
| 2 | #520 cure: fresh waits whose attack goes, strike question and this one together | at least 3 in 4 |
| 3 | #520 cure: those of the form "draws X to strike" | at least 8 of 12 |
| 4 | #558 harm: fresh weapon blows that lose the weapon | at most 1 |
| 5 | #558 cure: fresh body blows that became attacks and are struck with the body | at least 3 in 4 |

If 1 or 4 fails, that mend does not go in. If only a cure fails, it goes in only if the coordinator says so.

## Results

**#520 failed before its fresh lines, and nothing goes in.** Wording 4 lost no blow and caught 38 of 59 waits; wording 5 lost 1 and caught 47. Neither reached the 50 that the rule asks, and wording 3 loses blows. So the marks 1 to 3 were never tried, and the fresh lines are still unread. "Draws her hammer to strike" stays an attack, about 1 getting-ready line in 15. The model reads "to strike" as the strike in every wording that keeps "attempts to strike" a blow.

**#558 passed, on 22 body blows and 28 weapon blows, read once:**

| | Mark | Needed | Found |
|---|---|---|---|
| 4 | weapon blows that lose the weapon | at most 1 | **1** (a line that says she "headbutts nothing" and whacks him) |
| 5 | body blows that became attacks and are struck with the body | at least 3 in 4 | **7 of 8** |

Only 8 of the 22 body blows became attacks at all.

## What two readers changed, and the replay

Both read the code only. An order stays as it is when it is not sure whose blow the body makes: with an "I", only the speaker is asked about; not a hero with two blows, nor one with a Flurry; not a threat in quotes; and both answers must be at the same foe. With several armed orders the line is asked once whether it tells of any blow with the body, so "We keep fighting" costs one call. A hero whom the next line leaves out goes on with the weapon in hand, not the fist; a Monk's fists go on.

Left: "kicks the stool aside and lunges at Cob" may still be a kick at Cob.

**The replay, marks set before it:** all 130 lines, read before, on this code. The lines from the blind set must still pass marks 4 and 5. Of all the lines that tell of a blow with the body, the question for the line may miss at most 1 in 10.

**The replay's result, 30 December: every mark is met.**

| | Mark | Needed | Found |
|---|---|---|---|
| 4 | weapon blows that lose the weapon (once-blind lines) | at most 1 | **1**, "headbutts nothing" again |
| 5 | body blows that became attacks and are struck with the body (once-blind lines) | at least 3 in 4 | **8 of 9** |
| Line | body lines that the question for the line misses | at most 1 in 10 | **1 of 62** |

- **On the 80 tuning lines, which are no mark:** 14 of 19 body blows are struck with the body, three fewer than before the bar rose to 0.9 and the guards came in; the other five keep the weapon, as today. 1 of 38 weapon blows lost the weapon ("elbows his way through the brambles and shoots").
- **What the line question saves:** it says yes for 25 of the 68 weapon lines, so the others cost one call and no more.
- **The kicks that become no attack** (34 of 62 body lines): 30 are a contest, mostly Athletics, and 4 a Dodge. A contest does no damage by itself, so a plain "I headbutt Nan" may hurt nobody. That is the orders call's reading, not this step's, and is left.
- Two dagger blows were refused, "Pip has no dagger": an older check, and right, as he has none.
