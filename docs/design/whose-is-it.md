# Whose is it? (#582)

"Bram passes the torch to Mira" is often written as a torch *made* for Mira. Then there are two. A pattern of verbs over the player's words (`FoundTwice.letsGo`) found
such lines. It took three rounds of mending, and each round broke other lines. This replaces it.

## What the saved runs show

`spikes/whose-582/count.fsx`, no model: an answer makes a thing of the same name as the only one that a hero here holds, not on a page where the party moves or pays.

| | |
|---|---|
| Pages | 87,688 |
| The case comes up | 48 (1 in 1,800); 44 different |
| The hero's own, by our labels | 16: slipped from a hand, thrown, fallen, lowered to a friend |
| Another | 24: mostly a stranger's dagger |
| The page does not say | 4 |
| The pattern fired | 3 |

The player's words seldom tell it; the page does. So a longer list of verbs could never have found most of them.

## How it works

- **When:** `FoundTwice.ownAnew`, by code from the log and the orders. Not on a fight's round page, as before.
- **The question** (`OwnPrompts`): it reads the player's line, the beat with the person's reply, and the two things. OWN or OTHER, in both orders. It is the hero's own only
  with 0.9 in both; the second order is asked only when the first says so.
- **What code does:** as before. The order to make it becomes a handing over of the hero's own, or goes when the answer moves the hero's too.
- **In doubt** the made one stands beside it, as the answer wrote it.

## Marks, frozen before the question was put to a model

Practice: `practice.json` (the lines of the last three rounds of readers; 9 own, 10 another) and `saved.json` (our labels of the 44 saved pages). At most two wordings.
Blind: `blind.json`, 30 and 30, by an author who saw neither the pattern nor the practice lines; run once.

1. Blind, another: at least 29 of 30 left alone. Taking a hero's own thing for a stranger's is the worse fault.
2. Blind, the hero's own: at least 24 of 30 found.
3. Saved pages, with the final wording: at most 1 of the 24 taken, and at least 12 of the 16 found.

All three hold: the pattern goes out whole. Else: only the plainest verbs stay, and the misses are accepted.
