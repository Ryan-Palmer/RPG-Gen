# The book's map (#340)

23 December 2026. Design, a mock-up and a trial of the layout (section 8): no model, no GPU, nothing built in the app. It rests on `world-first.md` (#327, section 6: the
fixed map and its shroud) and `player-paced.md` (#288, section 5: the belief). Both are still on their sessions' branches.
#327's rolled world is not certain, so **the map must work on today's stories**, where places come one at a time. A fixed map is a gain, not a need.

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
| A place's kind and land, each an `Option` from a short closed list of what the map can draw (about 14 kinds and 8 lands, as in the mock-up) | To draw a mill as a mill. Today only the words say it | #327: each row of its table names one of each. Or, without #327, a closed choice when a page makes a place (a schema change, so it needs an eval run). None: two plain roofs |

- **Stored, not worked out again.** If the layout code changes, an old book's map must not move. So the spots are in the log.
- **One rule for every story:** a place with no spot gets one, near a place it is joined to. A fixed map (#327) runs it over all its places at page 0. Today's stories run
  it as each place is made. A story from before this runs it when it is opened, and the spots are written with its next turn. So there is no switch.
- **The layout rule:** places joined by a way are near each other; no place in the fold, under the title or under the compass; room for each name.
  It is seeded by the story and has no model call. It was tried outside the app (section 8).
- **When the sheet is full:** the first six places always get a spot. A later one gets a spot only if its road crosses nothing; else it is told on the slip of the place it is joined to.
  A later road that would cross something is not drawn, so **a slip must list every way from its place.**
- The belief is #288's own record (`Goal`, `Place`). The map reads it and never the truth.
- What is uncovered is **not stored**. It follows from the log, as `visited` does now.

## 3. What the page may show

One function in Core gives the map as the players may see it. The page, Ask the DM and the suggestions all read that. The server sends its result and nothing
else, as anything sent can be read in the browser.

| Never sent | Trap |
|---|---|
| A place under the shroud: its name, id, spot, or how many there are | The frame is always the same size, so its edges do not show how much is left. The mock-up holds the whole map in its file. The app must not |
| The description of a place not visited, and where its other ways lead | **Today's `placeView` sends both** for every place it lists |
| A hidden way before it is found | It uncovers nothing, as `PlayersView.unfound` has it |
| That the belief is right, partly right or wrong | The answer must be the same, byte for byte, in all three cases |
| That a place holds an event, or that one was missed there | No mark, no "something here", no "finished" |

**The drawing must not tell either.** Hills and trees are drawn by the page from the place's own land and seed, so they say only what the land is. The clouds
are the same everywhere. A river or a coast crosses the shroud, so the server must cut it at the cloud's edge; that is why they are not in the first slice.

**A place in sight: its kind, or its name only? Open (section 7).** The mock-up shows a thin drawing of what it is, as anybody sees from the road. #327's session is against it: a drawn ruin
or lair can give the place away, so its kind and land should not be sent before the visit. Until Ryan chooses, the rule is theirs: the plain mark and the name. If Ryan picks the drawing,
the list must hold only what shows from outside (no "lair").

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
| The drawings by kind, and the land round them | kinds: #327's roll, or the closed choice of section 2 |
| The red chalk, and "Set out for it" | #337 (belief) |
| River and coast | cut at the cloud by the server |

## 7. For Ryan

1. Is this the look: clouds for the shroud, red chalk for what the party believes?
2. A place in sight: a thin drawing of what it is (as drawn), or only its name?
3. The button: does it send the action at once (as drawn), or write it in the quill for you to change first?
4. The first slice now, with plain roofs? The drawings by kind would follow.

My picks: yes; the thin drawing; at once; now, as #327's world may be a long way off or may not come.

## 8. The layout, tried

`spikes/map-340/`: `Layout.fs` (a pure function: places and ways in, spots and bends out), `trial.fsx` (the numbers), `shapes.fsx` (counts and links of the saved stories,
no text), `draw.mjs` (a sheet in the mock-up style). 40 made-up worlds of each kind, and the 256 different shapes among 359 saved stories.

**It holds for today's stories, and for a fixed map of about 14 places. It does not hold for a fixed map of 30.**

- In all 776 maps no two names or drawings touched, none was in the fold, and no spot or road moved when a place was added. 51 were drawn in the browser: no names touched there either.
- "Clean" below: no roads cross, none runs over a name, none is lost under the title. The other columns are the middle map and the worst.

| Maps | Clean | Roads that cross | Places told on a slip | Ways with no road |
|---|---|---|---|---|
| Saved stories, 1 to 5 places | 59 of 59 | 0, 0 | 0, 0 | 0, 0 |
| Saved stories, 6 to 14 | 74 of 76 | 0, 1 | 0, 2 | 0, 1 |
| Saved stories, 15 to 30 | 31 of 35 | 0, 1 | 2, 12 | 0, 3 |
| Saved stories, over 30 (most: 63) | 71 of 86 | 0, 1 | 18, 39 | 1, 5 |
| 5 places at once | 80 of 80 | 0, 0 | 0, 0 | 0, 0 |
| 14 at once, ways to near places | 29 of 40 | 0, 1 | 0, 0 | 0, 0 |
| 14 at once, ways to any place | 22 of 40 | 0, 4 | 0, 0 | 0, 0 |
| 30 at once, near | 0 of 40 | 8, 23 | 0, 0 | 0, 0 |
| 30 at once, any | 0 of 40 | 21, 39 | 0, 0 | 0, 0 |
| 30, one at a time, near | 39 of 40 | 0, 0 | 10, 18 | 1, 4 |

- **The price** is the last two columns: long stories stay clean because places and roads are left out. A story of over 30 places keeps about 25 on the sheet.
- **For #327:** keep a fixed map near 14 places, or choose the ways after the spots, so that they join neighbours.
- Time in `dotnet fsi`: a whole map 0.3 to 0.8 s. One new place is usually well under a second; the slowest in a long saved story was 3 s, with all cores busy.
  Not timed in the server.

**Still to settle in the first slice**

- The party's figures can stand on a neighbour's name when it is crowded. The trial keeps no room for them.
- A place with no ways at all stands alone on the sheet; some saved stories have many.
- A letter's width is a measured average (5.9 on each side of the middle), so another font needs it measured again.
- Speed on an old phone: the whole sheet is one drawing of some thousands of lines. It was looked at only in desktop Chromium, at phone size.
