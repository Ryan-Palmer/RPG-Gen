# A weapon that nobody here has (#582, sheet line fight-11)

31 December. "Mira shoots at the wolf with a sling", and she has none. In both plays of the sheet the order came with no weapon, code played a punch, and
the wolf bit Bram.

## What happens now

`NoSuchWeapon.refuse`, by code, once the player's words are read (`Pipeline.beginStage`), in a fight and outside one:

1. **Nobody else acts:** the player is told in place of a page: "Mira has no sling, only a shortsword. Nothing in your words is played yet. What does
   Mira do?" No turn is spent, however often the line is sent.
2. **Another hero acts, or the words begin with a walk:** the page is played. Her blow is refused, and the badge on the page has the same sentence. In a
   round she does nothing else: any act that code chose for her would be another act.

## When

Only when it is sure: a wrong refusal of an honest line is worse than a miss. All of these, else the blow is played as before:

- The player's words outside quotes and the order's own sentence both have the hero use a weapon of the SRD's tables: "Mira draws her bow", "shoots it
  with a sling". "The man with a whip" and "before he can draw his dagger" are not hers. A chair, a bottle or a stone is none.
- The line names no weapon that she has, no word for coming by one ("snatches", "disarms", "found"), none for the body ("kicks") and no "not", "like" or
  "wish".
- Nobody here has one of its sort, by kind, by name or by a stat block's attack. The sorts are wide: bow and crossbow, sword and dagger ("my sword"),
  mace, club and hammer.
- None lies here, was thrown or laid down, or is for sale here, and neither the place's description nor the last three pages tell of one.

## Checked

A fresh reader typed 95 lines at the first build, and about 40 honest ones were refused. It read any "his dagger" as the hero's. The rule was then turned
round, to what is sure. The reader's lines are in the tests in part, so they are no longer blind, and no second reader has read the new rule.

Over the saved pages (`spikes/no-such-weapon/recount.fsx`, no model): of 2,807 pages with a hero's blow, 1 is refused, rightly (Pip throws a dagger that he
has not).

It misses much, on purpose: "with sling", "my rifle", "pulls out my bow", a misspelt name. Those are played as before.

The three orders that Gemma wrote for fight-11 and fight-16 in the two plays of the sheet are refused in the sheet's own scenes. No whole turn was
played on Gemma. The player may send the same words again and gets the same answer; other words, or a command, go on.
