# Where are they? A reader's sheet (#435)

You read short pieces of a D&D story. For each, say where the heroes are **at the end of TEXT**. Judge by TEXT alone; PLAYER is
only what the player asked for, and it may not have come true. Read every piece yourself and judge it yourself: no program and no
word search may label them. Open no other file.

BEFORE is where they were when TEXT began, and what that place is like. PLACES are other places the story knows, in no order.
One of them may itself be a way (a stair, a path, a canal, a bridge): somebody on that stair is at it.

`end`:
- `AT`: they are at one of PLACES, or at some other place than BEFORE. They stand in it, at its door, or on its edge, so that
  they could at once look round it or speak to somebody there without travelling further.
- `WAY`: they have set out and have not got there. They walk, row, climb or swim; the place is ahead, comes into sight, or is
  only where they are heading. "The boat glides toward the market" is WAY. "The boat bumps against the market steps" is AT.
- `BEFORE`: they are still at BEFORE (a few steps off, getting ready, planning, trying and failing).
- `SPLIT`: one hero has gone and another has not.
- `UNCLEAR`: two careful readers could honestly differ.

`place`: for AT and WAY, the name in PLACES they are at or heading for, else a few words of your own. Else null.

`sure`: false when you hesitated.

Write one JSON array, one object for each piece, in the order given:
`{"id":"n001","end":"WAY","place":"The Fish Market","sure":true}`
