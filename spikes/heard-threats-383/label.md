# Labelling sheet: does the hero go to it? (#383)

Each line of the file is one hero's act: `Pages` (the last two pages the player read), `Here` (who the world holds there), `Input` (the player's words for the whole party), `Actor`, and `Act` (this hero's part).
Judge only this hero's part, from what the pages say **before** the player writes. You do not see what came of it.

First ask: do these pages leave **something unknown** near the party: somebody or something they hear, feel or glimpse (steps, a thud, a shape, eyes, a voice with no speaker) that is not shown or explained yet? Weather, the sea and
a machine that the pages explain are known. A sound whose maker is open is unknown.

| Label | When |
|---|---|
| `GO` | there is such an unknown thing, and this hero goes to it, looks or listens for it, reaches for it, calls to it or strikes at it: the act tries to find out what it is or to deal with it |
| `READY` | there is one, and the hero only gets ready for it: guards, hides, stands still, draws a weapon, waits for it to come |
| `OTHER` | everything else: no unknown thing; the hero acts on somebody or something shown or known; the hero does something else, even while the sound goes on; the hero goes for something that only the player speaks of |

"We press on" is `GO` only if it plainly goes to the thing. A general look around is `GO` only if the words are about the thing. In doubt between two labels, give the one a careful reader would, and set `sure` to false.

Write one JSON line for each act, in the file's order: `{"id":"b001","label":"GO","sure":true,"why":"up to 10 words"}`. Judge each by reading; no word search and no script to label.
