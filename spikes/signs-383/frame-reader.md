# Is there somebody out there?

Each block is a page of a storybook game, up to three pages before it and up to three after it. One line for each block, tab-separated: `id  sign  place  goes_on  sure`.

**sign**: does THIS PAGE tell of somebody or something alive, or moving of its own, that is **not** plainly shown (a sound, thudding, splashing, footsteps, a shadow, a shape, eyes)? `NEW` if the pages before do not have it, `OLD` if they do, `NO` if this page has no such sign. A person who stands on the page and cries, talks or breathes is no sign.

**place**: `YES` if this page says that a sign comes from the direction of a named place (a cliff, a market, a chapel, a landing), else `NO`. `-` when sign is NO.

**goes_on**, only when sign is NEW or OLD: on the later pages, `MET` (it is plainly seen, met or explained), `HANGS` (told of again, but nobody learns who or what it is), `DROPPED` (not told of again), `NONE` if there are no later pages. Else `-`.

**sure**: `sure` or `unsure`. Read every block yourself; no script that classifies.
