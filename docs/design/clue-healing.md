# Clues that heal themselves (#486)

25 December 2026, on v2 `80a0ee99`. Ryan asked for it in so many words. The longer paper (`docs/design/clues-heal.md`) and the parked lead, journal
line and map ring are on `claude/clue-lead-486`.

**The rule: a clue that waits, whose holder could give it once and now cannot, moves to somebody or something else, in new words. The player never sees it move.**

Record: no lead stands on v2's own places. Two blind readers put act 1's event at the place its plan needs in 17 of 30 saved plans (bar 24): **failed**.

## 1. Where the clues are

Only the notebook's clues can be found (`Notebook.cluesOnOffer`), whoever wrote them: the act's plan or the plotter. So the rule lives there, not in the arc.

Saved eval stories, three sample worlds told many times (`spikes/heal-486/count.fsx`): 3,052 stories, 8,021 clues that waited, 1,585 held by a person or a thing.
A holder was lost while its clue waited for **13 clues in 11 stories**: 11 things destroyed, 1 person dead, 1 turned hostile. (An earlier count said none: it read
the act's plan, not the notebook.)

**Read, all 13** (`spikes/heal-486/read.fsx`): the destroyed things are mostly the party's own (a spellbook in the canal, a dropped shield), and the clue's words do not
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
- Not lost: somebody left behind, a captive, a stolen thing. The party can go after them.
- Not healed: a clue already found, an earned or parked secret, the secret of a beat that is over or lost.
- No model is asked.

## 3. Who can carry it now

Code lists at most eight, each with a reason. Then the model picks one and writes the clue.

1. **What is left of the holder**: a thing that the dead carried, and the place where they fell or the thing was lost.
2. **People** the players have met: alive, not hostile, not fled, not of the party.
3. **Places** the players know, where the party has not been since the secret was written.

No other things: the plotter's clues on things sit on the party's own gear, and that serves nobody.

**Never**, for 2 and 3: a holder of another clue of the same secret, and **anybody the party has dealt with since the secret was written**: with the party on a page whose player's words
or beat name them. A page does not record what somebody was asked, so any dealing counts. That refuses too many, but no clue goes to somebody who has already
said they know nothing. What is left of the holder is free of this rule: the party is nearly always there when somebody falls.

Nobody on the list: nothing moves, all is as today, and the next page tries again.

The list is a closed type, so a hidden piece that nobody has found (#501) can become one more kind of carrier. Nothing is built for it.

## 4. The move

- After a turn page, behind the picture, once the page's own finds are marked. At most one clue. Not in a fight or outside the plot.
- One call, only when a clue is lost. Tests show that a story without a loss asks for nothing; a green replay alone would not, since a failed call is only noted.
- The request: the secret, the old clue, what became of its holder, the other clues, each carrier with its reason, and what the last pages said.
- **Code refuses**: a carrier not on the list, no words or too many, the old words again. One retry. Then nothing moves; the next page tries again, for three pages from the loss.
- **Whether the words contradict a page, or let the lost holder speak, code cannot see.** The readers judge it, with a bar of its own (section 5).
- The clue is replaced in its own place, and keeps the words that it replaces (`Was`), so that the act's plan does not put the old one back.
- It is recorded in the page's own notebook, as every change of it is.

## 5. The test

**A. By code, no GPU.** In every saved story with a waiting clue that a person or a thing holds: the holder dies, turns hostile, flees, or is destroyed. A carrier is
listed, none that the rule forbids, and after the move the clue is on offer at its new holder and nowhere else. A story without a loss folds as before.

**B. The words, with the model.** Clues from varied worlds, not the three samples. A new world has no notebook until it is played, so the minutes include making
the states. Marks and minutes go to the coordinator before a run.
