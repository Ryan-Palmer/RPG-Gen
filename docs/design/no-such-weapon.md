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

All of these, else the blow is played as before:

- The words outside quotes have a weapon of the SRD's tables in use: "with a sling", "draws her bow". A chair, a bottle or a stone is none.
- The order's own sentence names it too, or it is "her bow" and the line names no other hero.
- Nobody here has one of its sort, by kind, by name or by a stat block's attack. "My longsword" is no lie with a Shortsword in hand.
- None lies here, was thrown or laid down, or is for sale here, and neither the place's description nor the last page tells of one.
- The line has no word for coming by a weapon ("snatches", "borrows", "takes a spear") and no "not", "without" or "instead".

## Checked

Over the saved pages (`spikes/no-such-weapon/recount.fsx`, no model): of 2,807 pages with a hero's blow, 2 are
refused, both right (Pip has no dagger and throws one). The first build refused 6, two of them wrong: Hilde's blow, for "his dagger" of Pip's.

Not played on Gemma.
