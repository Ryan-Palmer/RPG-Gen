# A foe's companion stands by for the whole fight (#533)

27 December. Follows `named-foe.md`, whose question is parked. A count and a rule on paper. No model played, nothing in the app has changed.

**In short:** code can tell a companion from a bystander with one narrow sign, and it named no bystander in any test. But it fits only 2 of 806 saved fights, and in both the companion makes the fight almost hopeless. So do not add them from the start. Let the player aim at them, and let anybody hostile join when a round ends.

## What code can see

| Sign | In saved fights |
|---|---|
| Faction, kin, master (the web of ties) | Joins nobody: no tie in any of the 116 scenes |
| Made on the same page after the opening | Known, but a victim is often made with the attacker |
| Same stat block | Known; most are two commoners with nothing in common |
| A word of the name shared ("Tide-Caller") | The best single sign |
| "Said to stand with them" | Only in the page's text; no field holds it |
| Beaten in an earlier fight | Yes, `World.PaidFoes` |

## The count

806 different fight starts. In 162 somebody alive and not of the party stands outside: 206 people, 116 different scenes. Two blind readers judged each scene from the pages alone: is this person plainly with the foes? They agree on 113. They are the same model with the same brief.

**9 are with the foes by both readers, 2 by one, 105 by neither** (fishermen, messengers, victims, friends).

| Who would be drawn in | Picked | Both say with them | One says so | Neither |
|---|---|---|---|---|
| Everybody there | 116 | 9 | 2 | **105** |
| Same stat block | 16 | 3 | 0 | **13** |
| Made on the same page | 8 | 3 | 1 | **4** |
| Shares a name word | 11 | 7 | 0 | **4** |
| Shares a name word, has a fighter's stat block, not friendly | 4 | 4 | 0 | 0 |
| **The rule:** as above, not the same name, not beaten before | 2 | 2 | 0 | 0 |

The rule misses 7 of the 9. Four are a whole band kept as one commoner ("The Guild of Scales"), one is friendly, and two have the same name as the foe.

**More chances for harm.** Four hits prove little, so the sign was tried on every two people who ever stood together in a saved story: 1,404 pairs where the other is not hostile. It picks 29 different cases, and both readers judged them:

| | With them | Bystander | The same person made twice | Gave up |
|---|---|---|---|---|
| Shares a word, fighter, not friendly | 19 | **0** | 8 | 1, and 1 where they differ |
| And not the same name | 14 | **0** | 2 | 1 |

That is why the rule has its last two parts. The one who gave up was still in a running fight. Once a fight ends, `PaidFoes` holds such a foe.

Limits: the rule was made on these scenes. Bots wrote nearly all the lines. The stories before #360 have no `PaidFoes`, so that part is not measured.

## From the start, or when the round ends?

Each of the two fights played 1,000 times from the saved page, every hero striking the first foe:

| Fight | Party falls today | With the companion from the start |
|---|---|---|
| Tide-Caller Leader, and the scout | 61% | **97%** |
| Scavengers, and their leader | 99% | 100% |

Plain swinging is close to the worst case: nobody flees, heals or casts. Even so, both fights are over the encounter budget with the companion (550 XP each, against 200). A cap at the budget would leave out both, and the rule would do nothing.

## Proposal: two small steps, no question

1. **Anybody hostile who is here joins when the round ends**, with their own initiative (`Initiative.join`, which nothing calls today). It guesses at nobody. In saved runs 4 people came hostile into a running fight and stood beside it for 18 pages in all. The budget has already passed them.
2. **A companion by the rule is offered as a target** in the fight's orders, beside the foes. They stay out until a hero strikes them. A blow already turns its target hostile, so step 1 then brings them in.

On the five pages the scout could then be chosen from page 18 on. The player decides whether to fight two. A wrong guess costs one more name in a list and makes nobody an enemy.

Not covered: a hold does not turn its target hostile, so a scout who is only pinned stays out of the order. A companion does not come to the leader's help unasked.

**Is it worth it?** By this count step 1 touches 4 people and step 2 touches 2 fights, in all saved runs. Step 1 mends a plain gap and is small. Step 2 is only worth it on top of step 1.

## Marks, before any code

No model:

1. A fresh writer, who has not seen the rule, makes 40 casts: a struck foe and one other, with names, stat blocks and attitudes; 20 companions, 20 not (victims, rivals, a guard and a drunk who share a word). Offered wrongly: at most 2 of 20. Companions found: reported only.
2. Replayed over all saved fights, step 1 adds only people who are hostile and there. Each joins once, takes turns, and a fight is never won while one of them stands. The party's size and the foes stay within 8. Broken invariants: 0.
3. Every fight in which nobody joins and nobody is offered gives the same dice, orders and pages as before. Both cassettes replay unchanged.

With the model, its length to be asked for first:

4. The five scout pages asked again, 3 times each, with the scout offered: his act goes to him on at least 12 of 15, and the other hero's act on the leader stays there on at least 14 of 15.

## Files

`spikes/named-foe-533/`: `band.fsx` (the count, the rules, the 1,000 fights), `pairs.fsx` (every two people), `band-reader.md` (the brief), `band-labels.tsv`, `pairs-labels.tsv`.
