# The book's map (#340)

23 December 2026. Design, a mock-up and a trial of the layout (section 8). **The first slice is built (section 6).** No model, no GPU. It rests on `world-first.md` (#327, section 6: the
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
- **Several sheets (Ryan, 23 Dec: "a map per act", as in Baldur's Gate 3).** A place belongs to one sheet, and each spot in the log has its sheet's number. A sheet holds at most 14 places.
  A new place goes on the sheet of a place it is joined to, while there is room, and else on the last sheet or a new one. So no place is left out.
  A road that would cross something, and a way between two sheets, is not drawn, so **a slip must list every way from its place.** The end of a way is a link to that place, on whichever sheet it is.
- **Today's stories have one sheet:** the most places in a saved story is 11. A new sheet starts only when one is full. An act does not start one: the acts belong to the DM's arc, and places do not say which act they are in.
- **Regions** (agreed with #348's session): when an act moves elsewhere, its region gets its own sheet, and one long road joins the two. The party may go back over it while the story has not shut it in plain sight.
  Its slip says how many days it takes, and nothing else comes before they set out (Ryan, 27 December). A sheet that is only full is not a region: the party walks between such sheets freely, with no warning.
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

**The drawing must not tell either.** Stones and pen strokes are drawn by the page from the place's own seed, so they say nothing. When the log tells the land, they say only what it is. The clouds
are the same everywhere. A river or a coast crosses the shroud, so the server must cut it at the cloud's edge; that is why they are not in the first slice.

**A place in sight** gets a thin drawing of what can be seen from the road (no "lair"). #327's session would send the name only, as a drawn ruin can give the place away.
Ryan did not choose, so this is my pick. Today every place has the same plain mark, so it matters only when kinds come.

**The test:** put a word of its own in every shrouded place, hidden way and truth, play a story, and search all that the server sends. #225 has such a test for the arc.

## 4. Places the model invents

- **With #327:** a new hut or cellar is `Within` the place the party is in. It is on that place's slip and is not drawn, so the map stays as it was made.
- **Without it (all books today):** a new place gets a free spot beside the place it is joined to, and nothing else moves. When the sheet is full it goes on the next one.
- The map never grows past its frame. "To the capital" is the next book (#327, section 6).

## 5. What a click does

**A click only looks. Its button travels, as the player's own action.** One click must not cost a page.

**Where the party may set out for (Ryan, 23 Dec, as in Kingdom Come):** any place they have been to, however far, and the places next to where they are.
The rule is one function, `Travel.maySetOut`.

| Button | When | The action |
|---|---|---|
| Go back there | visited, if the ways they know lead back | "We go back to Nettle Mill." |
| Go there | not visited, and a known way there leaves from here | "We go to Nettle Mill." |
| none; the slip says why | in sight from another place | "The way there leaves from Potter's Row." |
| none; the slip says why | only heard of or believed | "The way there is not known yet." |
| none | the party is there, a fight is on, or the tale has ended | |

- The road itself (time, meetings that stop the journey, a cart on offer) is the next ticket, "Travel: the road between places". It starts from `Travel.maySetOut`.
- The button sends the action at once, like any typed line, through the same checks.
- The book turns to the new page. The clouds have parted the next time the map is opened. In the mock-up they part before your eyes; I would keep that by playing it
  when the map opens for the first time after a move.
- The pages on a slip are links to those pages (#175, idea 3).
- **How far it is (#469, #365):** one line, in Core's words (`Road.onFoot`, `Road.farOff`), only when the way there is a journey. With a button: "Four days on foot. Anything may happen." Ryan, 27 December: a warning that "it is a travel time which might invoke an event". The words stand by the ways alone, and are the same when no stop can come (a day after the last one, or a short road that has had its stop), so they tell nothing. From a spot on the road where they were stopped, the rest of that road brings no other stop, so the slip says only how far. Without a button, and a page has named the place: "Four days on foot from here".

## 6. The first slice, as built

**The shroud over the places a story has now.** It needs neither #327 nor #288.

| Part | Where |
|---|---|
| Where places stand and how roads bend | `Core/Layout.fs` |
| What the players may see: visited, in sight, heard of | `Core/Chart.fs` |
| Where they may set out for | `Core/Travel.fs` |
| Sheets, spots and bends, in the log | the event `MapDrawn`, on the page (or the question at the table) that uncovered them |
| What is sent | `StoryView.Map`; the old `Places` is gone |
| The drawing | `web/src/map.ts` |

- A story from before this is laid out when it is opened, page by page, and stored with its next page. So tearing out a page or a fork moves nothing.
- A hidden way shows only when no open ways lead to the same place. The log says where a move ended, not which way it took.
- A place one open way off shows by its name though no page named it (#536, `map-next-door.md`).
- "Heard of" needs the whole name on a page; one word of it is not enough, as the map shows the whole name.
- **Ask the DM and the suggestions still read more than the page does:** the description and ways of a place in sight, as before. Changing it changes a prompt, so it needs an eval run.
- A new book after a closed one begins with its own places; the earlier book's sheet is not carried over.
- It is plainer than the mock-up: every place is a plain mark (a ring with a red heart) on bare ground, as the log does not tell its kind. Houses and trees were wrong for a story under the ground.

| Later | Needs |
|---|---|
| The drawings by kind, and the land round them | kinds: #327's roll, or the closed choice of section 2 |
| The red chalk, and "Set out for it" | #337 (belief) |
| River and coast | cut at the cloud by the server |

## 7. Ryan's answers (23 Dec)

1. The look: yes ("the map looks lovely").
2. A place in sight: no answer. My pick stands: the thin drawing, only what shows from the road.
3. The button: no answer. My pick stands: it sends the action at once.
4. The first slice: yes, with the travel rule of section 5.

## 8. The layout, tried

The trial is in commit `b8deeed2` (`spikes/map-340/`, deleted since: the layout is now `Core/Layout.fs`). 40 made-up worlds of each kind, and the shapes of the saved stories.

**Correction (23 Dec).** The trial read each saved log as one story, but many of those files hold several. So its "saved stories" of more than about 11 places were stories run together.
Counted properly, there are 3,154 saved stories: half have 3 places or fewer, nine in ten have 5 or fewer, and the most is 11 (61 pages). The larger rows below are only a hard test.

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
- **As built,** places are laid one at a time, never the whole map at once. On the 130 largest true stories (debug build), laid out at once and page by page: nothing touches, the party's
  figures touch no neighbour, no place is left out, and tearing out any number of pages moves none. The slowest step in play took 17 ms, and opening an old story 78 ms.
- The party's figures stand beside their place, on the side that is free; the room for them is kept when a place is laid.

**Still open**

- A letter's width is a measured average (5.9 on each side of the middle), so another font needs it measured again.
- Speed on an old phone: the sheet is one drawing of about 2,000 pieces. It was looked at only in desktop Chromium, at phone size.

## 9. What kind of place (#349)

A place's kind is the event `KindJudged`, written by code that already knows it: #327 picks a place's kind from its table. Nothing writes one yet, so every place has the plain mark until then,
and a place made during play keeps it. A kind is sent to the page only for a place the party has been to, or one that a page has named in full.

**The drawing** (`web/src/engrave.ts`): one for each kind, and ground to suit it: trees round a wood, stones round a cliff. Under the ground a place is a chamber, wherever it is, and a way between two such places is a passage.
When most of the places on a sheet whose kind is known are under the ground, the whole sheet has rock and no trees.

**The question that was taken out.** Gemma was asked for the kind of each new place, one closed choice of eleven from its name and description, in two orders of the answers; where the orders did not agree the
place kept the plain mark. The marks were written on 23 December before any run. The tuning set (87 places) failed K3 twice, so on 24 December the question was removed. Each count is the worst of 3 repeats:

| Run | K1: right (at least 70) | K2: drawn wrong (at most 5) | K3: under the ground against above it (at most 1) |
|---|---|---|---|
| `20261224-001017-places-tune1` | 62, failed | 5 | 4, failed |
| `20261224-023628-places-tune2` | 72 | 5 | 3, failed |

Between the two, one answer word was changed (TOWN begins with a lone "T", which `Llm.parseOdds` does not read; STREETS does not), two definitions were made clearer, and a cliff or a road whose every way leads
underground was put there too. The three misses left have three causes: a space beneath a pier is called underground; a ledge on a stair is reached only from the gate above it, so neither its words nor its
ways tell; and a chest "kept under the lockhouse" is called underground in one repeat of three. More rules would each fit one place.

**The sets stay as a record** (`evals/places/`, places from saved eval runs only). `kinds.json` is the tuning set. `kinds-blind.json` (67 places) is **unspent**: the model has never been asked about it. It was
labelled twice, the second time by a reader who saw the places next to each one, which changed 13 labels; `kindsBefore` is the first key. The question and its command are in commit `61b43540`.
