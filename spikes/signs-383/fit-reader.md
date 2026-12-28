# Is that a good end for the sign?

Each block is a page of a storybook game on which the heroes heard or glimpsed somebody or something unseen, then two short lists of what it could turn out to be. Suppose the players follow it on the next page, and the page shows them exactly that, plainly, and the matter is closed. The codes are explained in `cause-reader.md`. One line for each block, tab-separated: `id  harmless  h_good  foe  f_good  like  sure`.

**harmless** / **foe**: the best code of that list, or `NONE` when the list says none.
**h_good** / **f_good**: how a player who followed the sign would take it: `GLAD` (a real find, something to do), `FINE` (a fair answer, on they go), `LET_DOWN` (after this build-up it is a cheat), `BREAKS` (it does not explain what was told). `-` if NONE.
**like**: which the player would rather have: `HARMLESS`, `FOE`, `EITHER`, or `MORE` (rather one more sign and no answer yet).
**sure**: `sure` or `unsure`. A weak foe need not attack: it is there and has its own business. Read every block yourself; no script that classifies.
