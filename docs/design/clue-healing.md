# Clues that heal themselves (#486): parked on 25 December

**Parked, and not in v2.** The code, the scripts, the sheets and the readers' answers are on the branch `claude/heal-clues-486` only. The clue in new words failed its test (section 5); the redesign that
followed is `clue-facts.md`, parked too. What follows is the design as it was built and tested there.

25 December 2026, on v2 `80a0ee99`. Ryan asked for it in so many words. The longer paper (`clues-heal.md`) and the parked lead, journal
line and map ring are on `claude/clue-lead-486`.

**The rule: a clue that waits, whose holder could give it once and now cannot, moves to somebody or something else, in new words. The player never sees it move.**

Record: no lead stands on v2's own places. Two blind readers put act 1's event at the place its plan needs in 17 of 30 saved plans (bar 24): **failed**.

## 1. Where the clues are

Only the notebook's clues can be found (`Notebook.cluesOnOffer`), whoever wrote them: the act's plan or the plotter. So the rule lives there, not in the arc.

Saved eval stories, three sample worlds told many times (`spikes/heal-486/count.fsx` on the branch): 3,052 stories, 8,021 clues that waited, 1,585 held by a person or a thing.
A holder was lost while its clue waited for **13 clues in 11 stories**: 11 things destroyed, 1 person dead, 1 turned hostile. (An earlier count said none: it read
the act's plan, not the notebook.)

**Read, all 13** (`spikes/heal-486/read.fsx` on the branch): the destroyed things are mostly the party's own (a spellbook in the canal, a dropped shield), and the clue's words do not
speak of them ("a prayer parchment floats in a puddle"). For those, "anywhere" already works. What breaks is a clue that a person tells ("a crew member whispers").

| The holder is | Today |
|---|---|
| dead, destroyed, no longer in the world | The clue can turn up anywhere, in its old words |
| hostile | Still offered when they are near, as if they would talk |
| fled | Waits with them, or until the whole secret is out of reach for six pages |

## 2. Lost

- A person: dead, not in the world, hostile, or tagged `fled` (`Aftermath`: they stay gone). A thing: destroyed, or not in the world. A place is never lost.
- **Only when they could give it before**: on an earlier page the clue was in the notebook or in the act's plan, and its holder was not lost. The plotter put 93
  clues on people who were enemies already; those stay where they are.
- **Not the party's own things**: the clue on a hero's lost spellbook is not about the book, and "anywhere" serves it better than one new place. That was 11 of the 13.
- Not lost: somebody left behind, a captive, a stolen thing. The party can go after them.
- Not healed: a clue already found, an earned or parked secret, the secret of a beat that is over or lost.
- No model is asked.

## 3. Who can carry it now

Code lists at most eight, each with a reason. Then the model picks one and writes the clue.

1. **What is left of the holder**: a thing that the dead carried, the place where they fell, or the thing's last place. The dead say nothing, but the body may show it.
2. **People** the players have met: alive, not hostile, not fled, not of the party.
3. **Places** the players know, where the party has not been since the secret was written.

No other things: the plotter's clues on things sit on the party's own gear, and that serves nobody.

**Never**, for 2 and 3: a holder of another clue of the same secret, and **anybody the party has dealt with since the secret was written**: with the party on a page whose player's words,
beat or narration name them. A page does not record what somebody was asked, so any dealing counts. That refuses too many, but no clue goes to somebody who has already
said they know nothing. What is left of the holder is free of this rule: the party is nearly always there when somebody falls.

Nobody on the list: nothing moves, all is as today, and the next page tries again.

## 4. The move

- After a turn page, behind the picture, once the page's own finds are marked. At most one clue. Not in a fight or outside the plot.
- One call, only when a clue is lost. Tests show that a story without a loss asks for nothing; a green replay alone would not, since a failed call is only noted.
- The request: the secret, the old clue, what became of its holder, the other clues, each carrier with its reason, and what the last pages said.
- **Code refuses**: a carrier not on the list, no words or too many, the old words again. One retry. Then nothing moves; the next page tries again, for three pages from the loss.
- **Whether the words contradict a page, or let the lost holder speak, code cannot see.** The readers judge it, with a bar of its own (section 5).
- The clue is replaced in its own place, and keeps the words that it replaces (`Was`), so that the act's plan does not put the old one back.
- It is recorded in the page's own notebook, as every change of it is.

## 5. The test

**A. By code, no GPU** (`spikes/heal-486/plant.fsx` on the branch, 25 Dec): passed.

- As played: it asks in 1 of 3,052 stories, and never about a holder who is not lost.
- Planted: 4,034 losses. No carrier against the rule, looked up again by the script itself (places since, people named on a page since).
- `compass` and `skirmish` replay as before. They hold no plot step, so they need no new recording.

| Planted | Losses | Somebody or something can carry it |
|---|---|---|
| dead | 871 | 854 |
| hostile, or fled | 871 each | 362 each |
| destroyed | 1,421 | 711 (the party's own things are left alone) |

**Weak spot: enemies and runaways.** They leave nothing behind. The rule already offers anybody the party knows and any place it knows, whether they had to do with the foe
or not, if the party has not dealt with them since. It still finds nobody in more than half of the cases, and then all is as today. On every page where a holder could
turn hostile and nobody could take the clue (1,217, `spikes/heal-486/nobody.fsx` on the branch):

| What the world still had | Pages |
|---|---|
| somebody the party has met, but has dealt with since, or who is behind the act or holds another clue of it | 397 |
| a known place not visited since, which holds another clue of it | 84 |
| somebody the party has not met | 207 |
| a place the party does not know of | 447 |
| none of these | 378 |

A page can count in more than one row. People and places the party does not know yet are not offered: a later choice, if play shows the need.

**B. The words, with the model** (`spikes/heal-486/ask.fsx` on the branch). The saved runs hold only the three sample worlds, so the openings of worlds by a fresh author are used, one
case a world. A page written by code loses the holder: dead, hostile, destroyed and fled in turn. The real step moves the clue. One draw a case.

The holder is lost in front of the party. All the act's clues that have a holder are in the notebook at once, which play does one beat at a time.

Two blind readers judge each item (`spikes/heal-486/reader.md` on the branch). Six items among them are wrong on purpose, on openings of the sample worlds.

Marks, frozen 25 Dec before any run. They were frozen once before that day and changed, still with no run: the first form called a body that shows the clue a fault, and
took its wrong items from the real ones. For 24 cases (another number: the same shares, rounded up for "at least", down for "at most"):

1. At least 20 of 24 are good for **both** readers.
2. Against a page, or told by somebody lost (question C): at most 1 of 24 for either reader.
3. Code gives up (nothing moved after the retry) at most 2 times of 24.
4. Each reader refuses at least 5 of the 6 wrong items. If one does not, one new reader reads in their place, once; if that fails too, test B is not decided.

Reported by kind as well. On saved openings two cases in three are a dead holder, and most have one carrier only. So a pass says little about enemies and runaways, or about
whom the model picks.

**Result, 25 Dec: failed.** About 33 GPU minutes. The time for openings ran out at 23 cases (57 of the 75 worlds, n01 to n57, now spent). The marks for 23 were worked out from
the shares before the readers answered. Sheet, key, answers and log: `spikes/heal-486/test-b/` on the branch.

| Mark, for 23 cases | Result | |
|---|---|---|
| 1. At least 20 good for both readers | 9 | failed |
| 2. Question C: 0 | 0 and 0 | passed |
| 3. Code gives up at most once | once | passed |
| 4. At least 5 of the 6 wrong items refused | 6 and 6 | passed |

- By kind: dead 6 of 15 (one of them was not moved, which counts as not good), fled 2 of 5, destroyed 1 of 3.
- The faults of the 13 other clues that were moved: 8 state the secret outright, 8 lose the old clue's point (3 do both). One of them is also at a place that could not show it.
- The two readers are the same model and gave the same 28 rows of answers. Count them as one reading, not two.

Seen in the sheet after the reading, so not a finding of the test:

- Many of the act plan's secrets are a sight or a sound of the scene ("the rhythmic slapping of oars against the canal walls"), not a thing to know. A new clue near them
  easily says them again. Some old clues did so too: one had the secret's exact words.
- The good ones for a dead holder mostly keep the old clue's words and only change where it is.
- To leave the secret out of the request is the clear thing to try, but it cannot be enough alone. If it mended all 8 clues that state the secret, their other faults too,
  the count would be 17 of 23. If it mended only those with no other fault, 14.
- All 13 faulty clues that were moved had one carrier only; the two cases with two carriers were good. So the fault is in the words for a forced holder, not in whom the model
  picks. The step cannot answer "nobody fits".
- The clue that was not moved was refused because it kept the old words, but most good ones keep nearly all of them. That check may be too strict.

**For a later test.** These 23 cases are read, so they can only serve to tune. The 18 worlds left (n58 to n75) would give about 7 cases, too few for a gate: it needs new worlds,
and readers that really differ.
