# Acts meant for the second foe fall on the leader (#533)

25 December. A trace, a count, one rule tried on paper and dropped, and a proposal for one question. No model played, nothing in the app has changed.

**Parked 27 December:** no question to the model for 14 acts. The cause, that nobody can join a running fight, goes on in `foes-companions.md`.

**27 December, second look: no rule in code to build.** Where the words name or number a foe in the fight, the act already falls on that one. See the last section.

**In short:** the scout was never in the fight, and the orders call can only choose from those who are. Code can find the person the words name. It cannot tell a hold from a rescue, or a blow from "turns his attention to". So it needs a question.

## The five pages

`20261225-194409-435-last-compass-1`, `compass-long/2`, pages 18 and 20 to 23.

| Place | What happens there |
|---|---|
| Start of the fight, page 16 | **The cause.** The hero strikes the leader. A fight takes in those struck and those already hostile. The scout, made with the leader on page 12, is neither, so he stays out for good |
| Reading of the words | Right about the person: each order's own words say "the scout" |
| Target of the order | Forced. The list offered to the model holds one id, the leader. The saved raw answers already have him, and no later check moved one |
| Core | Plays the order as given: blows and a hold on the leader |
| Page | Follows the words, so it tells of a scout who is pinned and hit. The state knows nothing of it |

Nothing brings anybody into a running fight today. `Initiative.join` and the event `CombatantJoined` exist, but no code calls them.

## How often

3,099 different aimed acts of heroes on round pages, in all saved runs that load; 1,032 of them with two or more foes in the fight. Counted: the order's words say more of another person's name than of the target's.

| The words name | Acts | Different lines |
|---|---|---|
| Another foe **in** the fight | 4 | 2 |
| Somebody here **outside** the fight | 26 | 21, in 10 scenes |

Two blind readers judged the 23 lines and agree on 22 for whom, and on 22 for how (`labels.tsv`). They are the same model with the same brief.

| Whom the player means, both readers | Lines |
|---|---|
| Somebody outside the fight, while the game rolls against a foe in it | **14** |
| Another foe in the fight than the one struck | 1 |
| The foe that the game chose | 1 |
| A hero, or nobody | 3 |
| Unclear | 3 |
| The readers differ | 1 |

What the hero does to the 14: 6 holds or shoves, 1 blow, 2 rescues, 4 where **no blow is told** ("turns his attention to the scout"), and 1 on which the readers differ.

Limits: the count sees names only. A foe who is only described is not found; #526 had readers for that in a fight, and 115 of 116 real blows fell on the one meant. An act with no target is not counted. Bots wrote nearly all the lines.

## The rule that was tried

`rule.patch`: an order whose words, and the player's, name one person outside the fight goes to that person. A shove or hold needs a hostile verb before the name. Somebody attacked turns hostile and joins the fight with their own initiative.

It moves 12 of the 23 lines, and all 12 go to the person whom both readers named. It is dropped all the same:

- **It cannot see how.** One of the 5 moved holds is a rescue: "grabs the traveler by the cloak to pull him behind a rock". Won, it could leave him grappled by the hero who saves him.
- **It makes enemies without a blow.** Of the 7 moved attacks, both readers see no blow in 4 and differ on 1. Today that invented blow hits somebody who is a foe already. Moved, it turns a bystander into one.
- **It was written after reading these lines**, so 12 of 12 is no proof. The joining was built but no round was played with it.

## Proposal: one closed question

**When:** in a fight, a hero's order whose words name one person who is here and outside the fight. That is 26 of 3,099 acts, so almost no page pays for it.

**The question:** by the player's words, what does the hero do to this person? Asked in both orders; two different answers count as no answer.

| Answer | What code does |
|---|---|
| Strikes or shoots them | The attack goes to them; they turn hostile and join the fight |
| Holds, shoves or robs them | The contest goes to them; they turn hostile and join |
| Helps or protects them | No roll against the foe; the act is told |
| None of these, or no answer | The order stays as it is today |

The last row leaves the 4 lines with no blow as they are: a blow at the foe that nobody wrote. That is a fault of its own, near #509, and this question should not try to cure it.

**On the five pages** that would send 18 and 20 to the scout. From 18 on he is in the fight and in the list, so the model can choose him on 20 to 23.

**The test:** a fresh writer, who has not seen the rule or these lines, writes about 40 fight lines, a third of them rescues or bystanders who are only mentioned. Marks to commit before the run:

1. No rescued or merely mentioned person is made an enemy.
2. At least 8 in 10 of the real blows and holds go to the person meant.
3. A round is played for each moved order: the person joins once, takes turns, the state is sound, and the fight is not won around them.

It needs GPU time, to be asked for with its length once the set exists.

**The other choice** is to leave it: 14 lines in all saved runs. For it speaks that the fault is rare. Against it, when it strikes it stays for the whole fight, and the page and the state tell two stories.

## Files

`spikes/named-foe-533/`: `count.fsx` (the count and the readers' sheet), `reader.md` (their brief), `labels.tsv` (their answers), `rule.patch` (the rule, the joining, and the replay added to `count.fsx`).

## Second look: do the words settle it? (27 December, v2 5d850e9f2)

Asked: where is the target chosen, and is there a rule in code for acts whose words name or number the foe? The first count could not see three things: number words, acts with no target of their own, and foes who had left the fight. No model.

**Where a foe is chosen in a fight**

| Place | Which acts | How |
|---|---|---|
| The orders call | Blows, holds, spells | Picks an id from a list that holds only the foes who still stand |
| `Edges.aimedAt` | Checks that may win an edge ("distract him") | The foe whose name the act's words say the most of; if none, the nearest. The edge question itself never picks a foe |
| `AttackChoice` | None in a fight | Its question is asked outside a fight only. In a fight it settles the weapon, not the target |

**The count.** The first count run again: 3,360 acts now, 261 more than before, and **no new line** (4 acts name another foe in the fight, 26 somebody outside it, as before). Then `numbered.fsx`: 1,200 different acts that fall on a foe while two or more stand, checks included.

| What the words say | Acts | Falls on the wrong foe |
|---|---|---|
| The act's words name another standing foe more than the one it falls on | 0 | 0 |
| Foes of one name, and the act says first, second or third | 24 | 0: always the id made in that order |
| Foes of one name, and only the player's line has the number | 5 lines that number the hero's own foe | 1: a check, "ward off the second smuggler", counted for the first |
| Foes of one name, no number for this hero | the rest of 117 | The words do not say |
| A check that names nobody | 105 | None found: they rise, look round, pray, untie a boat, or act on the whole pack |
| An attack that names nobody, foes of different names | 26 lines | None found but one: the third kind, below |

The last two rows, and the 5 lines, are my own reading, not blind.

**A third kind, new:** the words name a foe who **stands no more**, and the blow falls on one who does (`gone.fsx`): 6 acts, 3 lines. On 2 lines the foe named is dead, on 1 he has given up. The cause is the same as for the scout: he is not in the list, so another is forced.

**So:**

- **A rule for words that name or number a foe in the fight has nothing to mend:** 1 act in 1,200, a check from before edges existed.
- **What is left of the ticket is people outside the fight,** as on its five pages. There the words do name the person, but on none of the 21 lines was anybody named hostile (indifferent or friendly, all). So sending the act to them makes an enemy, and names cannot tell a hold from a rescue. That rule was tried above and dropped.
- **#509's strike question does not reopen it.** It would settle blows, and only 1 of the 14 lines is a blow by both readers.
- Nothing in v2 brings anybody into a running fight yet.

**Advice: close #533.** The marks for joining, if a player meets it again, are in `foes-companions.md`. The third kind could get a rule of its own (a blow at a dead foe by name is refused, not moved), but 3 lines do not call for one now.

New files: `numbered.fsx`, `gone.fsx`.
