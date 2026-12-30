# Whose is it? (#582)

"Bram passes the torch to Mira" is often written as a torch *made* for Mira. Then there are two. A pattern of verbs over the player's words (`FoundTwice.letsGo`) found
such lines. It took three rounds of mending, and each round broke other lines. A closed question was to replace it.

**Status (30 Dec): the question failed mark 3, so it is not in. The pattern is now two short ones with the plainest verbs, and the misses are accepted.**

## What the saved runs show

`spikes/whose-582/count.fsx`, no model: an answer makes a thing of the same name as the only one that a hero here holds, not on a page where the party moves or pays.

| | |
|---|---|
| Pages | 87,688 |
| The case comes up | 48 (1 in 1,800); 44 different |
| The hero's own, by our labels | 16: slipped from a hand, thrown, fallen, lowered to a friend |
| Another | 24: mostly a stranger's dagger |
| The page does not say | 4 |
| The long pattern fired | 3 (the short one: 2) |

The player's words seldom tell it; the page does. So a longer list of verbs could never have found most of them.

## The question, tried and not in

- **When:** `FoundTwice.ownAnew`, by code from the log and the orders. Not on a fight's round page, as before.
- **The question** (`OwnPrompts`): it reads the player's line, the beat with the person's reply, and the two things. OWN or OTHER, in both orders. It is the hero's own only
  with 0.9 in both; the second order is asked only when the first says so.
- **What code would do:** as with the pattern. The order to make it becomes a handing over of the hero's own, or goes when the answer moves the hero's too.
- **In doubt** the made one stands beside it, as the answer wrote it.

## Marks, frozen before the question was put to a model

Practice: `practice.json` (the lines of the last three rounds of readers; 9 own, 10 another) and `saved.json` (our labels of the 44 saved pages). At most two wordings.
Blind: `blind.json`, 30 and 30, by an author who saw neither the pattern nor the practice lines; run once.

1. Blind, another: at least 29 of 30 left alone. Taking a hero's own thing for a stranger's is the worse fault.
2. Blind, the hero's own: at least 24 of 30 found.
3. Saved pages, with the final wording: at most 1 of the 24 taken, and at least 12 of the 16 found.

All three hold: the pattern goes out whole. Else: only the plainest verbs stay, and the misses are accepted.

## Results (30 Dec; one wording, eval mode)

| | The hero's own found | Another left alone |
|---|---|---|
| Saved pages (`20261230-220421-582-whose-saved`) | **8 of 16: mark 3 fails** (12 needed) | 24 of 24 |
| Practice lines (`20261230-220342-582-whose-practice`) | 2 of 9 | 10 of 10 |

- It took nothing wrongly, but it was seldom sure: "Bram hands Mira the torch back" got 0.28.
- A lower bar would look better on these pages. That is choosing the bar on what it scores, for a case of 1 page in 1,800, so it was not done.
- **The blind lines were not put to the model.** All three marks had to hold. `blind.json` is unread and unspent. The question's code is in commit `539c4b110`.

## What is in

`FoundTwice.letsGo`: the hero's name or the player's "I" or "we", then a verb, then the thing as their own: "I" with "my", "Bram" with "his", "her" or "their", and the thing's
name just after. For a thing that somebody has: gives, hands, lends, passes. For one that lies there: leaves, drops, throws, puts, sets or lays down.

A reader found that a looser form took the hero's own for another's: "I hand Mira the torch from the wall", "Bram gives Mira the bandit's dagger", "I throw his dagger into the river".
So it must be said to be their own.

**Missed, and accepted:** "passes the torch to Mira", "gives Mira his torch" (it may be hers), "leaves the torch on the table", "sets his torch down", "nods and leaves his torch", "his old torch",
and all that only the page tells. There the hero has one and another is there.
