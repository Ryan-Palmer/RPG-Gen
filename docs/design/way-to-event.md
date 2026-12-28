# The way to an event: one build (#469)

27 December. Coordinator, after four rounds on the plan's wording (`event-place.md`): the plan stays as today, and the way
is made in play.

## The check before the build (no model)

15 saved stories of 20 pages or more (rehearsal, pilot and the 3 old-arm stories), `spikes/clue-ahead-469/replay.fsx`. A
further event: a waiting act-1 event after the first, at a place other than where the party stands.

| Per story | Today | A clue at any earlier place (upper) | One clue, at the start (lower) |
|---|---|---|---|
| pages with such a clue on offer and a won look or question | 0.5 | 3.5 | 2.1 |
| further events that get such a page (a clue is found once) | 0.3 | 1.1 | 1.1 |

Above the coordinator's line of about one a story, but not by much: **about one further event a story can be helped.**
Events with no place (1.1 of 3.0 a story) are not counted. A won look puts a clue on offer; it does not make the writer
give it (the way-on count: 13 pages on offer with 3 wins, 1 found).

## The build

1. The plan's request is unchanged. An act-1 event or turning point with no place gets the closed question of
   `event-place.md` (arm Q) over the start and the cast's places. When NONE wins, the place with the best odds is taken,
   so an event always has a place.
2. Each act-1 event after the first has a clue at an earlier place (the start, or an earlier event's) whose words name its
   own place. The routes call is told so and asked again once (the check of `plans.fsx`); what is still missing, code
   writes: "Word of <place>: <lead>".
3. Such a clue is on offer whenever the party stands at its place, whatever the aim is, one a page, until found.
4. The event is told once (`event-given-once.md`).
5. A place and a thing of one name are both kept in the cast.

## Marks, set before the build code and before any run

Bell and Compass, the follower player, 36 turns, normal, eval mode, two lanes. **Old:** `v2` at `3f03464ee` with the
follower, the 3 stories made today and 3 more (Compass 2, Bell 3, Compass 3). **New:** this branch with the same player,
6 stories (seeds 1 to 3 of both). `v2` has since added one question in fights, which the old arm lacks.

| | Mark (over 6 stories) | Bar |
|---|---|---|
| E1 | Two blind readers (`spikes/event-stories-469/reader.md`): act-1 events shown, counted when both say so (4 a story) | new at least 4 more than old |
| E2 | Places the party came to with a reason on an earlier page (`spikes/clue-ahead-469/reader-why.md`, both say do or sight) | new at least 6 more than old |
| E3 | The same, where both say **do** (why did they go on) | new at least 5 more than old, and at least twice |
| E4 | Failed turns, broken rules, act-1 events with no place in the new plans | 0 |

The bars are mine; the coordinator named the three things. **Only a large change can show:** 6 stories a side, and the
replay says about one further event a story can get a clue on offer. E2 has little room for its share: on the 3 old
stories one reader found a reason for 9 of 10 moves, most of them a sight (7), so only more moves can raise it.
Reported, no bar: clues at an earlier place offered and found; whether the party went there next. Stop rule as before: a
story with under 3 places stood at stops the arm.

**The brief, tried on the 3 old stories** (two readers, before the build): a reason for 9 of 10 moves, both; the same
do/sight/none for 9 of 10; both "do" for 2. The brief's last paragraph was added after the trial.

## As built (before the review)

- `StoryArc.ways`, `withWays`, `wayOnOffer`, `unsitedWays` (`Arc.fs`); the question and the second routes call in
  `ArcStep.detailWith`; `WayFound` when the clue check reads the page as giving the clue.
- A found clue does not earn the event's lead: the clue's own words name the place.
- **Every act-1 event now has a place, so the beat question ("has it happened?") is no longer asked for act 1.** An event
  is told at its place (`event-given-once.md`) or not at all: one that the party meets elsewhere is not noticed.
- With no odds (the call failed) the event is put at the start.
- A clue at an earlier place is on offer outside combat whatever the aim, so a page can hold it beside the aim's clue.
- The compass and skirmish recordings replay, but hold no answer to the new question (a miss is taken as no odds).
- A clue found this way is not given to the notebook again when its event becomes the aim.
- A pushed event comes to the party wherever it is, so the beat question is asked about it like any other.
- Core's arc tests had not run on this branch since the arrival tests were added (their `[<Tests>]` mark had moved to a
  private list). Four of them took `a1` for a smaller event; it is the turning point. All run and pass now.
- Not tried: the map's way to a further place when the party stands at an earlier event's place (the places are made
  with a way from the start).

## After the review of `144dcc8a5` (before any story)

A fresh reviewer read it; the coordinator sent eleven points. Ten are mended, each with a test or an existing one
(number 7, "given" counts though the page drops it, stays as known).

- One event a page: after a page that was given one, no other is made due.
- A placed event is never pushed at the party, and once its lead is earned the story's aim moves to another. The old
  "next turn" line stays off for it. An event met elsewhere may so come once more; no question is asked for that.
- "Has it happened?" is read over the pages since the party came (the last 8 at most), the opening included.
- **An event waits for the people it needs** whom a page has named and who live elsewhere. The dead are not waited for
  (the beat is lost and revised), nor is one whom no page has named. **So that nothing blocks for good:** when the party
  has left the place and come back, the event comes without them. A person who stays away holds it for that one visit.
- The turning point's count follows the story's length; after a turning point the way leads into the new act only; a
  turning point given to a page gets its act's revision; a failed place question and a failed second routes ask are
  problem lines; a found clue removes itself only; the DM screen keeps the arrival question and what happened for
  spoilers.

## The old arm is played anew (written before any old story of it was run or read)

`v2`'s map now shows the places next door before a page names them (#536, `cce328b81`), which the new arm has merged.
The 3 old stories of this morning ran without it, so a move by the map's button would differ by that alone. So: **6 old
and 6 new, both on `v2` at `cce328b81`** (frozen for the whole run), the same follower, the same seeds, one old and one
new side by side in the two lanes. The 3 earlier old stories are not counted. The marks and bars stand as set. 96 GPU
minutes (coordinator, 27 December).

## The first two new stories (27 December): the arm stops

New build `e8dd98adb`, seed 1, 36 turns, runs `20261227-151418-way-new-bell-1` and `20261227-151437-way-new-compass-1`.
Read from the logs; no reader.

| | Places stood at | Clues at an earlier place found | Events happened | Act 1 |
|---|---|---|---|---|
| Bell | 7 | 0 | **0** | open |
| Compass | 3 | 3 (pages 2, 4, 8) | 2 (pages 6 and 24) | open |

**Bell trips the stop rule** (no event at all). This morning's old Bell 1, on an older `v2`, had no event either (5 places,
36 pages), so Bell shows no loss against today: it shows that the build added nothing there.

**Why, from the logs** (`spikes/clue-ahead-469/acts.fsx`, `trail.fsx`):
- The only clue to a further event at the start (Fish Market) was on offer for page 1, the page on which the player
  pressed the button away. It was on offer on no later page, and no page names the Fish Market.
- The places are a star round the start. Once the party had gone on, the map had no button for the Shuttered Chapel.
- The party **was** told of the Chapel: the story's aim worked as before (clues on pages 8 and 10, a second lead earned
  on page 20), and page 8 names "chapel". It could not go there from where it was.
- Every act-1 event now has a place, nothing is pushed and the beat question is off, so nothing can happen away from
  the event's own place.
- **The first-listed event gets no clue at an earlier place.** "Each later event" was read as "after the first in the
  plan's list", which is an order of play in the spike's plan and not in today's. Bell's Chapel and Compass's Ferry
  Landing, 2 of the 5 smaller events away from the start, had none. A fix would give one to every event away from the
  start.

**Compass** works where it can: the clue found on page 2 names Cave Mouth and the party pressed the button there on
page 3. Page 6 shows the second event (three men with lanterns in the Pine Woods). Its miss: the clue to the Ferry
Landing was found on page 8 in the Pine Woods, whose one way leads back to Cliff Foot. The party never stood at the
Landing, which holds 2 of the 4 events, the turning point among them, so act 1 could not end.

No old story was played. The old arm is built (`claude/event-469-old`).

## The mend: a clue follows the party (written before any new run)

Coordinator, 27 December: a clue that lies where the party no longer is, is no clue; a clue belongs to its event.

- Where no unfound clue of the event the story leans toward lies where the party stands, one lies there: with a friendly
  person if one is there, else as a thing or sign. Code's words ("Word of the place, and of the way there: the lead").
  Not at the event's own place, not in a fight or on the road, not once a way to it is found. No page count, no push: it
  is told only as any clue is, on a look or a question that wins it.
- It is worked out from the world each turn, so it follows the party on arrival and a dead friend blocks nothing. The
  clues made at the start go first.
- Found, a way opens from that spot to the event's place, so the map has a button.

| Pages a story with its clue on offer and a won look | Stories | Before | With the mend |
|---|---|---|---|
| Saved whole stories (rehearsal, old arm) | 15 | today 0.5; earlier design, best case 3.5 | **6.4** (events that get one: 1.1) |
| New Bell 1 | 1 | 0 | 12 (3 events) |
| New Compass 1 | 1 | | 4 (2 events) |

(`spikes/clue-ahead-469/replay.fsx`. Saved pages were not played with the clue, so this counts chances, not finds.)

**Not met by this:** a found clue's way starts where it was found. If the party walks on before pressing it, the place is
named and can be typed for, and has no button from elsewhere. The recordings (`compass`, `skirmish`) miss since the clue
now shows in the Resolver's request; to be re-recorded at a landing.

### Two faults found before the second run (no GPU)

- **An opened event could lose its teller.** On the saved Bell the Chapel's lead was earned on page 11, the story's aim
  moved on, and the Chapel had no way after that. So an event whose lead is earned and has no way found comes before the
  aim. This widens "the aim's event".
- The way opens from where the page leaves the party, so the button is there; a place found by name is bound, so the
  event can come there.

Count after the mend, pages a story with its clue on offer and a won look: saved stories 6.4 (today 0.5), new Bell and
Compass 11.5. Events that get one: 0.9 and 2.0 a story; the replay cannot find a clue, so it does not move on to the next.

**The second run.** New arm: the branch at the tip that holds this text, labels `way-new2-…`. The two stories stopped
above are not counted. Old arm: `claude/event-469-old`. Both on `v2` at `cce328b81`. The stop rule is as before.

### The second pair: stopped again

New build `09f4ff77c`, seed 1, 36 turns: `20261227-155022-way-new2-bell-1`, `20261227-155042-way-new2-compass-1`.

| | Places stood at | Won looks or questions | of them with the build's clue on offer | Ways found | Events happened |
|---|---|---|---|---|---|
| Bell | 2 | 13 | 11 | 0 | **0** |
| Compass | 8 | 16 | 5 | 2 | 2 |

**Bell: the stop rule again.** The party left the start on page 1 for the Customs House and stayed there to page 36. The
two nearer events wait at the start. The moved clue ("Word of Saint Orla's Steps, and of the way there: ...") was on
offer on 11 won looks and never told: an offered clue is the Resolver's to give or not. The map had a button back on 24
pages; the player that follows did not press it, having nothing that told it to. The event at the start and a party that
walks away from it is a case where the clue's words (the way to where they came from) say nothing new.

No old story was played. About 15 GPU minutes of the 98 are used.

## Code tells the way (coordinator, 27 December; written before its runs)

Offering the clue gave 0 finds on 11 won looks, so the offer is gone: the two older offers (the clues made at the start,
the clue that followed the party) are replaced by one rule, `WayClue.tell`, which the turn and the replay both call.

- **When:** one of the party wins a look, a search or a question (Perception, Investigation, Survival, Insight,
  Persuasion, Intimidation, Deception). Not in a fight, on the road, on a page where a truth the party had earned is
  asked for (#507), or where a job's place shows something.
- **Which event:** one whose lead is earned and has no way yet, then the story's aim, then any other. Never one at the
  party's own place, and each place is told once.
- **What:** one sentence written by hand, what is seen or what the person asked says, and the place by name; "back" for a
  place the party has been to. None says that anything waits there or matters. The lead is never in it.
- **Recorded:** `WayFound` in the page's events; both writers are told; the sentence joins the beat and summary, and the
  page's text when the storyteller does not name the place. A way opens from where the party stands to a place it has
  not been to. No other clue is offered on that page.

**Finds on saved pages** (the replay carries its own finds forward; it cannot make the party go): 1.3 a story on 15 saved
stories (4 stories none: older plans without places); on the four stopped runs, Bell 3 and 2, Compass 2 and 1.

**Not on this base:** #444 (a won roll brings out what a person hides) is on `v2` and not on `cce328b81`. At a landing its
winners must count as "earned truth goes first". The names of places saved without "The" read without it ("toward Cave
Mouth").

### The third pair: the stop rule is passed

`503203c71`, seed 1: Bell 1 event (`20261227-161840-way-new3-bell-1`, act 1 open); Compass 4, act 1 over on page 10
(`-162711-way-new3-compass-1`). These two are the new arm's seed 1. The rest: new seeds 2 and 3 (`way-new3-…`), old
seeds 1 to 3 (`way-old2-…`, `claude/event-469-old`), in two lanes.

## Result (27 December): E1 and E4 pass, E2 and E3 fail

6 old and 6 new stories of 36 turns, both arms on `v2` at `cce328b81`, the follower player. Two blind readers for each
sheet; a count stands when both say so. No failed turn and no broken rule in the 12.

| | Old | New | Bar | |
|---|---|---|---|---|
| E1 act-1 events shown (of 24) | 9 | 17 | old + 4 | pass |
| E2 moves with a reason (do or sight) | 26 of 29 | 25 of 25 | old + 6 | **fail** |
| E3 moves where both say do | 9 | 10 | old + 5 and twice | **fail** |
| E4 failed turns, broken rules, events with no place | 0 | 0 | 0 | pass |

- Events a story, old: 3, 1, 1 (Compass), 0, 4, 0 (Bell). New: 4, 3, 3 (Compass), 1, 3, 3 (Bell). Readers agreed on every
  count but one story (10 against 9 for one reader's old total).
- Act 1 ended in 1 new story (Compass 1, page 10) and in no old one.
- **E2 could hardly pass:** the old arm already had a reason for 26 of its 29 moves, and the new arm made fewer moves.
  **E3 says the reasons are still mostly sights:** code's sentences say what is seen, not what there is to do, by rule.
- Ways told: 14 in the 6 new stories; the party reached the place every time, 13 within two pages (`went.fsx`). All 14
  were sights: no person spoke one. The follower is built to follow what it learns, so a person may go less.
- Not measured: whether the sentences read well on their pages, or clash with them.
- About 90 GPU minutes in all, stopped runs included.

### Checks on the result (same day)

- **Seed 1 of the new arm was played three times, with mends between, past a gate the old arm never faced.** Seeds 2 and 3
  alone: events 12 against 8 (of 16). Seed 1: 5 against 1.
- **Two logged events that no page shows** (readers right, log wrong). New Compass 2, page 6: the event was given (a
  half-eaten meal in the hut) and the page says the hut held nothing: the known point that "given" counts when the page
  drops it. New Bell 1, page 8: "has it happened?" read a shaken Vane by an empty crate as the event. So the third pair's
  note overstates Bell 1: the event on page 8 is not the one as planned; the readers see another on page 25.
- From the readers' pages: an event was shown at the told place later for 12 of the 14 ways.
- Winning rolls behind the 14 ways: Perception, Investigation, Survival, Stealth beside one. **No social win**, so the
  "a person says it" sentence has never run in play, and no whole-turn test covers it.
- Events told again as new: old 2 (both readers), new 0.
- The two event readers agree on 47 of 48 lines: two readings by one model, not independent views.
- Stories played: 16 (4 of them stopped arms), 128 minutes at 8 a story, about 90 of wall time on two lanes.
- Readings and keys: `evals/runs/469-marks/` (not committed).

**For the landing decision, left in the measured build:** the second routes ask and the code-written "Word of ..." route;
`feed`'s filter on `WaysFound`, which now compares a route's words with code's sentence and matches nothing.

## A person says the way: marks, set before the run (27 December)

No person had said a way: code left out anybody with a stat block, and every person in the saved stories has one. Mended.
After the merge with `v2`, a won roll on somebody outside the plan goes to what they hide (#444), so only the plan's
people say a way.

`spikes/way-said-469/play.fsx`: saved pages on which a person of the plan is asked and a way is left, one whole turn
each. 4 such pages were listed and played. (The listing was cut off: there are at least 2 more, `way-old2-bell-1` page 8
and `way-old2-compass-2` page 14, not played.) One blind reader, on each page with the
news in a person's mouth:

- **S1:** the person tells of that place themselves, in their own words or as reported speech. All pages.
- **S2:** nothing on the page goes against it (they know or saw nothing, or they are not there). All but one.
- **S3:** the news is told once on the page, not twice. All but one.

**Result: S3 failed on the run as set (0 of 3). After two mends the same pages pass all three marks, 3 of 3.** So it is
not an unseen test. One of the 4 pages had no won roll in its three tries. First run: code's sentence and the person's
reply told the news twice on every page. Mends: code adds nothing when the reply names the place, and the note says a
quoted way belongs in the reply (one page was still double between the two). About 3 GPU minutes, 2 allowed. The
reader's notes: two pages tag the quote twice ("he whispered, ...," Kaelen said), and the news follows from nothing
around it. **Since the reader, not run on Gemma:** the small letter for "the Gutter-Rat" (it broke the first mend, which
matched the name exactly; a turn test now covers it).

## Two more faults and what stops act 1 (27 December)

- **The unshown given event** (the hut): the search for it failed on the same page, and code counted the event anyway.
  Now a given event whose page takes up none of its words (`StoryArc.takenUp`, the test that `unshown` used) is not
  recorded and waits. On the 11 given pages of the new runs it holds back the hut page and no other.
- **The other logged event that no page shows** was a near match: the "has it happened?" question took a shaken Vane by
  the empty crate for the planned gasping Vane who clutches it. Not mended.
- **Act 1 ended** in 0 of 6 old stories and 1 of 6 new (compass 1: the page told the turning point unasked). Of the 5
  new that did not, Bell 1 had too few smaller events. In the other 4 the party stood at the turning point's place on 13
  pages after enough had happened: 3 had a smaller event ahead there; on 4 the party left with the next page; 2 were
  given another event; 2 were the story's last page; 2 have no known cause (one found due and held or left out, one not
  found due).

## What no story has played

The 12 stories ran `503203c71`. Not played since: the merge with `v2`, the held event that waits, the #444 guard, a
person saying the way, the note's new sentence.

- The #444 guard is wider than "a secret brought out goes first": any won social roll on somebody outside the plan stops
  the way on that page, looks included, whether or not they hide anything. Code cannot know before the page is written.
- The merge also makes an event wait on a page where a job is told, handed in or refused, or somebody is won over.
- The placement question stays: code can only tell the way to an event with a place, and 11 of 24 act-1 events had none
  in the plan (`event-place.md`).

## A review's mends (27 December, after the yes; no story has played them)

- A person says the way only if they were the one asked and every roll against them was won; else it is seen.
- A person's reply may name the place that code's way names, though no page has named it yet.
- Ways are told in every act, not only act 1, and to the turning point once no smaller event waits. Acts 2 and 3 get no
  placement question, so only an event whose plan already names a place waits there.
- Of the events at one place, the first that awaits nobody is given.
- A place whose name gives away a person or creature that nobody has met ("Oriel's Cellar") is not told as a way.
- The DM screen without spoilers leaves out the lines for an act's end and beginning.

Replayed over 10 saved stories that reached act 2, with a won look on every page and no model: no invariant fault. Walking
each later act tells one way for each place. None of those stories has more than one region map: in a book that has,
a way to a place already made in another region would draw a road straight to it (act 1 too).

## A place that is only named (#550, 27 December)

Code dropped its own sentence when the page, or the reply of the person asked, named the place for any reason, and the
way still counted as told. **Counted first** (`spikes/told-549/ways.fsx`, no model): 81 different pages tell a way, and
**on none of them** is the place named and the way left out (my reading). So this is a guard, not a cure for something
seen; closing the ticket without it is the other choice.

**The rule** (`WayClue.tells`): the page tells the way when a sentence that names the place has a sign (tracks, sounds,
lights ...) and a word of direction. Otherwise code's sentence follows. The same for a reply.

| | Built: the sign in the same sentence | Also in the sentence before |
|---|---|---|
| Pages that told the way and get code's sentence as well | 5 of 81 | 3 of 81 |
| Pages with no way of code's that name a waiting event's place and would pass | 82 of 745 (11%) | 139 (19%) |

Before, all 745 would have passed. The narrower one is built: a wrong "told" costs the event, a wrong "not told" a second
pointer. The 5 say it in other words ("splashing", "a hollow thud"). The words were chosen on these same pages.
**Known:** about 5 saved pages have a person say the way, all in code's own words. A reply in other words now gets code's
sentence too, which is the double telling that S3 mended. The person who "jerked a thumb back toward" a place now names it
in what they say. No story has played any of this.

## A near match counted as the event (#549, 27 December): counted, no rule built

182 times in the saved stories the question "does the page show the event?" was asked of a finished page; 18 were a yes.
Two blind readers (`spikes/told-549/reader.md`, `read.tsv`) read those 18 and 14 of the others, mixed. They agree on all
32, but are one model, so that is weak.

- **The ticket's own page (Vane by the empty crate) both read as shown,** against the readers of the 12 stories.
- **4 of the 18 yeses are not the event:** an adrift gondola (a sunken crate), Rats who fish something out (a giggle), a
  cart that slides back (it only shudders), shingle that dances (a thrumming). With the ticket's page, 5 of 18. The last
  two pages have a beginning of it. None of the 14 noes was shown.

**No rule holds on both sets** (`names.mjs`, `words.fsx`; the labelled pages are those of `event-one-thing.md`):

| Rule | Wrong yeses stopped | Right yeses lost |
|---|---|---|
| The limit at 0.98, not 0.9 | play 2 of 4, labelled **0 of 3** | play 1 of 14, labelled 3 of 83 |
| The names in the event must be on the page | play 3 of 4, labelled 2 of 3 | play 3 of 14, labelled 22 of 83 |
| A share of the event's words, 0.4 or more | play 1 of 4 | play 0 of 14 |

In play the only three yeses under 0.98 are the two pages with nothing of the event and the ticket's page; every other is
0.99 or more. So the limit is a candidate, since a wrong yes costs the event and a lost right yes only tells it again.
It is not built because it was read off these 18 pages and stops none on the labelled ones. The other two choices: a new
wording ("or its start" lets the beginnings in; needs the GPU and unseen pages), or accept the rate.

## Not landed

The rule for #550 described here is not in v2: the fault was on none of 81 saved pages, and the rule would tell the way twice on 5 of them (coordinator, 27 December). The code is on `claude/event-told-549`.
