# A bug read of the turn from one act to the next

30 December 2026. Code only, no model. It follows `story-read.md`, `travel-read.md` and `act-journey.md`, and does not repeat them. Each mend has a test that failed without it (`NextLandTests`, "nothing of one land is in the other").

The counts are over the saved stories of #365, #516 and #560 in which a second land was made: 83 stories, 54 of which went there. Many are replays of a few stories, so read them as "it happens", not as a rate. Only 5 have ten pages or more in the new land. Scripts: `spikes/act-turn/`.

## Mended, worst first

| What a player met | Cause | Mend | In saved stories |
|---|---|---|---|
| They reach the new land, and nobody there ever says where the act's event is | the road to the land was told in the event's name, and the way to an event is told once. So its own way was spent before they set out | the road to another land, known by its words, does not count as the way to the event (`World.farRoad`) | 59 tellings of a road that was then taken. In 5 stories that event never came, though they went on for 16 to 40 pages after they arrived. In 3 of the 5 the act ended by its turning point without it. With the mend none of the 59 spends it, and in each of the 5 the way is the next to be told, on 4 to 41 of the pages there |
| No road to the next land, so no way on | the player gave the first place of a land another name in its file. The road starts from the place with that name | then it starts from where the party stands in that land, or any place there (`NextLand.gateOf`) | not seen |
| Whoever knows of the next act's event stands in the land they leave, days from it | the people of its clues were made where the party was when the act began | nobody is made while the act is in another land; they are made once the party is there, also those of an event opened on the way (`StoryArc.unsited`) | 38 of 244 people and things, in 38 of 56 stories |
| In the new land the pages still turn on the scene of the old one | a scene ends only when its question is answered, and here it cannot be | a scene from another land is over, and the next page is told so (`Notebook.advance`) | 327 of 387 pages in a new land |
| Secrets of the old land hold both places of the notebook, so the new land gets none. After six pages their clues turn up there, days from what they are about | a secret out of reach was moved to "anywhere" | **in part:** it waits, and takes no place, while its clues that have a place are in the other land (`World.parked`). Back there, it goes on | on 316 of the 387 pages; with the mend on 223 of them still, see below |
| Somebody they left days ago is to be brought back into the story | the call-back asked only how long ago they were met | only somebody or somewhere in the land where the party is (`StoryArc.callback`) | 40 times, in 23 of 54 stories |
| Somebody of one land walks into the camp in another, and the next act's night comes before they have set out | a night event asked nothing of the land | none while the act is in another land, and a visitor must live in the act's land or be with the party (`Night.due`, `Night.free`) | not seen: no night was told in these stories |

What the plotter and the Resolver read changes in a new land, and nowhere else. No model has played a story with these mends.

## Mended after the read (31 December)

- **A sequel's first place belongs to no land, and a stop on the road back put it in the old one:** now it stays apart (`Evolve.joinRegion`). A wrong name on a map, no more.
- **The new land's first page was told the plan's own words for the turning point,** also when a page had only told of it in its own way. Then it is now told that page's summary (`ArrivalPrompts.newLandNote`).

## Not mended, worst first

1. **A secret whose clues can all turn up anywhere comes along to the new land.** It holds one of the notebook's two places, so the plotter writes none of its own for the new land until this one is earned. The act's own clues are not touched. On 223 pages of the 387; on some of them only because the log was played before the mend, which had already moved the clues. To mend it a secret must remember its land: a new field in the log. Decision: worth it, or let the party bring its open questions along? I would leave it until a story is played with these mends.
2. **A foe at the far end of the long road counts as next door** (`Dangers.standing`). It strikes only after a page that shows it threatening the party, so nothing comes from nowhere.

## The fresh reader

It found no way for the party to be stuck, and three gaps in the mends, all closed with a test: people of an event opened before they set out were made by nobody (5 of 71 arrivals, and a night that waited for one of them never came); an act whose land's file is gone lost most of its nights; and one clue without a place kept a whole secret open. The road is now known by its words, because an unbound place or a sequel's first place could mislead the check. It also found the first point of the list above.

## Traced and found right

- **The act's end:** by its event told, lost, or read off a page. A lost turning point gets a new one as the act is written. An act that fails to be written is asked for again after each page, and its road waits for it.
- **The road:** told once without a won roll, and laid on the map; told again if a page only named it. Refused, it stays on the map. Walked back, the old land is as they left it. Act 3's road starts from act 1's land if they never went to act 2's.
- **The land:** no page names it before it is told. It is made once, though the act's text fails. A land whose file is gone, or the file of the land before it, falls out of the plan: the act then happens where they are. Its events always have a place in it.
- **Who comes along:** companions do. A captor, a fight or a dying hero bars the road and says so. Somebody they escort comes by the quest's own words; the rest are told as staying.
- **Side jobs:** one left open in the old land stays open there, and does not stop the new land's towns from having their own. That holds for jobs with a place, which are all that code deals now. A job without one, from an older story, does stop them while it is open; none of these stories has one.
- **Promises:** one left in the old land stays owed, and only whoever made it pays it. It ends if they die, and it can begin the next book.
- **The end of the book:** never on a march or in a fight. A sequel's plan that fails fails its opening, which may be begun again.
- **The plan is not shown:** the map has a land only once a place of it is seen or its road is told; the DM screen has the arc behind its spoiler switch only.

Not read to the end: chapter titles and the picture of a page that arrives, as leaks of a name.

## Played: the marks, written before the run

Six saved stories, each from the page before an act ends (`evals/scenarios/act-turn-1` and `-2`; four ends of act 1, two of act 2), the same eight inputs, one seed, on two builds: `base` is `ebf11881e`, `new` is this branch with `origin/joined/mechanics` in it. The new build differs by more than these mends. The marks are for `new`; `base` is told beside it. By code: `spikes/act-turn/play.fsx`. By a reader who does not know which build is which: the pages.

- **P0, enough to judge:** the act ends and the party reaches the next land in at least 4 of the 6. Fewer: the run shows nothing of the land, and says so.
- **P1, the event can come:** in every story that arrives, an event of the new act has come there, or its way is next to be told, or it waits where the party is. None is lost by the crossing.
- **P2, the old land stays behind:** on pages in the new land, nobody of the old one stands there, no scene of the old one is still open, nobody of it is called back (code: 0), and no page has somebody of the old land act or speak there (reader: 0). To remember or name them is no fault.
- **P3, the plan is not shown:** the land is not named before its road is told (code: 0), and no page tells what only the plan knows (reader: 0).
- **P4, they can always go on:** no page fails, and after the road is told, going there works or the page says what stops them (reader: 0 pages with no way on).

## Played: what came (31 December, one seed, Normal, both builds side by side)

Runs `20261231-010105-365-turn-new-1`, `20261231-010807-365-turn-new-2`; base `20261231-005236-365-turn-base-1`, `20261231-010142-365-turn-base-2`. The new build is `b357b729a`: `8e966a93e` of `joined/mechanics` and the two mends. What was merged after it was not played. All 96 pages were written. About 23 minutes of GPU.

| Mark | new | base |
|---|---|---|
| **P3, the plan is not shown** | **missed: 1 page** (land named early: 0) | 0 sure pages (land named early: 0) |
| P0, they arrive | 5 of 6: in one, **the act's end was put off** | 6 of 6 |
| P1, the event can come | 4 of 5 by the mark's words, the fifth beside them; none lost; **none came yet** | 6 of 6, none lost; it came in 3 |
| P2, the old land stays behind | code 0, reader 0 | an old scene open in 4 stories of 6; 1 page with two people of the old land |
| P4, they can go on | 0 pages with no way on; the reader's sure pages where a wish is passed over: 1 after the road is told, 3 before | 0; 0 and 0 |

- **P3, missed.** `cider-43`, page 47: at the inn a messenger tells that a violet mist has swallowed the arches of Rib Road, which is the event planned there. The plot step had planted those words as a clue ("a messenger reports a haze rolling through the arches"), so a clue gave away its event. The clue was written on a page of the crossing, so whether the crossing has a part in it is open. Not mended.
- **No event of the new act came on the new build in 3 to 5 pages after they arrived.** One seed cannot tell whether that is the build or the dice: the acts are planned anew in each run, so the events and their places differ from base. What held an event that was due: "We go on to X", typed by my script when they were at X already, was read as leaving (3 stories); "We go on with it" was read as perhaps leaving (1); the page went to a person with a job to offer (1); the page was given the event and left it out (`cider-9`, page 15). Each time it can come due again.
- **A page in the event's place is at times read as if the party had left it** (`eventcheck`), and then nothing is due on the next page. On three pages of two stories the page ended on a clue to another place ("a scrap of torn cloth had snagged on the way that led to the Splitting Sheds": NO 1.00, in Railfoot). That the clue is the cause is my guess, not measured. Not mended.
- **`painted-7`: the event that ends act 1 was given to page 8 and half told, and the act did not end in the seven pages after.** The page's summary has the leaking prop that spells the next land's name, and its page has the prop and the scroll. The beat has only the prop, and the beat is what is read (`StoryArc.takenUp`), so the event went on waiting, as it is made to. On base the same words were a plain walk with no rolls, and the event was told whole. On the new build a typed walk is taken first (#574), and the page also rolled two checks for deeds the words do not name; the beat was filled with those. I took that for the likely cause, but a trial of 15 more such pages told the event on all 15 (`walk-checks.md`): why this one was half told is open. The rolls themselves are mended. After that each line of my script was read as leaving ("where should we go next", "We go to Left Gate", which nobody had named), so the event was held, and three pages kept the party in the square and never said why. The next land's name is on none of the pages 8 to 15.
- **`cider-15` and P1:** no event came there, the ways to all three smaller events were told already, and only the turning point waits where they stand. The mark's words do not name that case. The party has three ways to go, so I call it no fault.
- **A wish passed over** (reader, sure): `cider-15`, page 21: "ask somebody here what is going on", and nobody is asked or answers. There were other ways to go.

**What it shows:** once an act has ended, the crossing holds. The road is told once, the march arrives, nobody and no open scene comes along, and nothing is lost. **What it does not show:** that events come soon enough after it, nor either of the two mends of 31 December: no story here is a sequel, and in each the turning point was given to its page, so the note's new words were not used. Those two rest on their tests.
