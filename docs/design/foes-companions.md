# A foe's companion stands by for the whole fight (#533)

27 December. Follows `named-foe.md`, whose question is parked. A count and a rule on paper. No model played, nothing in the app has changed.

**In short:** code can tell a companion from a bystander with one narrow sign, and it named no bystander in any test. But it fits only 2 of 806 saved fights, and there the companion makes a fight that is often lost out of one that is mostly won. Joining at the end of a round would bring in doubles of a foe more often than newcomers. **Advice: build nothing, and keep this page.**

## What code can see

| Sign | In saved fights |
|---|---|
| Faction, kin, master (the web of ties) | Empty: none of the 116 scenes has a single tie in the state |
| Made on the same page after the opening | Known, but a victim is often made with the attacker |
| Same stat block | Known; most are two commoners with nothing in common |
| A word of the name shared ("Tide-Caller") | The best single sign |
| "Said to stand with them" | Only in the page's text; no field holds it |
| Beaten in an earlier fight | Yes, `World.PaidFoes` |

## The count

806 different fight starts. In 162 somebody alive and not of the party stands outside: 206 people, 116 different scenes. Two blind readers judged each scene from the pages alone: is this person plainly with the foes? They agree on 113. They are the same model with the same brief.

**9 are with the foes by both readers, 2 by one, 105 by neither** (fishermen, messengers, victims, friends). Two of the 9 are the same goblin as a foe already in the fight, made twice. So there are **7 true companions**, and 4 of those are a whole band kept as one commoner ("The Guild of Scales").

| Who would be drawn in | Picked | Both say with them | One says so | Neither |
|---|---|---|---|---|
| Everybody there | 116 | 9 | 2 | **105** |
| Same stat block | 16 | 3 | 0 | **13** |
| Made on the same page | 8 | 3 | 1 | **4** |
| Shares a name word | 11 | 7 | 0 | **4** |
| Shares a name word, has a fighter's stat block, not friendly | 4 | 4 | 0 | 0 |
| **The rule:** as above, not the same name, not beaten before | 2 | 2 | 0 | 0 |

Of the 7 companions the rule finds 2. It misses the 4 bands and one man with the same name as the foe. It also leaves out both doubles.

**More chances for harm.** Four hits prove little, so the sign was tried on every two people who ever stood together in a saved story: 1,404 pairs where the other is not hostile. It picks 29 different cases, and both readers judged them:

| | With them | Bystander | The same person made twice | Gave up |
|---|---|---|---|---|
| Shares a word, fighter, not friendly | 19 | **0** | 8 | 1, and 1 where they differ |
| And not the same name | 14 | **0** | 2 | 1 |

That is why the rule has its last two parts. The one who gave up was still in a running fight. Once a fight ends, `PaidFoes` holds such a foe.

Limits: the rule was made on these scenes. Bots wrote nearly all the lines. The stories before #360 have no `PaidFoes`, so that part is not measured.

## Three ways in, and what each would do

**From the start.** Each of the two fights played 1,000 times from the saved page. Every hero strikes the first foe with the weapon in hand:

| Fight | Party falls today | With the companion |
|---|---|---|
| Tide-Caller Leader, and the scout | 7% | **50%** |
| Scavengers, and their leader | 75% | **99.8%** |

Nobody flees, heals or casts in these, so real play does better. Both fights come to 550 XP with the companion, against a budget of 200. A cap at the budget would leave out both, and the rule would do nothing.

**When a round ends, everybody hostile who is there.** This guesses at nobody, but the state is wrong more often than right. In saved runs 4 people came hostile into a running fight and stood beside it. **3 of the 4 are doubles** of a wolf or a skulker already fighting; the pages show one. Only the Second Guard is a newcomer. With equal names left out, this step would serve him alone.

**Only when a hero strikes them.** The companion is offered as a target and joins once struck. That is the player's choice, and it would let the hero reach the scout on pages 18 and 20. But on pages 21 to 23 the player wrote no blow and the orders made one ("turns his attention to the scout"). Those blows would now fall on the scout and bring him in. It is the fault that sank `rule.patch`.

## Advice

| | Saved fights it helps | What it costs |
|---|---|---|
| From the start | 2 of 806 | Both fights much harder than the budget allows |
| When a round ends, no equal names | 1 | Joining, never played, with its tests |
| When struck | 2 | The same joining, a wider target list, and blows nobody wrote |

**Leave it.** The fault is real and lasts a whole fight, but it is rare, and each cure rests on state that is not good enough: people made twice (#493), bands kept as one person, blows written by nobody (#509).

**What would reopen it:** a player meets it again, or #493 is cured. Then "when a round ends" comes first, being the only one that needs no guess.

## Marks, if it is taken up

No model:

1. A fresh writer, who has not seen the rule, makes 40 casts: a struck foe and one other, with names, stat blocks and attitudes. 20 are companions, 20 are not (victims, rivals, a guard and a drunk who share a word). Wrongly taken for a companion: at most 1 of 20. Companions found: reported only.
2. Replayed over all saved fights, nobody joins who has the name of one already in it, and nobody who was beaten before. Each joins once and takes turns; the fight is not won while one stands; at most 8 fight; broken invariants 0.
3. A round is played with a blow and with a hold aimed at somebody offered from outside. Neither is refused, and the round is told in the right order.
4. The two fights above, 1,000 times: the party falls at most 10 points more often than today.
5. A fight with nobody to join or offer keeps its dice, orders and pages. Both cassettes replay unchanged.

With the model, its length to be asked for first:

6. The scout pages asked again, 3 times each. On 18 and 20 his act goes to him in at least 5 of 6. On 21 to 23, where no blow is written, he is struck in at most 2 of 9.

## Files

`spikes/named-foe-533/`: `band.fsx` (the count, the rules, the 1,000 fights), `pairs.fsx` (every two people), `band-reader.md` (the brief), `band-labels.tsv`, `pairs-labels.tsv`.
