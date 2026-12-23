# The book's map (#340)

23 December 2026. Design and a mock-up only: no model, no GPU, nothing built. It rests on `world-first.md` (#327, section 6: the
fixed map and its shroud) and `player-paced.md` (#288, section 5: the belief). Both are still on their sessions' branches.

**Mock-up:** `.run/mockups/map-1.html` in the main checkout (not committed). All of it is drawn by code; there is no picture file.

## 1. In short

- The map fills an open spread of the book. What the party does not know lies under drawn clouds. They part when the party arrives.
- **Four states, told by the drawing:**

| State | On the map | On its slip |
|---|---|---|
| We have been there | full ink and colour, its name in upright letters | its description, and the pages it is on |
| In sight: one way from a place we have been | thin ink, no colour, its name in italics | its name only |
| We have heard of it: a page named it | its name on the cloud, nothing drawn | its name only |
| We believe we must go there | a ring in red chalk with "so we believe", through the cloud | the belief, in the journal's words |

- **Ink is the world; red chalk is the party's own hand.** So a mark can be wrong and the map has still told no lie. When a page tells them
  better, the old ring is crossed out and a new one is drawn.
- A click looks. The button on the slip travels.

## 2. What Core stores

Most of it is there: `Location` with its `Exits`, `PartyLocation`, `Evolve.visited`, hidden ways, and `PlayersView`. New:

| New | Why | Who makes it |
|---|---|---|
| A place's spot: x and y on the sheet | The browser now lays the map out in rings round where the party *is*, so it all moves at each step | code, once |
| A place's kind and land, from closed lists (mill, inn, mine ...; wood, hill, marsh ...) | To draw a mill as a mill. #327 rolls both; today only the words say it | #327's roll. None for any other place: it is drawn as two plain roofs |

- **Stored, not worked out again.** If the layout code changes, an old book's map must not move. So the spots are in the log, as one event.
- **The layout rule:** places joined by a way are near each other; no place in the fold, under the title or under the compass; room for each name.
  It is seeded by the story and has no model call.
- The belief is #288's own record (`Goal`, `Place`). The map reads it and never the truth.
- What is uncovered is **not stored**. It follows from the log, as `visited` does now.

## 3. What the page may show

One function in Core gives the map as the players may see it. The page, Ask the DM and the suggestions all read that. The server sends its result and nothing
else, as anything sent can be read in the browser.

| Never sent | Trap |
|---|---|
| A place under the shroud: its name, id, spot, or how many there are | The mock-up holds the whole map in its file. The app must not |
| The description of a place not visited, and where its other ways lead | **Today's `placeView` sends both** for every place it lists |
| A hidden way before it is found | It uncovers nothing, as `PlayersView.unfound` has it |
| That the belief is right, partly right or wrong | The answer must be the same, byte for byte, in all three cases |
| That a place holds an event, or that one was missed there | No mark, no "something here", no "finished" |

**The drawing must not tell either.** Hills and trees are drawn by the page from the place's own land and seed, so they say only what the land is. The clouds
are the same everywhere. A river or a coast crosses the shroud, so the server must cut it at the cloud's edge; that is why they are not in the first slice.

**A place in sight shows its kind.** This is one step more than #327 agreed ("its name and no more"): the thin drawing says "a mine". It is what anybody sees from
the road, and the name usually says it. Something that only looks like a mill must have the kind it looks like.

**The test:** put a word of its own in every shrouded place, hidden way and truth, play a story, and search all that the server sends. #225 has such a test for the arc.

## 4. Places the model invents

- **With #327:** a new hut or cellar is `Within` the place the party is in. It is on that place's slip and is not drawn, so the map stays as it was made.
- **Without it (all books today):** a new place gets a free spot beside the place it is joined to, and nothing else moves. When no spot is free it goes on the slip,
  as a room does.
- The map never grows past its frame. "To the capital" is the next book (#327, section 6).

## 5. What a click does

**A click only looks. Its button travels, as the player's own action.** One click must not cost a page.

| Button | When | The action |
|---|---|---|
| Go there; Go back there | in sight, or visited | "We go to Nettle Mill." |
| Set out for it | under the cloud (believed or heard of) | the same words. Code takes the shortest way, and the page stops at the first place on it not yet visited (#327) |
| none | the party is there, or a fight is on | |

- It is sent like any typed line, through the same checks; `/go` does this today for the ways out of one place, and needs the longer way added.
- The book turns to the new page. The clouds have parted the next time the map is opened. In the mock-up they part before your eyes; I would keep that by playing it
  when the map opens for the first time after a move.
- The pages on a slip are links to those pages (#175, idea 3).

## 6. The smallest first slice

**The shroud over the places a story has now.** It needs neither #327 nor #288:

1. Core: the function of section 3, the event with the spots, and the layout. Stories without the event are laid out once, when next played.
2. Server: send only that function's result.
3. Page: the spread, clouds, frame, title, roads, party and slip, with the plain roofs for every place. The browser's ring layout goes.
4. The button for places in sight and visited.

Tests: the shroud's rule, the layout's rule (no two names touch, none in the fold), a spot never moves, and the search of section 3.

**It would look plainer than the mock-up:** no kinds, so no mill or mine, one kind of land, no coast. Pages also make few places now, so there is less to uncover.

| Later | Needs |
|---|---|
| The drawings by kind, and the land round them | #327's roll |
| The red chalk, and "Set out for it" | #337 (belief) |
| River and coast | cut at the cloud by the server |

## 7. For Ryan

1. Is this the look: clouds for the shroud, red chalk for what the party believes?
2. A place in sight: a thin drawing of what it is (as drawn), or only its name?
3. The button: does it send the action at once (as drawn), or write it in the quill for you to change first?
4. First slice now with plain roofs, or wait until #327 can give every place its own drawing?

My picks: yes; the thin drawing; at once; wait for the kinds, as the drawings are what make it a map from a book.

## 8. Least sure of

- The layout. The mock-up's 14 places were set by hand. Code that does it as well, with roads that do not cross much and names that do not touch, is the largest
  unknown here and is worth a small trial first.
- Speed on an old phone: the whole sheet is one drawing of some thousands of lines. It was looked at only in desktop Chromium, at phone size.
