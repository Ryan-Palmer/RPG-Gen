# Where is each hero when the page ends?

You read whole stories of a game, page by page, in order. Each has two heroes, whom the player steers together. Read only the packet files you are given. Do not look for other files, and do not guess what the game thinks: only what a reader of the pages would say.

"New on the list of places" gives names of places in this story, as they come up. A place can be on the list before the text tells of it, and the list says nothing about where anybody is.

For **every page** (page 0 too), write one line, tab-separated:

`story  page  hero1  hero2  jump  note`

**hero1, hero2**: in the order that you are given for the story. Where that hero is **at the end of the page** (the last sentence decides):

- `AT <name>`: at this place of the list. Copy the name exactly. A spot in it or right at it (its steps, a corner, its doorway, a boat tied up there) counts as the place, unless that spot has its own name on the list. If two names fit, take the closer one.
- `WAY <name or words>`: they have left the last place and have not reached the next. Give where they are going.
- `ELSE <a few words>`: at some place that is not on the list, and is not part of one that is (inside a house that no name covers, in a tunnel far from the last place).
- `?`: the text really does not let you say.

If a page says nothing about moving, the hero is where the last page left them. A hero who only looks, leans, steps closer or reaches has not left.

**jump**: `Y` when this page has a hero somewhere that does not follow from the pages before: they were elsewhere, and nothing tells of the way (also when the page treats them as never having left). Else `N`.

**note**: for `WAY`, `ELSE`, `?` or `Y`, at most ten words of why. Else empty.

Judge each page as it stands when you reach it. Do not go back and change an earlier line because of a later page.
