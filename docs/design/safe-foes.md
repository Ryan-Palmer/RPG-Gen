# A foe in a safe place can threaten the party (#575)

28 December. Ryan: "Yes, enemies can". Only a foe who is already there; nobody new comes to a safe place to attack. Part of #383.

## 1. Where "safe" keeps a danger still

"Safe" in the code is one test, `World.isCalm`: the place is judged safe, or the party is at a job that it took (#334).

| Where | What it does | Now |
|---|---|---|
| `Dangers.stands` (a danger goes on, strikes) | none in a calm place | **changed:** goes on in a safe place, for a foe who was there before the page |
| `Dangers.mayBegin`, for the question about a page | none in a calm place | **changed:** a foe who was there before the page is asked about; one next door whom the page names is not brought |
| `Dangers.attack` (who joins the fight) | all foes there | **changed:** in a safe place nobody who came on that page |
| `Road.travel` (a threat put on the road) | `mayBegin` | stays: brings nobody to a safe place |
| A job's own place | calm | stays: nothing presses at a job. Ryan was asked about safe places, so this is not decided |
| `StoryArc.waits`, `drift` and `pressing` (the plan's push, the count of pages without progress) | silent in a calm place | stays |
| `Aftermath`, `Dangers.wayOff` (where a foe goes) | not to a safe place if there is another way | stays |
| A rest | a long rest ends the danger without a strike, wherever it is | stays |

**What follows by itself, as in any other place:** while such a danger is in play no event is put on top of it, and the way to a place near by may need a roll. After it, the foe gives way in words (#570).

**The three cares of the ticket.** Rest: above. Traders and bystanders: only a Hostile one can be a danger, and only the Hostile join the fight; the story's own people never do. A foe whom the log keeps after they have gone (`left-out.md`):
the page itself must show them threatening, so an absent one is asked about and not made a danger.

## 2. The set

Of the saved stories since 1 December this build may ask the question on 87 pages in a safe place, in 11 stories. 10 of the beginnings are unseen, each with its own foe (4 commoners, 3 bandits, 2 zombies, 1 guard): `evals/scenarios/safe-foes`.
It is rare, and the set is small.

`spikes/safe-foes-575/cut.fsx` cuts them without showing them; nobody has read them. The Toll-Keepers' 14 pages, every `bell-curious` story and the runs of #383 are out.

## 3. Marks, fixed before any run

Head (v2 `d95b8e5be`) and new, side by side from their own build folders, one seed, four turns: `run safe-foes --seeds 1`, 40 pages in each arm, for the 12 GPU minutes allowed.

| | What | Mark |
|---|---|---|
| S1 | Dangers that begin in a safe place, new arm | at least 4; fewer: not judged, the set is too small |
| S2 | Of these, about a foe who was not there before the page | 0 |
| S3 | Pages on which a Hostile foe stands in a safe place with no fight, new against head | at least 25% fewer |
| S4 | Of the dangers that begin, the page really shows that foe threatening (two blind readers, both) | at least 3 in 4 |
| S5 | Strikes though the party had answered the threat (both readers) | 0 |
| S6 | Heroes who die, new against head | no more than 1 more |
| S7 | Failed turns; broken invariants | 0; 0 |

S1 and S3 fail or are not judged: it may still land if S2 and S4 to S7 pass, since Ryan asked for the rule; the page then says that its good is not shown. S2, S4, S5 or S7 fail: it does not land.
