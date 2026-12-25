# One page later (#336)

Run from the repo root after a build: `next.fsx` (matches the labelled moves to their next saved page and writes
`.run/next.json`), `next-packet.fsx` (the readers' packet), `next-score.fsx` (scores the four answer files here).

The readers' brief: each case names a PLACE and gives two pages in order, A then B, with the player's line between.
Judge from the words only where the heroes are as each page ends (page A from A alone): AT (the whole party is at the
place, not merely seeing it ahead), ONWAY, ELSE, SPLIT or UNCLEAR. Each half had two readers who saw no code and no
label.
