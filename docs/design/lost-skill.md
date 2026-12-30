# A plain check gets its lost skill back (#351)

The third try. The first two changed what the Interpreter may write (`plain-check-name.md`, `one-check-list.md`). The first took the plain check from raw
force, the second brought needless rolls. This one leaves the Interpreter alone and asks one closed question about a check that it has written.

## 1. How often now

`spikes/guards-492/checks.fsx`, runs since 27 December, each line once: of 13 reasons that open with Athletics or Acrobatics, 7 came back as a plain
ability (5 of 11, 2 of 2). It is as common as before.

## 2. The rule

- **When:** a member's plain Strength or Dexterity check outside a fight that will be rolled, and only if Athletics (or Acrobatics) would change this hero's roll
  (`Mechanics.mayLoseSkill`). Nothing is lost for a hero without the training, so nothing is asked.
- **The question** (`skillcheck`): does the hero's own part call on that skill? The act and the check's reason are given. YES at 0.8 in both orders gives
  the skill. Not sure, or a failed call, leaves the check as it was.
- **Where:** before the stored difficulties (`Obstacles.settle`), which are kept by the kind of check.
- No roll is added or taken away, and no difficulty changes. The most it can do wrongly is to add a trained hero's bonus.
- No prompt or schema of the Interpreter changes. Both cassettes replay as they are.
- **Not covered:** a check in a fight (8 of the 299 plain checks counted), a contest, and a plain check that lost Stealth or Sleight of Hand.

## 3. Marks, written before any run

The wording is tried on the plain checks of saved pages. Then `spikes/skill-351/blind.tsv`, unread until now, is asked once, without the lines that need no roll
(this rule cannot make one). The Interpreter answers each line as in play; the question is then put about the hero's check, whatever kind was written.

| | Mark | Needed |
|---|---|---|
| 1 | The question on Athletics and Acrobatics lines: yes | at least 7 in 10 |
| 2 | The question on raw force: yes | at most 1 in 10 |
| 3 | In effect, lines of mark 1 that end with the right skill | more than the Interpreter's own |

## 4. Results (30 December)

Wording as first written; the saved checks changed nothing in it (249 asked, 84 yes: climbs, swims, leaps, holding on in the surf).

| | Mark | Result |
|---|---|---|
| 1 | yes on Athletics and Acrobatics lines | **39 of 41** |
| 2 | yes on raw force | **0 of 27** |
| 3 | right skill in effect | **37 of 41**, the Interpreter alone 31 |

Not mended: two climbs written as plain Dexterity (play asks those about Acrobatics), two the question missed, and six of the 27 lines of raw force that the
Interpreter itself wrote as Athletics. The blind set is spent.
