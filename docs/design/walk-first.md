# The walk first, then the act (#574, #544)

30 December. Counted on every saved run, no model (`spikes/walk-and-act-574/`). **Nothing is built: this waits for the coordinator's yes.**

## The count

1,057 typed pages outside fights name another known place and hold a word of going; 764 of them a place near by that the map's button would take them to. On those the log arrives on 250, stays on 485 and goes elsewhere on 29. Most that stay are no going of the whole party (one hero goes, a look toward it).

The rule in play (`PartyMove.saysGoingTo`, #288) asked of every such place, with "quietly" and "cautiously" allowed and nothing standing against the walk (no foe here or there, no captors, no danger):

| | pages | different lines | log arrives | stays | elsewhere |
|---|---|---|---|---|---|
| all runs | 148 | 58 | 64 | 70 | 14 |
| since 27 December | 79 | 47 | 34 | 42 | 3 |
| of these, not pressed today (no way was told) | 35 | 18 | 17 | 18 | 0 |

The rule before "quietly" was allowed, since 27 December: with no roll the log arrives on 31 of 35 pages, with a roll on 12 of 56. So the roll swallows the walk, as #574 found.

**Is it right?** Against #574's two blind labellers: it moves 40 of the 154 lines that take everybody to the place (29 more are not in this count), and 1 of the 132 where they agree that not everybody goes there. That one is "Bram heads for the pine woods to see what has been watching us". The rule was written on other lines, but "quietly" was allowed after some of these were read.

## Why it can be done now

`walk-then-act.md` parked #544 because a turn would need two states. It need not: `beginStage` already puts events before the player's words are read (`Turn.Opened`: a thrown weapon back in hand, a foe drawn in from next door). A walk there is seen by every step after it.

## The plan

1. `beginStage`: when the rule fires and nothing stands against it, the page's first event is `PartyMoved`.
2. Interpreter, dice, Resolver and Narrator then work at the new place. The act keeps its roll. Today a pressed line loses it (`withoutRolls`).
3. One note to the Resolver and the storyteller: on this page they walked from A to B and are there; tell the walk in a sentence.
4. The map's button, far places, fights, climbing and swimming stay as they are.

It widens #288 from told ways to every known place near by. That takes back a part of #435 ("typed words send nobody") and changes the five Engine tests that say so. #589 measured the same widening by itself: 17 right, 2 elsewhere.

**Not mended:** #502's unknown places (code has no place to match); lines where one hero goes; "the stairs", "down there"; an act first and then the walk.
