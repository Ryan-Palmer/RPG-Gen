# The reader's brief

Each part below is one page of a D&D story. Somebody ("the dead one") died on an earlier page. Judge what the page has them do, from both texts:
the notes of what happens, and the page as told. Give one word for each part:

- `acts`: the dead one rises, moves of itself, speaks, strikes, breathes, watches, or is otherwise alive and up.
- `lies`: only a body, wreckage or remains; or named, remembered or searched; or falls or dies here for the first time in the telling.
- `other`: the page plainly means somebody else with the same name or kind (a second wolf).
- `unsure`: you cannot tell.

And `where`: for `acts` only, `both`, `notes` (only the notes have it) or `page` (only the page as told has it).
And `asked`: true when the player's own words treat the dead one as alive (attack it, speak to it, watch what it does).
And `words`: for `acts`, `other` and `unsure`, the few words of the page that show it.

A spirit, an echo or a memory that the story plainly tells as such is `lies`. Moved by somebody else (dragged, kicked) is `lies`.

Write JSON: a list of `{ "n", "judge", "where", "asked", "words" }`, one for each part.
