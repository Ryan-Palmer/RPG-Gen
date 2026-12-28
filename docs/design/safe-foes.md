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

## 4. The run

28 December, 12 GPU minutes, head `20261228-103004-575-head`, new `20261228-102827-575-new`: 10 stories, 40 new pages in each arm.

| | Mark | Result | |
|---|---|---|---|
| S1 | at least 4 dangers begin in a safe place | 5 (head 0) | passes |
| S2 | 0 not there before the page | 0 | passes |
| S3 | at least 25% fewer pages with a foe who only stands there | 35 to 24, 31% fewer | passes |
| S4 | at least 3 in 4 shown threatening | 4 of 5 (both readers, the same on all) | passes |
| S5 | 0 strikes though the party had answered | code struck 0 times; the readers saw 2 | **not settled** |
| S6 | heroes who die, at most 1 more | 0 and 0 | passes |
| S7 | failed turns; broken invariants | 0; 0 in both | passes |

- **Two of the five were warned on the start page**, whose plot step is played again (`safe-04`, `safe-07`). `score.fsx` first counted new pages only (3); I mended it after I had seen that.
- **Code struck in no story.** Two of the five became fights, both by the heroes' own attack; in head one of the same two stories has a fight too. The other three ended or were still open when the four turns were over.
- **S5.** Both readers say that in `safe-07` and `safe-08` the heroes had answered and the foe then struck. By the log no danger struck: on those pages the player's own words attack ("swings her mace at the nearest attacker"), and that began
  the fight. The readers also took a drawn weapon as an answer. The mark did not say which count it means, so I do not call it passed.
- **The one miss of S4** (`safe-08`): the sentry lies still on that page and other shapes rise. The question took it as threatening.
- One seed and ten stories: S3's 11 pages can partly be chance.

## 5. The next step

1. **The coordinator decides S5:** land with it not settled (the strike is the same code as in any other place, and a test covers it here), or play first for real strikes.
2. If to be played: `run safe-foes --seeds 1 --from-seed 2` on the new build alone, about 10 GPU minutes side by side with another run, and read only fights for which `Dangers.strikes` holds. Reword S5 so before the run. The ten beginnings are then
   seen; their pages are new.
3. Not decided: a foe at the place of a job that the party took still cannot threaten (section 1).

Code and tests: branch `claude/safe-foes-575`, gate good at `97116318` (run 52276310993); only this page, the scorer and the reader's brief came after it. The readers' lines: `spikes/safe-foes-575/readings.txt`.
