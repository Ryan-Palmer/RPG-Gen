# Do the player's words take them all there?

Each block is a turn of a storybook that one player writes for a small party of heroes. Read only what the player has the heroes do on this turn, and answer for the last line, "The place asked about". One line for each block, tab-separated: `id  what  sure`.

**what**, exactly one:

- `ALL`: the words take the whole party to that place, or have them all set out for it now. A slow, quiet or careful going is a going. So is going there to look for something.
- `PART`: some of them go there, and another stays or does something else.
- `STEPS`: they move, but not to that place: a few steps, nearer to something, or somewhere else.
- `NO`: nobody goes there: they look or turn towards it, listen for it, speak or ask about it, get ready to go, or are only said to be near it.

If the words hold several acts in a row and the going is one that is to happen on this turn, it counts as a going. If it is only what they mean to do later, or if something else comes about, it does not.

**sure**: `sure` or `unsure`. Read every block yourself; no script that classifies.
