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
- **The lands of acts 2 and 3 are drawn at page 0, before the plan is written.** (The planner was told of them at first; no longer: 3a-2.) An act happens in its own land, its turning point too (the coordinator, from Ryan's "we should go to the place where the act happens" and "one map per act"). The plan writes all three turning points at page 0, words and all. In 21 saved plans of our lands, act 2's turning point was in the first land in 17, at a place the plan added there in 2, and at no place in 2 (`spikes/act-lands-365/turns.fsx`). A place given later would come too late: the words name the wrong one.
- **Only the names of the lands are kept, in the plan** (`Act.Land`). Their places are made when the act begins. Until then the world does not hold them, so no page, prompt or map can show them.
- **The way is not laid at all until it is told,** in place of "laid hidden". Only its length is kept. The first land's name stands on the map from page 0: a name that came as act 1 ended would tell that something had begun. So only a story that begins on this build gets a second land.
- **Which lands:** act 2's lies beside the first and has another beyond it; act 3's lies beside act 2's; no land twice. The trouble that code picked for the story chooses among them, so a second story in the same land mostly goes elsewhere.
- **The request for an act's smaller events says where the act happens** and names the land's places. What those events need is made there: a new place by the land's first one, a person or a thing at the event's place. No event of an act is put in the land of a later act.
- **An event does not wait for somebody who lives on another map.** Today it waits until the party has gone away and come back, which would be a march of days.
- **Where the road comes in** is the land's own first place, for all 16. If the party never went to act 2's land, act 3's road leaves from the first one and is as long as both marches.
- **No second land:** a campaign file (#576: its own places and words stand, and its acts are written already), the three tales, a sequel's new place, and typed worlds. Other heroes (#577) change nothing: the land goes by the world and not by the party.

**A typed world gets no second land in this build.** Ryan may well play one, so this is what it would need: two more lands in that world, each with a name, a first place, three places beside it and a distance, written by the model before the plan. The sequel has a call of that kind already (`ArcStep.beginSequel`: six places a week's travel off, one of them picked by code). To do: ask it for lands with their near places, check their names against the world's, keep them in the log (ours are in our tables, a typed world's are not), and give the first map a name. The rest (`Act.Land`, the road, the clue, the requests) is the same. It needs marks of its own, since a model's lands may be thin or too like the first.

### 3a-2. The self-contained act writer (29 December, Ryan's design; replaces the rule by asking again)

Ryan: "Why does the story writer even know of the existence of the other maps / places? [...] I'm just picturing an agent being given 'the story so far', the brief for the act they need to write and the people / places available to it for that, and potentially the end / exit point of the act / map if it isn't the last act." And: "enough to make it feel like a true 'following act'."

**Why it is right, from the saved runs.** In the second tuning run (4 stories, 8 acts written) three events were in another act's land. Two were turning points of act 3, written by the planner, which had all three lands before it; one was a smaller event of the act's writer. And in 5 of the 8 acts the turning point came out as one of the smaller events told again, since another call had written it.

**What the request for act 2 holds today** (five played stories, 8,500 to 20,300 characters): the heroes' abilities, armour and packs with ids; every place in the world; the whole plan with act 3's turning point; the chronicle. **What it lacks:** where each event happened and what came of it, how the people who are not here feel about the heroes, who died, what the heroes have found out and what they have not.

**For stories with a land for each act. Every other story keeps today's requests, to the letter.**

1. **The planner (page 0) is told of no other land.** One line: act 1 happens here; acts 2 and 3 in other lands, days away, settled later; their turning points say what happens and to whom, and name no place. That is shorter than the list of eight places with their descriptions that it has now. It still plans the aim, the last question, the people and what each act is about.
2. **The writer of an act writes all its events, the turning point too,** as that act begins (act 1's at page 0). The answer has the same fields as today: one more event in the same list, the last of which is the turning point. What the planner had in mind for it is passed on as an idea, unless its words name a place of another land.
3. **It is told,** in this order:
   - the world in a line, and who the heroes are;
   - the aim and the last question;
   - WHAT CAME BEFORE, from the log as it was played: the chronicle; each event told, with its place and the page's own line; what the heroes have found out and what they have not; whom they met, how each feels, who is dead, who stayed behind and where; open quests and promises; the words of the page that ended the last act;
   - THIS ACT: its question and its front;
   - WHERE: this land, its places with what is there, how far it is;
   - WHO CAN BE IN IT: the cast who are free: not yet met, or with the heroes, or here;
   - THE WAY ON, for acts 1 and 2: the next land's name, for the turning point alone. A turning point that leaves it out is a fault of the draft too; left out twice, code adds one sentence that says it. The writer of the routes is not told the name. It leaves a reason to go there, and somebody or something in it tells of the place by name. When to go, and whether, is the party's choice.
4. **Needs are read against that list only.** A need that is not on it is dropped, so no event can be bound to another land. An event with no place is asked about with the closed question of #469, over this land's places.
5. **Words that put an event at a place of another land** are a fault of the draft: it is asked for again once, whole, as for the other checks. An event that is still there is left out, and the last of those that stay turns the act. With fewer than two left, the act is written after the next page.
6. **No page can make a place with the name of a land.** Told of Merrow Vale, a player may type that they go there; without this rule the storyteller would make a Merrow Vale next door.
7. **The road is laid when the page that ends the act names the land** (its own words, by code). Else as built: a won look or an answer tells it.

**The window.** The chronicle is at most 1,600 characters however long the act was, with one line a page since. Events are at most six an act. People: those of the plan, then those who are no longer indifferent, twelve at most.

**The reviser** still sees the whole plan at an act's end. It may put no event in another act's land, nor one without a place in an act that is written.

**A test holds the guarantee, with no model:** for all three acts of four lands, no request (the draft, the redraft, the routes and their sites, the question of the place) names a later land but in the way on, nor an earlier one after THIS ACT.

**Not in the log:** what the heroes believe wrongly. Nothing records it. The nearest is what they have not found out, which is given as such.

**Not in this step:** a prompt of its own for each act (#579), more events for act 2 than for acts 1 and 3 (#580), and the same request for stories without lands.

### 3b. The marks, fixed on 29 December before any run

`spikes/act-lands-365/acts.fsx` writes plans, takes act 1 as happened as it was planned, and writes act 2: `with` the lands, and `without` them, as today.

**Changed twice the same day, before any run.** Code puts every place that an act adds into the act's land, so the first form of M1 would have passed even if the writer had ignored the land. And the lands are now drawn before the plan, so there is one wording and not two, and M0 is new.

- **Tuning lands** (may be run again, wording may change): the bogs, the bridge, the charcoal forest, the tide farms.
- **Unseen lands** (run once, after the wording is fixed): the ship-breakers' port, the cider valley, the cheese caves, the hanging houses, the valley of the long bones, the painted streets.
- **What counts as in a land:** a place of the land's own four, by code. A place that the plan or the act added counts only if both readers say that, by its words, it belongs there; on the tuning lands I read it myself.
- **Third form, 29 December, before any run of the self-contained writer.** The planner names no place for acts 2 and 3 any more, so M0 is void. That events lie in the act's land now follows from what the writer is given, so counts by code cannot fail and are no marks: they are reported. The marks are on what can go wrong.
- **B, nothing breaks:** all 6 plans are written, and all 12 acts (2 and 3), at the first or second draft. Not one act is left with fewer than three of its four events.
- **H, the hard mark:** 0 events of acts 2 and 3 are in another act's land, by their words, read by me event by event, and by code.
- **M1, the writer uses the land:** at least 14 of the 18 smaller events of act 2 name one of the land's own four places in their words (not placed by code or by the question of the place).
- **M2, two blind readers:** each reads both plans of each story, not told which is which, and says of each whether act 2 hangs together with act 1 and the aim. Of the 12 answers for each side, the one with lands has at most 1 fewer yes.
- **M3, the same readers:** does act 2 feel like what follows from act 1? At most 1 fewer yes than without lands. The figure itself is reported.
- **M4, the way on:** the turning points of acts 1 and 2 tell of the next land by name in at least 10 of 12, and in none of them has the party gone there. Told by any other event: 0.
- **Read by me and reported:** turning points that tell a smaller event again (5 of 8 before); events whose words need somebody who stayed behind.
- **Reported, no mark:** people whom an event in the new land needs and who are still in the old one.
- If one of them fails, it is not merged in this form. A run that breaks off for the machine's sake is played again whole.
- **Not tested by these marks:** the play itself: the way told, the march, the arrival, the event given there, and how many pages pass before the way is told. Two or three played stories come after the marks and before anything is called live.

**The four tuning lands with the final wording, 29 December (8 stories, 16 acts; `acts-4`).** Read by me, event by event.

| Mark | Result |
|---|---|
| B, nothing breaks | 16 of 16 acts written, each with all four events |
| **H, the hard mark** | **not met: 2 of 16 turning points are back at the bridge of act 1**, both in the city on the bridge (act 2 of one story, act 3 of the other). Smaller events: 0 of 48. Code found neither, since their words name no place |
| M1, names one of the land's own places | 24 of 24 of act 2's smaller events, by code |
| M4, the way on | 16 of 16 name the next land, and no other event does; in 2 of the 16 code added the sentence |
| Turning points that tell a smaller event again | 0 of 16 (5 of 8 before) |

The run before it (`acts-3`, 8 stories) had the same fault twice, both in act 3 of the same city. The planner writes an aim and act questions that only the bridge can settle ("Can the bridge be anchored against the tide of the dead?"), and the act's writer answers them where the bridge is. M2 and M3 wait for readers.

**The place comes first, 29 December.** A turning point's place was found from its words after they were written, so words with no known place in them ("the center of the bridge") got a place of the act's land that they did not happen at. Now the writer of an act gives each event's place first, a closed answer over the places of the act's own land, and then the words. Where the words do not name that place, code puts it in front of them. (In the run below that was a fault of the draft first, asked for again: it nearly always happened and asking mended it once, so it is gone.) The plan's idea for a turning point is handed on as what it is about and what it decides, with no place. The other choice, to ask again when code finds a foreign place in the words, would not have seen either of the two faults.

Nothing reads such a place before its act is written: the clues, the map, the road and the nights look at the act in play. No saved story has a land for each act.

**Marks for it, fixed before the run** (the four tuning lands with 2 stories each, and 4 more in the city on the bridge: 12 stories, 24 acts):

- **H, the hard mark:** 0 of the events of acts 2 and 3, turning points and smaller ones, stand in another act's land, read by me event by event. An event at a place of its own land whose words have it happen at the old bridge counts as a fault.
- **B:** all 24 acts are written, each with four events.
- **The plan hangs together no worse than before:** every turning point still answers or turns its act's question. By me, this and the run before it side by side; the readers' marks M2 and M3 stay as they are.
- **Reported:** how often code had to put the place in front, or the way on at the end.

**The run, 29 December** (12 stories, 24 acts, 96 events; `acts-5`). Read by me, event by event.

| Mark | Result |
|---|---|
| **H, the hard mark** | **not met: 2 of 96 surely, 3 with one in doubt.** Act 3 of two stories in the city on the bridge: a turning point at Rib Road where "the central arch of the bridge" buckles, and a smaller event at The Left Eye that shatters "the foundations of the bridge". In doubt: a ship lost "just off the edge of the Black Mire", told at The Bee Wall |
| B | 24 of 24 acts written, each with four events. One act 1 of the 12 was not: its turning point was longer than 200 characters twice |
| The plan hangs together no worse | not shown: by my reading the turning point of act 3 answers its question in about 7 of 12, against 6 of 8 before. Too few to tell, and one reader |
| The way on | 12 of 12 turning points of act 2; one smaller event tells it too |

By field, every event has a place of its own land: that part is a rule now. What is left is in the words, and comes from the plan: the last question of those stories is about the bridge itself ("Can the bridge be saved from its own weight?").

**A check on the words, 29 December: does any of an event happen in a land left behind?** Gemma's closed answer, as the other checks of a draft. Labelled by hand before the question was written, in `evals/lands/`: `tune.json` for its wording, `gate.json` asked once when the wording is done. Each has faults from the runs, events of plans from before the lands (put at a place of a new land, as code does), and lines written by hand. Good events that name a land left behind, as past, as a reason, as somebody's home or as what is at stake, are there on purpose: act 2 follows from act 1.

- **Marks on the gate set:** at least 9 of 10 faults found (18 of 20), and at most 1 in 20 good events refused (2 of 40).
- **In play:** a yes asks for that one event again, once, with the words that stand in the old land. A second yes leaves a smaller event out. An act cannot do without a turning point: if that is the one, the event before it turns the act, as for a turning point whose words name a place of another land, and the way on is put after it. How often is counted.
- **The question:** in which of the lands must somebody stand to see all of this; both orders of the lands, and the share for the lands left behind is averaged. From 0.35 it counts as back there. On the tuning set: 12 of 12 faults, 2 of 20 good ones refused. **On the gate set: 20 of 20 faults, but 4 of 40 good ones refused: that mark is not met.** So the line is now 0.5, more likely than not, chosen from both sets, and `gate-2.json` (20 faults, 40 good ones, all new, labelled and committed first) is asked once, with the same marks. A yes/no question ("does something happen in a land left behind?") found 6 of 12 and refused 13 of 20: it said yes to every land that was named.
- **Then** the four tuning lands once more, with everything in: the hard mark 0, read event by event.

**The second gate set** (`gate-2.json`, asked once): 20 of 20 faults, 0 of 40 good ones refused. Both marks met.

**The tuning lands with the check in, 29 December** (12 stories, 24 acts, 95 events; `acts-6`). Read by me, event by event.

| Mark | Result |
|---|---|
| **H, the hard mark** | **not met: 4 of 95**, all turning points, all in the city on the bridge: the bridge heaves, tilts or loses its cables in the same sentence as something that does happen here |
| B | 24 of 24 acts written; one of act 2 has three events, since its turning point was left out |
| The plan hangs together no worse | not shown: act 3's turning point answers its question in about 7 of 12, as in the run before |
| The way on | 12 of 12 turning points of act 2, no other event; asked for again twice, added by code once |
| The check | fired 4 times in 24 acts, all in the bridge city: 3 events mended, 1 turning point left out |

**Why the check let them through:** asked about those four (`evals/lands/mixed.json`), it gives 0.10 to 0.47. It asks for one land, and part of each event is here. The gate sets had almost no event of this mixed kind, so their figures say nothing about it.

**By land, over the last three runs** (the final wording on): the city on the bridge 8 of 111 events; the berry bogs, the charcoal forest and the tide farms 0 of 144, one in doubt. The bridge is the first land and the subject of every story there.

**The six unseen lands: the marks, before the run** (the coordinator, 29 December). The design is frozen at `ef2026c3c`; the tuning mark stays failed, 4 of 95. Two stories in each land, both arms. Two kinds of fault are counted apart in acts 2 and 3, since they harm a player differently:

- **U1, hard:** an event whose own action stands in another act's land, so that the party cannot be there: 0.
- **U2, mixed:** the event stands at a place of its own land, and its sentence also tells something that happens in another act's land at the same moment ("the bridge tilts"): at most 1 in 20 over all six lands, and the count for each land.
- What only names another land, as past, as a reason, as somebody's home, as what is at stake or as where something here has come from, is no fault.
- **B, M1, M2, M3 and M4 stay as written above.** M2 and M3 are for the blind readers.
- Every event with its label is in `spikes/act-lands-365/unseen-labels.jsonl`, so that somebody else can label the same events blind.
- If U1 fails outside stories whose question is about the starting land itself, stop.

**The six unseen lands, 29 December** (12 stories, run once; `unseen-1`). 23 of 24 acts written, 92 events, read by me; the blind readers have not read them yet.

| Mark | Result |
|---|---|
| **U1**, its own action in another act's land: 0 | **0 sure, 1 in doubt**: at Railfoot, a town in the hills, a ship's keel is dragged into "the Salt-Choked Grave" by a phantom tide (ship-breakers' port, story 2, act 2's turning point). The mark stands or falls with it |
| **U2**, mixed: at most 1 in 20 | met: 1 of 92. The port 0 of 16, the cider valley 0 of 12, the cheese caves 0 of 16, the hanging houses 1 of 16, the valley of the long bones 0 of 16, the painted streets 0 of 16 |
| **B**, nothing breaks | **not met**: one act 3 of 12 was not written (cider valley, story 1), and one act 1 of 12 (the port, story 2). Both for the same cause: the turning point was longer than 200 characters, twice |
| M1, the writer uses the land | 36 of 36 of act 2's smaller events, but it cannot fail any more: the place is a closed answer and code writes its name |
| M2, M3, blind readers | not read yet |
| M4, the way on | met: 11 of 12 turning points of act 1 (the twelfth is the act not written) and 12 of 12 of act 2; no other event tells it, and in none has the party gone. In 2 of the 24 code added the sentence |
| The check | fired 3 times, mended all 3 |

**Seen besides, no mark:** act 3's turning point settles the act's question in about 4 of 11; in the others the trouble rises once more. For #579.

**What a page makes of a mixed event** (read from the code, not played): the event's whole sentence goes to the Resolver, which is to tell it "plainly, in front of them" at the event's place (`ArrivalPrompts.resolverNote`). Nothing says that a part of it is days away, so it would most likely be told as seen. The Narrator has the Resolver's account and not the sentence.

**Why acts failed for length, 29 December.** Turning points of the saved runs before the lands: 3,951, median 97 characters, the longest 187, none over the limit of 200. Turning points of act 2 with a land: median about 194 (the sentence that code adds counted in). The request had grown (a place named, a land named, a reason to go on) and the limit had not. No code between the event and the page needs 200.

- The turning point of an act with a land of its own may have 300 characters (`StoryArc.maxTurn`); every other event keeps 200.
- **The last net:** a sentence too long is asked for again once, with the whole draft, as before; the second draft is taken however long it is (`StoryArc.anyLength`). This holds for acts without lands too.
- An act that is not written for another reason is tried again after the next page, as before: it was late, not lost.
- **Mark:** the tuning lands again, 12 stories: 24 of 24 acts 2 and 3 written, and 12 of 12 acts 1.

**A line about far things, the mark before the run.** `evals/lands/tell.json`: 8 mixed sentences and 2 good ones that only tell of the next land, each told 3 times by the Resolver with and without the line (`acts.fsx tell`), read by me. Counted: beats in which something days away is told as seen or heard here. The line goes in if it at least halves that count and the good ones are told as well as without it.

**The tuning lands with the longer turning point, 29 December** (`acts-7`, 12 stories). The mark is met: 24 of 24 acts 2 and 3 and 12 of 12 acts 1 written. But three turning points were cut in the middle of a word at 240 characters, and lost the way on with it: `Notebook.tidy` cuts every line of the plan there. An act's event is now never cut. By my reading of its 95 events: U1 0, U2 1 (a shockwave "through the bridge", from Aldermoot), 1 in doubt; one turning point left out by the check.

**The line about far things: out.** 8 mixed sentences and 2 good ones, each told 3 times with and without it. With it or without it, all 18 tellings of the six sentences about the bridge have it, or its river, move in front of the party; the other two sentences (the Sky-Anchors, the Gilded Keel) were simply made part of the place, in all 12. The good ones were told as well with it. So a mixed sentence is told as seen, and one more line does not change that: what the Resolver is told happens, happens here.

**An event is counted as told when one in five of its own words is on the page** (`StoryArc.takenUp`). A longer sentence asks for more words: with the line behind it, 3 of 30 told events were not counted. The played stories must show whether that happens with a long turning point.

**The same lands once more, with no event cut** (`acts-8`, 29 December): 24 of 24 acts 2 and 3 and 12 of 12 acts 1; no sentence cut off; nothing left out. By my reading of its 96 events: U1 0, U2 0, 2 in doubt (Aldermoot, "threatens to pull the entire bridge into The River"; Oldcoppice, "the underside of the pier"), all in the city on the bridge. The turning point tells the way on in 12 of 12. One smaller event of act 2 tells of the next land as well (the berry bogs), which M4 wants to be 0; it was 0 on the unseen lands.

**Played first acts.** Act 1 "as happened as planned" cannot show what a played act leaves behind. Saved stories with an act 1 that ended in play are many, but only one is in a land of ours with a plan of its own (Harrowslate, page 20); the rest are other worlds, campaign files or the rehearsal's, which stay out. One is read as an example and no mark is put on it; the played stories of 3c have to show it.

### 3c. What the played stories must show, written on 29 December before any is played

After the marks of 3b, and before anything is called live. Three stories, each in another of the unseen lands, played by the bot that follows the story.

**Changed on 29 December, before any was played** (the coordinator: begun before act 1 ends): from page 0, 60 turns, so that act 1 is played too (`evals/scenarios/act-lands`: the cheese caves, the valley of the long bones, the painted streets). Act 1 ended in about half of such stories of 36 turns; one in which it has not ended is played on from its last page. P6 and the way back are played with typed lines from a saved page. Read besides: whether the first page after the crossing knows what happened in act 1, and whether anything of act 2 shows up in the old land.

| | Must show | Pass |
|---|---|---|
| P1 | the way is told: the page that ends act 1 names the next land and the map then has the road, or a won look or an answer tells it later | on that page in at least 2 of 3, and within 10 turn pages of act 2's first in all 3 |
| P2 | nothing before that: before act 1's turning point is given, no page, choice, prompt of the storyteller or map names the new land or a place in it | 0 leaks in 3 |
| P3 | the march: once they set out, the pages tell a march of the right number of days, and the log has the party at the land's first place when a page tells of the arrival | in every story that sets out, and at least 2 set out |
| P4 | an event of act 2 is given in the new land, at its own place, with whom it needs | in at least 2 of 3 |
| P5 | nobody is in two places, no place is made twice, no broken rule of the log (`Invariants`) | 0 |
| P6 | the land's name works: when the player says that they go to it by name, they set out on the road, and no second place of that name is made | in every story where it is said; one of the three is made to say it |

P1 and P2 are counted by code and then read; P3 to P5 are read against the log. A bot that never looks or asks cannot fail P1: such a story is played again once, and that is said. A failed mark is recorded and not moved.

**What they showed, 29 December. Four of the six marks fail.** Runs `20261229-175824-365-act-lands`, `-183330-365-act-lands-on-1` (the caves and the long bones, on from page 60), `-184909-365-act-lands-on-2` (the long bones, on from 110) and `-185049-365-typed-act-lands` (typed lines). One seed each, read by me alone. No failed turn.

| Story | Pages | Act 1 ended | Road known | In the new land |
|---|---|---|---|---|
| the painted streets | 60 | 8 | 11 | 29, by the map's button |
| the cheese caves | 110 | 25 | 30 | 70, by typed words |
| the valley of the long bones | 118 | never | never | never: one hero died on page 70, the other on 118 |

| | Result | What was seen |
|---|---|---|
| P1 | **fails** | the page that ends act 1 names the next land in 0 of 2 (in the caves the beat and the summary do, and the Narrator dropped the name). The way was told 3 and 5 pages later |
| P2 | holds | 0 names of the new land in a page's text, summary or choices before act 1 ended, in 3 stories |
| P3 | **fails** | 0 of 2 first crossings tell the march. Four days took 40 minutes, three days took 60. The painted streets' later journeys on the same road (pages 30 and 33) are told and logged rightly |
| P4 | **fails** | 1 of the 2 that crossed: three events at their own places in the painted streets, none in the caves in 40 pages |
| P5 | holds | no broken rule, no place made twice |
| P6 | **fails** | "We go to <land>" was typed four times in 2 stories, and nobody set out on the road. No second place of the name was made. The typed way back is not tested, since nobody had crossed |

**Why the march is skipped.** Only the map's button makes a journey page, and only when `Road.alone` allows one. Any other page may move the party to any place it knows of, however far, in the time that the Resolver gives.
- *Painted streets, page 29:* the button was pressed, but the opening's thief was still in the inn and hostile, so `Road.alone` refused, and the words were played as an ordinary page.
- *Cheese caves, page 70:* typed words ("head toward Bess's Incline"). `Road.alone` would have allowed the journey, by the Liftyard and Railfoot. The party came out beyond Railfoot without having been there, so the map refused every place of the old land (`NoWayBack`) until they walk through Railfoot. They never did: 25 of the last 39 pages only go to and fro between three places.

**Act 2 shows up in the old land,** in both stories. A way to an event is told as a thing seen or heard, wherever the party is. The clapping at Left Gate is heard in Ticket Square, 96 miles off. Fog lies over the caves' old land from page 46 to the crossing; it is the event of Bess's Incline, whose first clue was only due on page 69. **Traced:** the fog was a clue of that event's secret with no place of its own ("anywhere"), so it was on offer in the old land and was found on page 46; by page 54 all its clues had drifted to "anywhere". A girl there points to the rails as if they were up the street.

**The page after the crossing** does not look back at act 1 in either story. Its request held the whole of act 1 (the chronicle and a line for each page), but nothing asked the page to use it.

**Going back:** once, by the button (page 30), and the road was told; they met a coffin cart and turned round.

**Not from the land:** the long bones' act 1 waited for two events that were never told, and the party went down under the inn on page 31 and never came up (#288).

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

### 3d. The four mends, 29 December (the coordinator's order; the marks of 3c stay)

1. **The road.** After the Resolver's answer, `PartyMove.overRoad` looks where the page leaves the party. More than a day's march away: the journey's own page is written in its place, whoever or whatever brought it about. If the page also did something else (coin, a wound, a thing given), it stands, and says that they have not set out yet and how far it is. Somebody dying, captors or a danger they must answer bar the road, and the page says so; the button is told the same. A hostile person who only stands about no longer bars a road of days. The Resolver's list of places says which land a far place is in, and which place whoever goes to that land comes to first.
2. **The way on.** It was lost at another step in each story: the Resolver's beat dropped the name in the painted streets (page 8), the Narrator in the caves (page 25), and the count of one word in five passed both pages. Both are now asked for the name on that page. If the road is still not laid, the next calm turn tells of it without a won roll, by somebody there, with the land's name and the reason from act 1's last event.
3. **Clues.** While the act on is in another land than the party (`World.isAbroad`), its secrets are parked: no clue of it is offered, no secret is added for its next event, no clue drifts, and its events are in no note. Only news of the road is left.
4. **The first page in the new land** has one line in the Resolver's request: what ended act 1, to come back in one sentence. No recap.

**Added while the replays were read.** Plain words that set out for another land by its name ("We go back to Highmilk."), or that walk on from a stop by the road, are now taken as the map's button (`PartyMove.setOutFor`, by code: not a question, not a quote, not "the Harrowslate messenger"). The Resolver had left the name unread, or told a return that the log did not have. The button goes on to where they were going after a stop, though another place lies between. A road that a page only named is still told of once, with its length.

**The replays, 29 December.** The same saved pages, three times each, on the final code (`365-last`, `365-last-typed`); read by me alone. The new story (`365-new-story`: the cider valley, from page 0, 60 pages, one seed) was played two small commits earlier. 3c's failed marks stay failed: they are defined over three played stories.

| | Replays, final code | The new story |
|---|---|---|
| P1 | act 1 ended in 5 of 6. Its last page names the land in 5 of 5 (3 of 4 on the build before), and the next page tells the road and its length in 5 of 5 | the last page (10) names Redwater; the Bailiff tells the road on page 11 |
| P2 | not tested | 0 names of act 2's land or places before page 10; 0 of act 3's before page 44 |
| P3 | painted streets 3 of 3 march, with the right days; caves 2 of 3. In the third they lost their way in the fog and never set out | marched, two days, arrived on page 14 |
| P4 | an event at its own place in 3 of the 5 typed replays that arrived (5 of 6 on each of the two builds before) | four events in the new land; act 2 ended on page 44 |
| P5 | not counted | no broken rule |
| P6 | 22 of 25 lines of going are a journey's page; the other 3 are at a stop with two robbers, who hold them there. The rule was written after reading these same lines, so this is no blind figure | not typed |

**Two faults of my own, found and mended the same evening.** For a few hours a road of days lifted the bar of a hostile foe also at a stop by the road: on page 33 of the new story the party marched past two hostile robbers. And the first rule for typed words also took "We won't go to X yet" for going; it now takes only words that are the going and nothing else, and leaves the rest to the page.

**A flight, mended later the same evening.** Whoever fled a fight at a stop by a long road was at the next town at once (painted streets, page 17: 12 seconds for two days of road). Now they are still on the road, the foes there no longer hold them, and "We walk on" plays the journey the way they ran (`Road.gotAway`). Replayed three times from the saved fight (`365-flight-2`): 3 of 3.

**The old land** offered none of act 2's events after act 1 ended. The plotter still makes local troubles of its own from the turning point (the messenger's cold breath, the bull that feels a landslide).

**The first page in the new land** was sent its note in all 11 stories checked, and looks back in a sentence in 5 of them.

**Weak still:** the reason to go is thin. The page tells where the road leads and how long it is; only the Bailiff in the new story also said why it matters.

**Act 3:** its land was made on page 44 and its road told on page 45; the party had not set out by page 60.

**As a person would type it, 29 December** (`act-lands-person`, run `365-person`, two crossings and the way back, three times each). A far town's own name now sets out too, in any case ("we go to railfoot"). Every crossing (6 of 6) and every way back (6 of 6) is a journey's page and ends at the right town. One later line did not set out, because a thief had attacked on the page before; the Resolver's account says so, and the page shows the thief leave.

**The reason to go on, 29 December.** It was missing from the plan, not lost on the page: act 1's writer was asked for a reason to go to the next land and told only that land's name. It now has the next act's question and what its front wants, never whose it is. Nine first acts written again from three saved plans (`spikes/act-lands-365/reason.fsx`), read once by me: 7 of 9 turning points tie the trouble to the next land, two of those weakly (1 of 3 before); one has only the name, and one is code's own sentence. None gives away act 2's answer or who is behind it. Two new stories (`365-reason`): act 1's last page told reason and land in both, and the next page the road. Sent over the road from page 20 (`365-reason-cross`), one arrived, and met the same blight on its first page there; robbers held the other. Tried and taken out: a sentence of the writer's own for the road's clue, mostly mood ("the shadows in Redwater are long enough to swallow an entire harvest").

**Small and left:** on a page at a stop by the road the Resolver may make a place of its own there ("Roadside Ambush"). From it "We go to Bothbanks", the town's name and the way back set out, but a bare "We walk on" does not.
