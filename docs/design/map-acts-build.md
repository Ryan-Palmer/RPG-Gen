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
- **The lands of acts 2 and 3 are drawn at page 0, before the plan is written, and the planner is told of them.** An act happens in its own land, its turning point too (the coordinator, from Ryan's "we should go to the place where the act happens" and "one map per act"). The plan writes all three turning points at page 0, words and all. In 21 saved plans of our lands, act 2's turning point was in the first land in 17, at a place the plan added there in 2, and at no place in 2 (`spikes/act-lands-365/turns.fsx`). A place given later would come too late: the words name the wrong one.
- **Only the names of the lands are kept, in the plan** (`Act.Land`). Their places are made when the act begins. Until then the world does not hold them, so no page, prompt or map can show them.
- **The way is not laid at all until it is told,** in place of "laid hidden". Only its length is kept. The first land's name stands on the map from page 0: a name that came as act 1 ended would tell that something had begun. So only a story that begins on this build gets a second land.
- **Which lands:** act 2's lies beside the first and has another beyond it; act 3's lies beside act 2's; no land twice. The trouble that code picked for the story chooses among them, so a second story in the same land mostly goes elsewhere.
- **The request for an act's smaller events says where the act happens** and names the land's places. What those events need is made there: a new place by the land's first one, a person or a thing at the event's place. No event of an act is put in the land of a later act.
- **An event does not wait for somebody who lives on another map.** Today it waits until the party has gone away and come back, which would be a march of days.
- **Where the road comes in** is the land's own first place, for all 16. If the party never went to act 2's land, act 3's road leaves from the first one and is as long as both marches.
- **No second land:** a campaign file (#576: its own places and words stand, and its acts are written already), the three tales, a sequel's new place, and typed worlds. Other heroes (#577) change nothing: the land goes by the world and not by the party.

**A typed world gets no second land in this build.** Ryan may well play one, so this is what it would need: two more lands in that world, each with a name, a first place, three places beside it and a distance, written by the model before the plan. The sequel has a call of that kind already (`ArcStep.beginSequel`: six places a week's travel off, one of them picked by code). To do: ask it for lands with their near places, check their names against the world's, keep them in the log (ours are in our tables, a typed world's are not), and give the first map a name. The rest (`Act.Land`, the road, the clue, the requests) is the same. It needs marks of its own, since a model's lands may be thin or too like the first.

### 3b. The marks, fixed on 29 December before any run

`spikes/act-lands-365/acts.fsx` writes plans, takes act 1 as happened as it was planned, and writes act 2: `with` the lands, and `without` them, as today.

**Changed twice the same day, before any run.** Code puts every place that an act adds into the act's land, so the first form of M1 would have passed even if the writer had ignored the land. And the lands are now drawn before the plan, so there is one wording and not two, and M0 is new.

- **Tuning lands** (may be run again, wording may change): the bogs, the bridge, the charcoal forest, the tide farms.
- **Unseen lands** (run once, after the wording is fixed): the ship-breakers' port, the cider valley, the cheese caves, the hanging houses, the valley of the long bones, the painted streets.
- **What counts as in a land:** a place of the land's own four, by code. A place that the plan or the act added counts only if both readers say that, by its words, it belongs there; on the tuning lands I read it myself.
- **M0, plans:** act 2's turning point lies in act 2's land in at least 16 of 18 plans of the unseen lands (three for each). The others are read: each lies elsewhere because of somebody or something of act 1. Act 1's turning point stays in the first land in at least 16 of 18. Act 3's is reported.
- **M1, smaller events of act 2, unseen lands:** at least 9 of the 18 are in act 2's land, and at least 5 of the 6 stories have one there.
- **M2, two blind readers, unseen lands:** each reads both plans of each story, not told which is which, and says of each whether act 2 hangs together with act 1 and the aim. The sheet says of each place which land it is in, and how far off. Of the 12 answers for each side, the one with lands has at most 1 fewer yes.
- **Reported, no mark:** people whom an event in the new land needs and who are still in the old one.
- If M0, M1 or M2 fails, it is not merged in this form. A run that breaks off for the machine's sake is played again whole.
- **Not tested by these marks:** the play itself: the way told, the march, the arrival, the event given there, and how many pages pass before the way is told. Two or three played stories come after the marks and before anything is called live.

**Added the same day, after two runs on the tuning lands and before the unseen ones.** Ryan: "Don't we have an arc, divided into three acts, each assigned a map? In that case, how can act 2 things happen in the act 1 area?" So it is a rule in code, and no longer only a wording:

- **The rule.** As act 2 or 3 is written, each of its events, turning point and smaller ones, is checked. One whose place or words lie in another act's land, or that has no place, is asked for once more by itself, with the reason. If that fails too, code gives it a place in its own land, but only when its words name no place elsewhere. Else it is left out, and another event turns the act; with fewer than two left, the act is written again after the next page. The reviser may put no event in another act's land, nor one without a place in an act that is written.
- **Why not a closed choice of places in the planner's answer.** An event's only field for its place is `Needs`, a list of cast names that the same answer makes up, so no closed list can be given for it. A field for the place would be a new one, and new fields broke the planner twice.
- **What stays possible.** Words that only mention another land ("the man from the bridge"), people and things of act 1 in an event of act 2, the road back, and side jobs.
- **H, a hard mark:** 0 events of acts 2 and 3 wait in another act's land once their act is written (before that none waits anywhere), unseen lands, by code. The code that counts is the code that enforces, so I also read every event whose words name a place of another land.
- **What code cannot see:** an event that is elsewhere by words with no name in them ("the bridge lurches"). It is asked for again as one with no place; if it stays so, code puts it at the land's first place. Reported: how many were asked for again, placed by code, or left out.

### 3c. What the played stories must show, written on 29 December before any is played

After M0, M1 and M2, and before anything is called live. Three stories, each in another of the unseen lands, played by the bot that follows the story (24 turns), from the page on which act 2 begins. Act 1 is taken as happened as planned, since playing it out would mostly measure act 1.

| | Must show | Pass |
|---|---|---|
| P1 | the way is told: a won look or an answer names the long road and its length, and the map then has the road | within 10 turn pages of act 2's first, in all 3 |
| P2 | nothing before that: no page, choice, prompt of the storyteller or map names the new land or a place in it | 0 leaks in 3 |
| P3 | the march: once they set out, the pages tell a march of the right number of days, and the log has the party at the land's first place when a page tells of the arrival | in every story that sets out, and at least 2 set out |
| P4 | an event of act 2 is given in the new land, at its own place, with whom it needs | in at least 2 of 3 |
| P5 | nobody is in two places, no place is made twice, no broken rule of the log (`Invariants`) | 0 |

P1 and P2 are counted by code and then read; P3 to P5 are read against the log. A bot that never looks or asks cannot fail P1: such a story is played again once, and that is said. A failed mark is recorded and not moved.

**What was not known on 25 December** (3a and 3b replace this and the test below). Act 2's turning point is written before page 0, so it knows only the first land. The detail may stay with it at home, and then the new land is scenery. Ryan, 25 December: the land should "support the story, not sit alongside it."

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
