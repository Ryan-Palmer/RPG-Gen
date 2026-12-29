# One map for each act: what is there, what is missing, the smallest build (#365)

27 December 2026. No code, no model. Counts: `spikes/act-maps-365/acts.fsx` and `ways.fsx`. The design is `map-acts.md`. Ryan: "One map per act sounds good."

**In short.** The second map can be drawn today: its sheet, its name, and the road out were built on 24 December. **What is missing is a land to put on it.** Act 2 is written about the places of act 1, so nothing in it lies a journey away. The smallest build gives act 2 a land of ours, chosen by hand, before act 2 is written. One thing in it is not known, and a small test can tell: does the act then happen there?

## 1. What is there

| | State |
|---|---|
| A region: a name and its places; no two share a sheet; a place made later joins its neighbour's region | built |
| The scroll with the region's name, the road to the sheet's edge, "to the High Moors" | built |
| How far it is, on the place's slip | built; the only word of it before they set out |
| Hidden until known: a region that nobody has told of has no sheet, no name, and is not counted | built and tested |
| The long road as a journey: days, stops, camps (#348) | live |
| Somebody or something tells the way to an event's place (#469) | live |
| **Anything that opens a region** | **nothing. No story has ever had two maps** |
| 40 lands by hand, 16 of them with names, looks and an opening ("Surprise me") | live, only as places to begin |
| Which land lies beside which | written for the 16 (`Tables/Neighbours.fs`), read by `Engine/NextLand.fs`. The older field `Ways.To`, empty in all 40, is gone |

## 2. What saved stories say

- **Act 2 is rare.** 16 of 4,704 saved stories began it, and they are 4 different second acts, played on again. In #469's last six stories act 1 ended once (#288).
- **It stays at home.** The four ask for The Black Market Auction, The Salt-Stained Alley, The Cellar of Weeping Tides, The Saltmarsh Shoreline, and places already there. All are round the corner. Of the 5 places made after act 2 began, none lay along a measured road.
- **The first map is small.** 5 places at most when act 2 began, where a sheet holds 14.

So a second map made from today's plans would be a sheet with an alley and a cellar on it, a few steps from the first. That is not what Ryan said yes to.

**Do not match a land to a finished plan.** That failed twice (`region-plan.md`), and planning the whole book over a land was stopped (`land-first.md`). What is left is smaller: the land is there first, and only act 2's detail is written after it.

## 3. The smallest build

**For stories that begin in one of our 16 lands. The three tales and typed worlds keep one map:** a land of ours may not belong in their world (`region-plan.md`, S3).

1. **By hand, for each of the 16:** which lands lie beside it and how many days off (**written**, 15 pairs with a reason each: `Tables/Neighbours.fs`). A name for each map ("Redwater") is written there too; the road comes in at the land's first place. No question to a model. All the roads go on foot, since a journey's pages tell of a march. Five lands have one neighbour only (the quarry, the caravan, the colleges, the mushroom terraces, the tide farms), so code must not send act 2 there when an act 3 has to follow.
2. **When act 2 begins,** behind that page, code makes the next land's start and its three places, lays the long road to it from the place where the story began, and opens both regions. A new act moves nobody. **The map shows a place next door by its name (#536), so an open road would show the new land at once.** The way is therefore laid hidden, until step 4.
3. **Then act 2's detail is written,** by the same request as today. It reads the known places, and now the new land is among them.
4. **The heroes hear of it as of any place:** a won look or question tells the way (#469). That opens the way: the map then shows the road, and the button sets out.
5. **The limit that #469 named,** below.

Act 3 goes the same way.

**The limit, seen by running it.** A clue in a cave of the first map tells of a tor on the second. `CastMade.wayTo` lays a way from the cave straight to the tor, and it takes ten minutes, where the long road takes three days. **The mend:** between two regions no new way is laid. The clue tells of the long road, and the way to the tor starts where that road comes in. Today it can harm nothing, as no story has two regions, so it lands with this build and not before.

### 3a. Checked again on 29 December, before the build

The shape stands. These points change:

- **When to build.** An act has no target of pages (Ryan, 29 December), so the build no longer waits for more first acts to end.
- **The way is not laid at all until it is told,** in place of "laid hidden". Only its length is kept. Then no prompt and no map can show it. The first land's name stands on the map from page 0: a name that came as act 1 ended would tell that something had begun. So only a story that begins on this build gets a second land.
- **The mark M1 is counted by code.** Since #551 an event waits where its own words put it, so nobody has to read where it happens.
- **The request says where the act goes on.** The land among the known places is one arm; the other adds two lines that name the land and ask for the act's smaller events there. The better one is kept. New places of the act are made in the new land, and so is whoever or whatever the act adds for an event there.
- **An event does not wait for somebody who lives on another map.** Today it waits until the party has gone away and come back, which would be a march of days.
- **The turning point stays where the plan put it,** often in the first land. The road back is open.
- **Which land:** beside the one where the party stands, and not opened yet. For act 2, one that has another beyond it. If a land was opened and nobody has gone there, the next act uses that one.
- **No second land:** a campaign file (#576: its own places and words stand, and its acts are written already), the three tales, typed worlds, a sequel's new place. Other heroes (#577) change nothing: the land goes by the world and not by the party.
- **Where the road comes in** is the land's own first place, for all 16.

### 3b. The marks, fixed on 29 December before any run

`spikes/act-lands-365/acts.fsx` writes act 1 of a story in a land, takes it as happened as it was planned, and writes act 2 three times from the same page: without a land, with the land among the known places (`named`), and with the two lines too (`told`).

**Changed the same day, still before any run:** code puts every place that the act adds into the new land, so the first form of M1 would have passed even if the writer had ignored the land. An event now counts by itself only at one of the land's own four places.

- **Tuning lands** (may be run again, wording may change): the bogs, the bridge, the charcoal forest, the tide farms.
- **Unseen lands** (run once, after the wording is fixed): the ship-breakers' port, the cider valley, the cheese caves, the hanging houses, the valley of the long bones, the painted streets.
- **Which wording:** on the tuning lands, `named` if 8 of 12 events are at the land's own four places; else `told`. In `named`, nothing is moved into the new land for the writer.
- **M1, unseen lands:** at least 9 of the 18 smaller events are in the new land, and at least 5 of the 6 stories have one there. An event at one of the land's own four places counts by code. One at a place that the act added counts only if both readers of M2 say that, by its words, it belongs in the new land.
- **M2, two blind readers, unseen lands:** each reads both versions of each act 2, not told which is which, and says of each whether it hangs together with act 1 and the aim. The sheet says of each place which land it is in, and how far off. Of the 12 answers for each side, the version with the land has at most 1 fewer yes than the one without.
- **Reported, no mark:** people whom an event in the new land needs and who are still in the old one; places not made.
- If M1 fails, the act is not worth a land in this form, and it is not merged. If M2 fails, nor. A run that breaks off for the machine's sake is played again whole.
- **Not tested by these marks:** the play itself: the way told, the march, the arrival, the event given there, and how many pages pass before the way is told. Two or three played stories come after M1 and M2 and before anything is called live.

**What is not known.** Act 2's turning point is written before page 0, so it knows only the first land. The detail may stay with it at home, and then the new land is scenery. Ryan, 25 December: the land should "support the story, not sit alongside it."

**The test before any build,** about 3 GPU minutes (a guess): six lands, act 1 taken as ended, act 2's detail written twice, with the next land in view and without. To be frozen first:

| | Mark | Pass |
|---|---|---|
| M1 | Act 2's smaller events that happen in the new land (two blind readers) | at least 9 of 18, and in at least 5 of the 6 stories |
| M2 | Act 2 hangs together with act 1 and the aim (the same readers, mixed) | at most 1 fewer than without |

M1 fails: the turning points of acts 2 and 3 would have to be written when their act begins. That changes the planner's request, which broke plans before, so it would be a new design and not a repair.

**My advice on order.** The test can run at any time. But the build should wait until act 1 ends more often (#288): today about one reader in twelve would see a second map.

## 4. Two questions, and Ryan's answers

Both pictures are the app's own map, with made-up places. They lie in `.run/365-sample/` of the main checkout.

**1. After you cross to the second map, can you go back?** (`1-the-road.png`) **Ryan, 27 December: "Yes, road stays open" (A).**

- **A, my pick: yes, the road stays open.** Nothing is lost by going on, so a slow explorer need not empty the first map first. It is what is built.
- **B: it shuts behind you.** The crossing weighs more, but what is left behind is lost.

**2. The first time you set out for it, what do you see?** (`2-the-leaf.png`) **Ryan, 27 December: "No summary" (C).**

- **A, my pick: a leaf with what the heroes know:** how far, what is still open here, what they saw and did not visit. "Set out" or "Not yet".
- **B: the leaf as built on 24 December,** which also said two things that the heroes do not know.
- **C: no leaf.** Nothing stands in the way, and a journey of days starts on one press.

The leaf is deleted: code, styles and tests. The slip of any place a journey away that they may set out for says it in one line: "Four days on foot. Anything may happen." If a road ever shuts behind the party, the game must warn them before they go (Ryan, 27 December).

## 5. Not in the smallest build

- More than four places for a land. The rows hold 8 to 14, but only four have names and looks.
- A first map laid out whole at the start (`map-acts.md`, section 2). It needs the same names and looks.
