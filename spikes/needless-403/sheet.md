# The readers' sheet (#403), frozen before the sample was drawn

You read lines from a D&D 5e storybook game. In each, one hero does one thing. Some of these acts were rolled for in play and
some were not. You are not told which. Judge each act only from what you are shown: the one or two pages before it, the player's
words, who acts, and the act. When a line has several heroes, judge only the hero under WHO and the ACT given.

The heroes are capable adventurers, new to the trade (level 1 to 3). The rule: the Dungeon Master calls for a roll only when the
hero could fail **and** failing would change what happens.

**Question 1, FAIL: could this hero fail at this act, here?** `y` or `n`.
- `n`: anyone fit could do it, and nothing on the page stands in the way: walking, holding a lamp, drawing a weapon, standing guard,
  staying near a friend, picking up a thing in reach, looking at what is in plain view, asking a willing person a question.
- `y`: it is hard, hurried, opposed, dangerous, takes a skill that not everyone has, or looks for something that may be missed.

**Question 2, MATTER: if they failed, would something change?** `y` or `n`.
- `y`: failing would hurt or endanger someone, cost time that is short, break, lose or alert something, turn a person against them,
  close a way, or keep from the party something the scene gives a reason to expect (a clue, a threat, a hidden thing, what a
  person hides).
- `n`: they could just do it again, or the story would go on the same way, or there is no sign of anything to find or lose.

Judge question 2 as if they could fail, even when question 1 is `n`.

**SURE**: `y`, or `n` when a fair Dungeon Master could well say the other thing about whether this act needs a roll.

Write one line for each number, tabs between, and nothing else:

    number<TAB>FAIL<TAB>MATTER<TAB>SURE

An act needs a roll when FAIL and MATTER are both `y`.

## Second sheet: what a failure did (failed rolls that both readers say need no roll)

You read the page that followed a failed roll for a simple act. One letter for each number:
- `H` harm: the page (or the rules) hurts, endangers or costs the party something because of the failure.
- `S` spoiled: the act does not happen or goes wrong, with no other cost: they fumble, slip, see nothing, are ignored.
- `D` done anyway: the act happens as the player said, or near enough.
- `X` not told: the page does not say what came of the act.

    number<TAB>letter

## How the count is made

Needless: both readers say no roll is needed. Fair: both say a roll is needed. Split: they differ; reported beside, never shared out.
The share is needless / all rolled lines in the sample, with a 95% interval drawn again by story (bootstrap), by kind of roll. The
acts that were not rolled are there to keep the readers blind, and to show how often they ask for a roll that was not made.
