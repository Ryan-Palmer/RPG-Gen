# Can an event wait at a place? The move that leaves the party on the way (#435), by kind

25 December. No model: a new cut of labels that exist. It bears on step C of `book-shape.md`.

**Data.** The 136 moves of `evals/labelled/who-gate*.json` that have a saved next page. Two blind readers for each half said where the party is as the move's page ends and as the next page ends
(`claude/events-336`, `spikes/events-336/next-page/`). "There" counts when both say it. To run again: `spikes/book-shape/next.fsx`, then `kinds.fsx`.

| Kind of move (the player's line) | Moves | There, move's page | There, next page | Not there, next page | Moved on |
|---|---|---|---|---|---|
| Through a door, down a stair | 34 | 33 | 32 | 1 | 1 |
| Setting out to a named place (boat, path, market) | 45 | 8 | 29 | 13 | 1 |
| All moves | 136 | 71 | 89 | 29 | 12 |

- **Which moves leave the party on the way:** the ones whose words set out for somewhere with a distance in it. Stepping into something next to them does not.
- **A way that was already there** (80 moves) ends at the place on 29; a place made by the page itself (56) on 42.
- **One page later** mends most plain "on the way" pages (23 of 32 judged) and no "heading somewhere else" page (0 of 9 judged): there the game has the wrong place.
- **The player lines are few and mostly scripted.** One boat line is 10 of the 29 pages still not there.

**For C.** By the map's button code writes the arrival, so there is nothing to wait for. The button shows only for places visited or next door, and typed journeys failed their marks (#348), so typed travel
goes the old way and can carry the fault. The choices, none tried:

1. Tell at once after an arrival by the button or a step indoors; else wait for the next page that does not move them. About 1 in 4 of the waited ones may still be early.
2. The call that tells the event is told to bring them in first ("they come to X, and ..."). Cheap; #435 showed one such line held a page to the place on 69%, not 80%.
3. Typed journeys, built at last. It mends more than this.
