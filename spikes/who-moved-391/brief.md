# Who went? A reader's sheet (#384, #391)

You read short pieces of a D&D story, each with two heroes. For each piece say who has left the place they were at, by the
end of WHAT HAPPENED. Judge by WHAT HAPPENED; PLAYER is only what the player asked for, and it may not have come true.
Read every piece yourself and judge it yourself. Do not write a program or a word search to label them, and open no other file.

**The place** is the one named after THEY ARE AT, with everything a person there could reach in a few steps. A part of it (another
corner, the water's edge, behind a crate, the foot of its stairs) is still the place. Another room, a building, a cave, a
boat that has put off, the top of a cliff, the far side of a gate, an alley one has gone into or a road one has set off on is
somewhere else.

`who`:
- `ALL`: both heroes have left the place. They need not have arrived anywhere yet.
- a hero's name: that hero has left, and the other has not.
- `NOBODY`: both are still at the place. Planning, getting ready, trying and failing, looking or moving toward a way out
  without going through it is not leaving.
- `UNCLEAR`: two careful readers could honestly differ.

If THE LAST PAGES say the heroes were already apart, or already somewhere else, still answer for the end of WHAT HAPPENED, and
write `"was": true`.

`where` (only when somebody left): where they are at the end. The name of one of OTHER PLACES (or of a place in WAYS OUT) if
WHAT HAPPENED says they got there; `ROAD` if they are still on the way; `NEW: <a few words>` if they are somewhere that is
not listed.

`far` (only for one hero): `true` if the two could no longer talk or help each other without one of them going after the
other; `false` if they are still within a shout and a few steps.

`gone`: the names from OTHER PEOPLE HERE who have left the place by the end (fled, vanished, carried off, walked away for
good), `[]` for none. Somebody only backing away, turning to go, or setting off with the heroes watching close behind is not
gone yet.

Write one JSON array, one object for each piece in the order given:
`{"id":"p00001","who":"NOBODY","where":null,"far":null,"gone":[]}`
