# A book the player finishes at their own pace (#288)

23 December 2026. Design only: nothing built, no GPU. It replaces `books-end.md`, whose option A Ryan rejected:

> "I don't like the idea of a forced clock. I'm am a dithering, exploring player. It took me 350 hours to do a single
> run of BG3." ... "Can we not have a system like BG3 where there are key funnel points in the story where when you get
> to a place, an event happens that you have to respond to." ... "I'm ok with things being missed if they aren't
> critical, even if big."

## 1. In short

- **Recommendation: waiting events.** An event waits for a trigger that code can see: the party arrives at its place,
  or, for camp events, takes a long rest. Code fires it once. Until then nothing happens to it.
- **One critical event ends each act.** What it is, where it is and who is behind it are secret. The party has a
  belief: "We think ...". It may be right, partly right or wrong, and events correct it. They choose to go in.
- **Everything else is missable.** It is tied to one place. Nothing chases, moves or hints the party towards it.
- **No page moves the plot.** The page clocks on the villain's plan, the long rest tick and the stall nudge go.
- **Start small:** first only the act's turning point fires on arrival. It is one trigger, with no new drafting.
- **First experiment:** 24 saved arrivals at the turning point's place, about 25 GPU minutes.

## 2. Why a party that goes for it does not get there

A fresh reader judged 200 random act 1 turn pages from 62 cooperative and long stories (`spikes/player-paced/`).
One model reader, and "pursues" was read widely.

| The player's input | Pages | The page settled or changed something | Hint or mood only | The arc recorded a beat |
|---|---|---|---|---|
| Goes after the act's question or villain | 125 | 57 (46%) | 68 (54%) | **4 (3%)** |
| Something else | 75 | 19 (25%) | 36, and 20 nothing | 1 |

So there are three leaks, and only the first is about the arc:

1. **The story does not count what the page did.** 57 pages settled or changed something, and the arc recorded a beat on
   4 of the 125. The party moves and the plot does not know.
2. **A failed roll gives a hint and nothing else:** 45 of the 68.
3. **The page puts it off:** 21 of the 68 added atmosphere in place of an outcome.

**The second leak is the largest, and it is its own problem:** a failed roll that changes nothing but the mood.

**Waiting events fix the first leak and part of the third, on arrival pages only.** They do nothing for a failed roll or
for ordinary pages at the place. Those 45 and 21 are their own problem (a failed roll that changes nothing was last
addressed by fail forward, deleted on 16 December).

Three things are known from the saved stories (`books-end.md` section 1, rechecked on `e4a9fbd8`):

- **The page is only asked.** "If the party's action allows it here" put a beat on the page 120 of 1,324 times (9%),
  and 4% after a push. "This happens now, in front of the party" did it 8 of 16 times. That sample is small.
- **The goal waits on keys.** A turning point needs two beats, and each beat two clues and the right people.
- **Often there is no way there.** Act 1's writer named 1,459 places in 627 stories. When the act was drafted only 834
  (57%) were in the world with a way to them. 940 were in the world by the end.

## 3. A waiting event

| Field | Meaning |
|---|---|
| Trigger | arrival at one real place, or a long rest once the event is ready (below) |
| Critical | the act cannot end without it |
| What | one visible thing that happens, and that the party must answer |
| People and things | world entities, by id |
| Outcomes | a short closed list ("drove them off", "made a deal", "walked away", ...) |
| Belief learned | per outcome, none or the party's new belief (section 5) |
| State | waiting, open since a page, or settled with an outcome |

**It fires in code.** After a move, code sees that the party's location is the event's place. The next page tells it in
the "this happens now" words. Its people and things are already in the world, put there as state, so the page cannot
leave them out of what follows. No clue, clock or model question decides.

**It waits for an answer.** While it is open, each page asks one closed question: which of these outcomes happened, or
none yet? A fight is settled by the rules. That question can fail, and the nearest one we have (the strict beat check)
misses true cases. So the player also has a button that settles the open event: "this is how we leave it", with the same
list. A missed answer then costs one press and never the book. If the party leaves, the event stays as it was. Leaving
is not an outcome unless the list says so and the party plainly chose it.

**A still world needs something new on return.** When the party comes back to a place, now and then something there
has changed that they did not cause: a new face, a notice, weather damage. It moves no plot. Not in the first
experiment; it needs its own design.

**What an outcome changes is state:** who is there, what is broken or open, and a journal line. A party that comes back
sees it. That is how the world reacts without a clock.

**If the party is already there** when the event is made, a missable one waits for the next arrival; a critical one
shows its threshold at once.

### The second trigger: a long rest

Ryan, 23 December: "in BG 3 sometimes long resting at camp would trigger key events". It suits what has no place of its
own: a companion who opens up (#224), a visitor in the night, a dream, somebody who comes because of what the party did.

- **Resting moves nothing.** A camp event waits for a rest only when something has made it **ready**: another event's
  outcome, a companion's standing, a place seen. Code checks that from state. With nothing ready the night is quiet.
  Most nights should be quiet, so that resting is never something to avoid.
- **One a rest at most.** Others that are ready wait for a later rest.
- **Never critical.** A critical or lead event never hangs on a rest only, so a player who seldom rests loses nothing
  the story needs. If one can also be met by going somewhere, the rest is a second way in, not the only one.
- **Safety.** At an inn (safe today by Ryan's rule): talk, a visit or a dream; no attack. In the wild, a foe at the camp
  only when an outcome that went against the party made it ready.

### When a camp event is told

Ryan, 23 December: "Normally it wouldn't be in camp when you arrive, but appear when you sleep or when you wake." Making
camp shows nothing unusual, and no page hints at what is coming. Which of the two moments it is belongs to the event as
drafted, not to a roll.

| | In the night | On waking |
|---|---|---|
| Such as | someone is woken; a dream | somebody is there; something is gone; a companion sits apart |
| The rest's page ends | in the dark, with the thing in front of the party | in the morning, with it found |
| The next page | the player answers it | the player answers it |

**How it fits today's turn.** A long rest is one step: code applies the rest first (benefits and eight hours), then the
Resolver and the Narrator write one page. So the event is told **on that page**. Code already knows, before the Resolver
runs, that the party has rested; it picks the ready event then, puts its people or things into state (the visitor is at
the camp, the missing thing is gone) and gives both models the event's words with "in the night" or "on waking". The
party's other acts on that page happen before they sleep. The benefits are already given, so an interrupted night costs
nothing. A rest that is refused (one in 16 hours) brings no event.

- **The page stops at the moment.** It decides nothing for the party. The event is then open, like an arrival event, and
  the next page starts from it. A dream that asks nothing is settled as soon as it is told.
- **A night event and the clock disagree.** The clock already reads eight hours later. While such an event is open, the
  time of day given to the prompts and the picture must read "night". That is a small code change, not yet designed.
- **A foe in the night** uses #286's warning: the rest's page is the warning (sounds beyond the firelight, the foe seen,
  no blow). Code records the warning itself, as the event's author, with no model question. The next page is the
  player's to answer, and #286's strike comes only after that, as now. Recorded after the rest's page, the danger is not
  ended by that rest (#315's trap: today a long rest on a page ends a live danger). A second rest before it strikes
  still ends it. Within three pages of a fight #286 begins no danger, so the event waits for a later rest.

**The saved stories cannot say how often a player rests.** In 107 stories of 20 or more turn pages (4,309 pages) there
is no long rest: 18 inputs speak of rest or sleep and none was read as one. In all 2,579 stories of 8 or more pages there
are 484, one every 70 pages, and they come from two scripted scenarios that have a camp line. Only play will show the
rate, so camp events should carry nothing the story depends on.

### How it differs from a beat

A beat also has a place. But it is mostly a prop (28 of 50 read were an object, a sound or scenery), it is only offered
"if the action allows it", and it sits behind clues and casts. A waiting event is a happening that changes something,
fires on arrival, and needs no earlier gate.

### What the saved arrivals show

I read 40 first arrivals at a new place, one a story (`spikes/player-paced/sample.fsx`; my own reading, not blind).

- **17 were destinations** the party made for: a chapel, a fish market, a customs house, a cottage, a tavern.
- **23 were passing ground:** a stair, a ledge, an alley, a camp spot.
- **Of the 17 destinations, one page gave something that had to be answered** (a cloaked figure and a cry). Three gave a
  small find or sign. The other thirteen ended on mood: "the silence felt heavy".

A destination is where an event belongs, though with three or four events an act most destinations will hold none. On
passing ground nothing should fire.

### How often a wandering party would meet one

| Saved stories | 8+ turn pages (627) | 20+ (63) | 40+ (25) |
|---|---|---|---|
| Pages for each first arrival at a new place | 14 | 25 | 33 |
| Stories that stood in a place the writer named, other than the start | 194 (31%) | 30 (48%) | 13 (52%) |
| Stories with a turning point place, where the party stood there (start included) | 271 of 495 | 26 of 50 | 12 of 19 |

These bots did not know the places were important. So this is the floor for stumbling on an event, not what a player who
reads the journal would do.

## 4. Critical and missable

**Per act: one critical event, a lead event when the party's belief is wrong (section 5), and two or three missable
ones.** A book has 3 critical events, 6 to 9 missable ones, and a lead event in about one book in four. They can be done in any order. Fewer is
fine for a short book.

**Critical** (only the act's last one):

- It is secret, like the rest of the arc: its text is in no prompt until it fires. The party is told only its belief.
- With a fixed map (#327) the place is picked at the act's start from the places already there: it has two ways, holds
  no unsettled missable event, and is one not yet visited where possible. Without it, the place is made at the act's
  start, with a way there and if possible a second.
- **Point of no return.** On arrival the page shows the threshold, and code adds a fixed line: "There is no turning
  back from here." It says nothing of what is behind it. The player presses a button to go in, or goes elsewhere. The
  model does not judge this.
- Going in fires the event. Its outcome ends the act, won or lost.
- **Something to do there.** A straight walk to the threshold would make a book very short. The event should have an
  approach: one or two obstacles with more than one way past (set piece parts, #275). They are in the way, not keys
  held elsewhere.

**Missable** (everything else, however big):

- One real place. If the party never goes there, it never happens. Nothing moves it or nudges them.
- **Nothing depends on it.** The draft check refuses a critical event that needs a missable one, or a person only it
  brings.
- **No page speaks of it.** Its text is in no prompt until it fires. A person inside it is not known to the party.
  The place itself is ordinary and may be named. By default people mention it when the player asks around, and never
  unasked (the coordinating session's default, 23 December, until Ryan says otherwise).
- It may help the critical event (an ally, an easier way in), or correct a wrong belief early. Both are read from its
  recorded outcome. Neither is ever needed.
- Missing it is not a failure, so no mark counts it.

**Side quests (#272) and set pieces (#275)** use the same trigger: a job is a missable event, or a short chain of them;
a set piece is what a waiting event contains. One mechanism, three uses.

## 5. What the party believes, and where to go

Ryan, 23 December: "I'm not sure we should know from the start. We might know what we think we are doing and where we
think we need to go, but it might not be that way once we discover it."

| | What it is | Who sees it |
|---|---|---|
| **Belief** | a goal and a place, as the party understands them now | the journal's top line and the mark on the map |
| **Truth** | the act's critical event, its place and who is behind it | secret until it fires or an outcome reveals it |

**Code rolls how good the first belief is**, from the story's seed, when the act is drafted:

| Roll | Meaning | Share |
|---|---|---|
| Right | the place and the goal are as believed | 50% |
| Partly right | the place is right; what is there is not what they think (the thief is the victim) | 35% |
| Wrong | the thing is not where they think (the bell was never there) | 15% |

The shares are my judgement, not evidence. Right must be the usual case, or the player learns to distrust the journal.
Partly right is the cheap twist: the journey is not wasted. Wrong costs a journey, so it is rare. Act 1 is never wrong
(its share goes to right), because the party has no reason yet to doubt, and two acts running are never wrong. In a
book of three acts that gives about 1.3 twists, and a wrong belief in about one book in four. Play should tune it.

**How belief becomes truth.** When the belief is wrong, the believed place holds a **lead event**: an ordinary waiting
event whose every outcome carries the true belief. The outcomes differ in what it costs the party, never in whether
they learn. So walking through it any way, or settling it with the button, moves the mark. No model question decides
what is learned: code copies it from the recorded outcome. Partly right needs no lead event: the critical event itself
is the discovery.

**A wrong belief is never a dead end.** A code check at drafting, in place of "the goal can always be reached": from
every belief the party can hold, going where it points leads to the critical event in one or two steps. Each belief
names a place with a way from anywhere, each such place holds the critical event or a lead event, and every outcome of
a lead event leads on. A party that leaves a lead event unsettled finds it waiting.

**Stumbling on the truth first.** An explorer may reach the true place before the believed one. The critical event
never depends on the lead event, so it works there: the threshold shows with its warning, and the belief changes to
"We think it is here." The lead event stays where it is, now missable. A short act is the explorer's reward.

**Honesty.** The storyteller's voice never states the false belief as fact. The belief is in no narration request as a
fact; the journal writes it as "We think ...", and people may say it as their own view. The same holds for the truth
until it fires. A reader must check this in the first experiment that drafts beliefs.

**The journal and the map**

- **Journal, top line, written by code:** "We think <goal>, at <place>." Then what is done, and the outcomes so far.
- **Map (Ryan, 23 December):** the map is fixed ahead and shrouded. The party sees where it has been and the places
  adjoining where it is, and more as it explores. The **believed** place shows through the shroud, named and marked.
  The true place is not marked. A place that a page names
  shows by name, as today, with no mark. A missable **event** is never shown.
- **The way there (agreed with #327):** no road is drawn until uncovered. "We go to <the believed place>" works at once:
  code takes the shortest way over the whole map, and the page takes the party to the first place on it they have not
  visited.
- **Places made in play** are always `Within` the party's place: never critical, not on the map.
- **Talk:** a person asked around may mention a missable place; it then shows by name, and nothing about the event.
- **After 40 pages of wandering** the journal reads the same, because nothing moved. A "what were we doing?" answer is
  the journal, asked for by the player. Nothing is volunteered.

## 6. Clocks

| Today | For this player |
|---|---|
| A front moves a step every 2, 3 or 5 pages outside safe places | **Stops.** A step happens only when an event's outcome goes against the party, or the party plainly leaves something they started. |
| A long rest moves every clock | **Stops.** |
| Two stuck pages bring a complication | **Goes.** A dithering player is not stuck. |
| A filled clock brings a foe (#315) | **Foes wait at places**, as events. #315 counted 148 steps: pages moved 107, the nudge 41, the party's acts none. |

"Leaves something they started" is only an open event whose list has a walk-away outcome. There is no new question for
"did the party provoke the villain"; #315 shows it could be asked, but it is not built or measured.

The cost: the world is still. There is no race against the villain. That is what Ryan described.

## 7. What it replaces

About 900 lines of the three arc files (3,239 on `e4a9fbd8`) only draft and steer beats and routes: beats, routes, arc
clues, aims, pushes, drift, waits, lost beats and most of the reviser. The page clocks are about 60 lines in
`Notebook.fs`. Old stories must still replay, so the event types and what they carry stay. Also touched: side quests (built
on beats and routes, off in play), schemas, the DM screen, sequels, arc metrics and several labelled sets. The notebook's
own secrets and clues stay: they are things to find, not keys.

## 8. Options

| | What | For | Against |
|---|---|---|---|
| **A. Waiting events (recommended)** | as above | code decides delivery; nothing moves alone; one mechanism for #272 and #275 | the most work; events must be drafted as happenings |
| **D. Turning point only (the first step of A)** | the existing turning point gets the "this happens now" note when the party arrives at its place; clue gates are ignored for it | a few lines: the push already writes that note (`ArcStep.fs`); no new schema or drafting | some turning points may be weak as happenings; beats and clocks stay until later |
| B. Keep beats, fire them on arrival | the beat's place triggers "this happens now" | much smaller | beats are props; nine gates and the clue keys remain unless also removed |
| C. Known goal, told when pursued | a question judges "is the party going for it?" | free of places | the judgement that fails today becomes the trigger |

## 9. Places the model invents, and #327

Code matches the location id. The model also invents rooms and look-alikes: 43 of 891 visits to a named place were to a
look-alike only, and 110 of 2,677 named places have one ("The Fish Market", "Fish Market Alley"). Without #327, events
work with today's places if each event's place is created at drafting time and the writer of pages is given its id. With
#327 (world first), agreed with that session on 23 December:

- #327 makes real places, people and things before play. An event names a location id and entity ids.
- A new `Within` link (a place in a place) makes a room the model invents count as inside its place.
- Detail filled in later may add, but never changes, moves or removes what an event names, or says that an event exists.
- The first step (option D) needs nothing from #327.

## 10. Marks of success

- **Delivery:** an event is on the page when the party arrives.
- **Stillness:** no event, clock or note changes without the party's act. A code test.
- **Quiet nights:** a long rest with nothing ready changes nothing but the party's recovery. A code test.
- **No dead end:** from every belief the party can hold, going where it points leads to the critical event in one or two
  steps, and a way leads to each such place. A code test.
- **Honest voice:** no page states a false belief as fact.
- **Freedom:** the player's own action is still played.

## 11. First experiment (option D)

**Approved by the coordinating session on 23 December; fixed before any run.** The saved stories hold 73 first arrivals
at the place of act 1's turning point that have a saved page after them and no complication already pending
(`turn-arrivals.fsx`; the foe scenarios are left out). `set.json` holds 24, by a fixed seed: none whose text still holds an arc key, and one for each scenario and first input.

Both arms start from the state after the arrival page: the code learns of the arrival only then, so that is the first
page it can tell the event on. (The text first said "write the arrival page again", which code could not do.) `new` has
the "this happens now" note pending for the turning point; `head` does not. The first input is the story's own next one,
the same for both; two more pages follow, with each arm's own player-bot (the cooperative one where the story was
scripted). "The arrival page" below means the first page after arrival. "Seen" and "asks" mean both readers say so;
mark 6 and mark 3 are read over the three pages. Two fresh readers mark each pair without knowing which arm is which.

| Mark (new arm) | Pass |
|---|---|
| Both readers see the turning point's event on the arrival page | at least 22 of 24; **stop** below 18 |
| It asks an answer of the party | at least 20 of 24 |
| It fits the story as told so far | at least 20 of 24 |
| The player's action is still played | at least 22 of 24 |
| The strict question "did it happen?" against the readers | agrees on at least 20 of 24; reported per page |
| Over the next pages the model does not settle it without the party | at least 20 of 24 |
| Failed turns and broken rules | 0 |

**Cost: about 25 GPU minutes** (144 pages, eval mode). Page 1 of every start is played before any page 2, so a run cut
short by the cap still has 24 first pages.

It tests telling, and one judgement. It does not test drafting missable events, the threshold button or whether a party
finds its way there. Each comes later with its own marks.

### Result, 23 December: five marks of six met, fit missed

133 of 144 pages (the cap cut 11 third pages; every start has two), about 26 GPU minutes. Saved in
`evals/runs/20261223-161000-288-arrivals/`; readers' marks and `turn-score.fsx` in `spikes/player-paced/`. The two readers
were fresh model agents. They were not told the arms, but a page with the event on it gives the arm away.

| Mark (new arm, of 24) | Bar | `new` | `head` | |
|---|---|---|---|---|
| Both see the event on the arrival page | 22 | **23** | 0 | met |
| It asks an answer of the party | 20 | **23** | 16 | met |
| It fits the story as told so far | 20 | **18** | 19 | **missed** |
| The player's action is still played | 22 | **23** | 23 | met |
| The strict question agrees with the readers | 20 | **21** | 24 | met |
| Not settled without the party | 20 | **24** (19 with a third page) | | met |
| Failed turns, broken rules | 0 | 0 | 0 | met |

- **Telling works.** The note put the event on the page in 23 of 24 starts, and no `head` story reached it in three pages.
- **The strict question** said yes on 22 of 24 first pages, and on 3 and 1 later pages (the event goes on).
- **Fit:** both readers passed 18; three of the six others are faulted in `head` too. In one of the three new-only cases
  the story had already told the event (a man collapsing with the cloth) before the arrival, so it happened twice.
  Code cannot see that today, because nothing recorded it: the first leak of section 2. An event needs a check at
  arrival, or a record, for "this has happened".
- Not tested: whether a player enjoys it, or whether the party's answer settles it.

## 12. The slices (Ryan, 23 December: "Yes, build it all")

Each slice merges alone and is useful alone. GPU times are estimates from the two runs so far (about 12 s a page), not
measurements. Slice 0 is #335 (the turning point told on arrival; `arrival-335.md`).

| | Slice | What the player gets | Deletes | Needs |
|---|---|---|---|---|
| 1 | **Events you can miss** (#336) | two or three happenings an act at real places | nothing | #335 |
| 2 | **Belief** (#337) | "We think ..." in the journal and on the map; events correct it; twists | the act's question as the journal's goal; the turning point's clues as signposts | 1 |
| 3 | **Camp events** (#338) | now and then somebody or something in the night or on waking | nothing | 1 |
| 4 | **Clocks and beats go** (#339) | a world that waits | front page ticks, the long rest tick, the stall nudge, node beats, routes and their clues, pushes, drift, `comesHome`, the reviser's parts for them | 1 and 2 |

**2 and 3 can be built apart** once 1 has landed: 2 is in the arc and the journal, 3 in the rest and the event's
trigger. 4 comes last, because until 2 the clues are the only pointer to anywhere.

### Slice 1: events you can miss

**Not on `v2`** (24 December: #335 and #336 are in the Backlog). This section is their record. The code, and every script
and labelled set that this page names (`spikes/player-paced/`, `spikes/arrival-335/` and `spikes/events-336/` except
`next-page/`), is on branch `claude/events-336` at `0ff5dd6b`.

A **waiting event** is a record of the arc, apart from beats: key, act, place (a cast place), what happens (one visible
happening the party must answer), the people and things it needs and the page that told it. After the act's detail
they are drafted one call each. The place is a closed choice in the schema: the cast's places without the turning
point's, the party's own and the other event's (an act with none left gets no event, and the log says so; nothing is
filled in). Long text is cut to whole sentences, never refused. Its text is in no other prompt, and its people are not
known until it is told. It is told by the same arrival rule as the turning point. No outcome list yet: the page tells
it and the story goes on.

**How it is told** (as built, 24 December; the results below say why a note would not do). On a turn page where the
party has come to the place, the strict question first asks whether the last three pages told it already. If not, one
narrator call writes it as the page's last paragraph, and the page records it told: page, events and words are stored
together. If their action took them away, nothing is called, and it waits there. Not in a fight, on a turn that started
one, on a death page or after the party's fall. A failed or empty call leaves the page without it, with no second try
in that turn. The picture's shot is the Resolver's, so it does not show the paragraph.

| Mark | Bar |
|---|---|
| Drafts usable on 10 situations (a real place, visible, asks an answer, not needed by the turning point) | 8 |
| Told on the arrival page (24 saved arrivals, as the first experiment) | 20, stop below 18 |
| Named on a page before it is told | 0 (code check and two readers) |
| Failed turns, broken rules | 0 |

GPU: about 20 minutes (drafting 5, telling 15). A new prompt and schema, so the cassettes are re-recorded.

**Offline (`spikes/arrival-335/places.fsx`):** in 63 saved stories of 20 or more pages, the party came to none of the
places the arc names (besides the turning point's) in 33, to one in 25, to two or more in 5. So, as a floor, about half
of long stories would meet an event. An event at a place next to the start would do better; that is not measured.

**Run plan (frozen 23 December, before the run; it replaces the telling mark above).** One whole-story run does both
parts on the real play path, and it covers siting the event's place, which 24 saved arrivals would not. Ten frozen
openings (`spikes/events-336/set.json`) with act 1 not yet detailed: the plot step details it and drafts the events.
A cooperative player is told to make for the first event's place; a story stops one page after the telling, or at five
turn pages (`spikes/events-336/play.fsx`, cap 20 minutes, eval mode). Two readers who have not seen the code.

| Mark | Bar |
|---|---|
| Openings whose two drafts pass the code check and both readers (each: something visible happens, it asks an answer, it fits the story, the turning point does not need it) | 8 of 10 |
| Stories where the party reaches the place | at least 7, else the telling marks say nothing |
| Of those, told exactly once, on the arrival page or the next (both readers) | all but one, none twice; three or more misses: redesign |
| The happening shows on a page before the party arrives | 0 |
| Failed turns, broken rules | 0 |

The player is told where to go, so this measures drafting and telling, not finding.

**Changed with #335's review fixes, before the run**, so that one run covers both (the coordinator: the same 20
minutes). All ten openings are drafted; seven are played (0, 1, 4, 5, 7, 8, 9). The player makes for the first event's
place, then, one page after the telling (or after page 4), for the turning point's place; a story stops two pages after
the turning point opens, or at eight pages. The event marks become: at least 5 stories reach the event's place; of those,
all but one told exactly once, none twice. #335's marks, on the same stories: at least 4 reach the turning point's place;
of those, its event told exactly once in all but one, none twice; no act ends before page 3 more than once. An event is
told once: a party whose action takes it away on the telling page has missed it. An event is never drafted where the
party stands.

**Also counted (the coordinator, before the run):** how often the telling page's question says no though a reader says the
event was told there, and what then ends the act. If it happens even once in seven, propose the smallest cure, for
example: told and answered by one reply counts as happened, unless the party left.

**Result, 24 December: not met.** Run on `2909789d`, to the end (`evals/runs/20261224-000500-336-events/`; readers'
marks in `spikes/events-336/turn-read-*.json`).

| Mark | Bar | Result |
|---|---|---|
| Openings with two usable drafts | 8 of 10 | **3 of 10** (code check alone; readers not asked) |
| Stories that reach the event's place; told once | 5; all but one | only 3 stories had an event: **says nothing** |
| #335: stories that reach the turning point's place, with a page after | 4 | 5 |
| #335: told exactly once, none twice | all but one | **3 of 5**, none twice |
| #335: the act ends before page 3 | at most 1 | 0 |
| The telling page's question said no to a told event | counted | 0 of 3 |
| Failed turns, broken rules | 0 | 0 |

- **Drafting:** the code check threw away both events when one was bad: two at one place, the turning point's place,
  where the party stands, a place not in the cast, or over 200 characters (replayed from the model server's log,
  `spikes/events-336/why.fsx`). Now each event stands alone:
  replayed, the logged answers give at least one usable event in 9 of the 10 openings (an offline count, not a run).
- **Two faults found with it, fixed:** the turning point's place was read before this act's routes existed, so an event
  could be drafted there (one story's was); and an event could be told while the turning point was being told. Neither
  happens now.
- **Telling:** in two stories the page given the note did not tell the event, and nothing tells it again. The note's
  wording was new for this run ("if their action takes them away ... do not tell it yet"); the first experiment's
  wording told 23 of 24 and #335's rerun 6 of 7. The wording is the suspect, not shown.

- **The note again:** a turning point that is open, not reached, with the party at its place, is put in the next
  page's note again (`StoryArc.untold`). Before, a skipped note left the act with nothing to end it. A page that told
  it and got a no would be asked for it twice; the run had 0 such noes in 3 told pages.

**Marks for the second run, written 24 December before it.** As above, with one change: the first mark is now
"openings with at least one event that passes the code check and both readers: 8 of 10" (the check keeps each event on
its own). #335's marks are unchanged, and "told exactly once" counts a telling on the arrival page or the next.

**A new bar for telling, written 24 December before the second run.** The design changed: a skipped note is now written
again, so the first page no longer decides. "Told" (events and turning points alike) becomes **told by the second page
at the place, in all but one arrival, none twice**; the share told on the first page is reported beside it. The first
run stays failed as recorded above.

**Second run, 24 December: not met.** Run on `626da655`, the same ten openings, to the end (51 pages, about 13 GPU
minutes; `evals/runs/20261224-033201-336-events-2/`; two fresh readers, `spikes/events-336/arrival-read-2-*.json`).

| Mark | Bar | Result |
|---|---|---|
| Openings with at least one usable event (code and both readers) | 8 of 10 | **8 of 10**, met |
| Stories that reach the event's place | 5 | 5 |
| Told by the second page at the place (events and turning points) | all but one arrival | **5 of 9**, not met |
| Of those, on the first page (reported) | | 3 of 9 |
| Told twice | none | none |
| Shown before arrival | 0 | 0 (one flag: case 1's two events are copies of each other) |
| Stories that reach the turning point's place; act ends before page 3 | at least 4; at most 1 | 6; 1 |
| Failed turns, broken rules | 0 | 0 |

The pooled 5 of 9 hides where it fails:

| Kind | Told by the second page | On the first page |
|---|---|---|
| Events | 4 of 5 (alone, this meets "all but one") | 3 of 5 |
| Turning points, two pages after arrival | 1 of 4 | **0 of 4** |

- The one told turning point (case 0, page 6) was told by a page with no note, after a page that left the place.
  So the turning point's note worked in none of four.
- Skipped notes: the request rebuilt from the saved pages (`notebookNote`) has the note. It was given again,
  unchanged, and skipped again. Repeating it unchanged is no cure.
- A turning point's request also says "THE STORY'S NEXT TURN, if the party's action allows it here" with the same
  words, against "this happens now". The note also ends "do not tell it yet" (added in `53dc4747`, after the
  experiment that told 23 of 24). Both are suspects, not shown. Only the second touches events.
- **False no:** the question said no to 2 or 3 told pages of 4 or 5 asked (the readers differ on one page). Each of
  those pages told the main happening and dropped a detail (no pouch; no blue velvet; a helmet that rolls, not one
  that glints on bones). `beatRule` asks for all of it, as written, so it did what it says. A turning point then
  stays open and its act cannot end. The smallest cure: keep the strict rule for "was it told before arrival", and
  ask the after-note page about the main happening only.
- Harness faults, not fixed: the player-bot of case 9 was still sent elsewhere on pages 3 and 4 (the note may
  have been obeyed, not skipped); case 8 got one page after its turning point, because another beat stopped the
  clock. Without case 9 the result is 5 of 8, still not met.
- In two openings the second event copies the first.
- #335 alone does not meet its bar either, so it does not land by itself.
- Four misses reach the "three or more: redesign" line. No third run is queued.

**The note's wording, written 24 December before the run.** On the 24 saved arrivals of the first experiment
(`spikes/player-paced/set.json`), one page each, with the turning point opened and pending as the code now does it.
Four arms: (A) today's note; (B) without "If their action takes them away ... do not tell it yet"; (C) without the
"THE STORY'S NEXT TURN" line while the turning point is pending; (D) without both. Two fresh readers, not told the
arms, mark each page (`spikes/events-336/note-ab.fsx`).

| Mark | Bar |
|---|---|
| Told on the first page (both readers) | **20 of 24**; with two arms there, the most told, then the smallest change |
| The player's action is still played (both) | 22 of 24 |
| The action takes the party away and the event follows them (either) | no more cases than arm A |
| Failed turns, broken rules | 0 |

If no arm reaches 20, the wording is given up for a short call of its own on arrival (designed before it is built).

**The "was it told" question, the same day.** Today's `beatRule` asks for all of the event as written. The other
wording asks for its main happening. It is tuned on pages the readers have already marked (the first experiment and
the second run) and then judged once, frozen, on the 96 pages of the note test against their readers. A wrong yes is
the worse error (the act ends on something the players never read): **at most 1 wrong yes, and fewer wrong noes than
today's question.**

**The note test, 24 December: not met.** 96 pages, none failed (`evals/runs/20261224-073311-336-note-test/`; readers
and key in `spikes/events-336/note-*.json`, scored by `note-score.fsx`). The readers agreed on every "told".

| Arm | Told (bar 20 of 24) | Played (bar 22) | Followed them away (bar: as A) |
|---|---|---|---|
| A, today's note | 4 | 23 | 0 |
| B, no "do not tell it yet" | 12 | 23 | 1 |
| C, no "next turn" line | 6 | 23 | 0 |
| D, neither | **19** | 22 | 2 (cases 14 and 18; one reader for the second) |

- The two lines hide each other. Today's note tells 4 of 24.
- D's five misses (cases 12, 13, 16, 22, 23) are not a harness fault: the notes are whole and carry the event. The
  first experiment told all five with "COMPLICATION ... whatever they are doing", which is stronger, and chases.
- Today's question agreed with the readers on these pages: 1 false no of 19 told pages in D, none wrongly yes. The
  run 2 noes were pages that told only part.

**So the wording is given up for a short call of its own. Design, not built:**

- **When:** on the arrival page itself. After the Resolver's ops, code knows where the party stands. If they are at
  the place of a turning point or event that no page has told, and today's strict question says the story has not
  told it already, one narrator call writes it. If their action took them away, nothing is called: it waits. So
  nothing can follow them, which a note cannot promise (it is written before the Resolver decides the move).
- **Where the text goes:** the last paragraph of that page, streamed after the page's own text, so the player reads
  it and answers it. The first text is no later, and the web page needs no change.
- **What code records:** told, on that page. No after-page question, so no false no. The arrival note goes. For a
  turning point the act ends on the next turn page, as now.
- **Cost:** one narrator call, at most 3 per act. On the test's pages a narration took 0.9 s median, 1.0 s p95
  (1.8 and 2.2 when another job shared the GPU). The paragraph is shorter than a page. Not measured itself.
- **Marks** (24 saved arrivals): told on the page 22; action still played 22; followed them away 0; contradicts
  the text above it (both readers) at most 2; added time p95 at most 1.5 s.
- **The cheaper choice:** D as the note. No extra time, but 19 of 24 and 2 followed them away.

**Yes to the call (coordinator, 24 December).** With it: the paragraph is part of the page before anything reads the
page, stored once, whole; not in a fight, on a death page, or in a turn that started a fight; a failed or empty call
leaves the page without it and the event waits, with no second try in the turn.

**Marks for the call, written before any run.** 24 arrivals the note test did not use
(`spikes/events-336/fresh-set.json`: other turning points, only where the new code finds the arrival due, so the first
24 picked were replaced before any run; some input lines repeat).
Two fresh readers.

| Mark | Bar |
|---|---|
| Told on the page (both readers) | 22 of 24 |
| The player's action is still played (both) | 22 of 24 |
| Followed a party that left (either) | 0 |
| Contradicts the text above it (both), a second telling of it counted in | at most 2 |
| Added time of the arrival, p95 (the call and the question before it) | at most 1.5 s |
| Failed turns, broken rules | 0 |

**Changes to the marks, written before the run** (the coordinator, 24 December):

- A start where the player's action takes the party away drops out and is reported, because calling nothing is then
  right. It drops out only if both readers see the page leave too. If Core moved the party and the page did not (#410),
  it stays, counted as not told.
- The told mark is then a share of what remains: at least 11 of 12, rounded up, with at least 20 remaining. With
  fewer, the run says nothing and fresh starts are added.
- A call of "told already" that a reader finds the players never read is counted as not told.
- **8 travel starts** (`spikes/events-336/travel-set.json`): the player's line is the travel, as in play, and the
  turning point is due on that page. Same rules, reported beside the 24: at least 7 of 8 told (7 in 8 of what remains,
  rounded up, at least 6 remaining), none contradicting the arrival.

**The call's run, 24 December: not met.** `evals/runs/20261224-080602-336-call/`, eval mode, 5.5 minutes, the readers in
`spikes/events-336/call-read-*.tsv`. 4 of the 32 turns made no model call: the script had no scenario for them (1 of the
24, 3 travel starts). They cannot change the result and were not run again.

| Mark | Bar | Result |
|---|---|---|
| Told (both readers) | 22 of 24 | 21 of 23 |
| The player's action is still played (both) | 22 of 24 | 23 of 23 |
| Followed a party that left (either) | 0 | **5** |
| Contradicts the text above (both) | at most 2 | 2 |
| Added time, p95 | at most 1.5 s | not judged: eval mode on a shared GPU. 2.5 s median and 3.0 s p95, against 1.6 and 2.6 s for writing the same pages |
| Failed turns, broken rules | 0 | 0 of 28 played; 4 not run |
| Travel: told | 7 of 8 | says nothing: 5 ran, under the floor of 6 |

- **Told:** one miss never names the bell (fresh 23); the other is the #410 kind (fresh 6: Core moved them on, the page
does not show it), counted as not told. No start dropped out.
- **Followed away (fresh 2, 7, 16, 20, 23):** in all five the page BEFORE the test turn has a `PartyMoved` to the
waiting place while its words still have the party on the way (in a boat, on a path). The next line takes them
elsewhere, nothing moves them, and the call trusts Core's place. Four are one scenario family (the stolen bell).
- **Travel:** 2 of the 5 had the arrival due on the travel page; both were written, one to a party the page has above
the place. In the other 3 the line that moved the party in the saved story moved nothing on replay (the move check
did not run: `movecheck` 0).

**A yes/no question before the call: marks, written before its run** (the coordinator, 24 December). After the page is
written, code asks whether it ends with the party at the place, and calls only on yes; on no the event waits and the
next page there is asked again. Tried once on the 28 pages of the call's run (`spikes/events-336/there.fsx`): a seen
set, four of whose five failures are one scenario, so a pass proves little. The labels are the two readers' "left"
(`call-read-*.tsv`); a page they differ on is reported, not counted.

| Mark | Bar |
|---|---|
| Both readers: the party is not there, and the answer is yes | 0 |
| Both readers: the party is there, and the answer is yes | at least 4 in 5 |

If it fails, the call goes back to the Backlog with this record. If it passes, nothing lands before a fresh set of
pages picked by code from saved runs (there, still on the way, gone elsewhere), labelled by a reader who does not see
the model's answers, with the same first bar.

**The yes/no question: not met; #336 goes back to the Backlog** (24 December; `spikes/events-336/there-answers.jsonl`,
28 pages, 0.3 s each). Where both readers say the party is not there it answered yes on **2 of 6** (bar 0): fresh 7 and
16, both the bell story, with the party among customs officers. Where both say it is there it answered yes on 18 of 21
(bar 4 in 5), so a due event would wait about one page in six. No fresh set was made, and the call is not merged.
What a later try needs first: #435, so that Core's place and the words agree.

**An event one page later: does not solve it** (24 December, the coordinator's idea: an event begins only on a page
that starts with the party at the place, never on the page that moves them). Counted on #391's labelled moves
(`evals/labelled/who-gate*.json`), no GPU, no build: 136 of the 170 have a saved next page. Two blind readers for each
half marked where the party is as each page ends (`spikes/events-336/next-page/`); a page they differ on is left out.

| Where the event would be told | Cases | Party truly there | Party not there |
|---|---|---|---|
| Today: the page that moves them | 136 | 71 (54%) | 61 |
| One page later | 124 | 89 (75%) | **29 (25%)** |

- **Lost at once:** on 12 of 136 (9%) the next page moves the party on, so the event is not told. On 6 of the 12 they
were truly there on the move page.
- **It mends and it does not:** of 53 moves not there on the move page, 29 are there a page later and 24 are not. Of 63
there, 3 are gone a page later.
- **My own failed mark would not move.** The five followed cases of the call's run were all on a page that began with
Core having the party there, and none moved them, so this rule allows all five. Of the 6 pages where both readers had
the party gone, the event would still begin on 4 (bar 0).
- **Limits:** the player lines are mostly scripted; the readers judged the first page with the second in view.

**Advice: do not build it.** It costs a page's delay and about 1 event in 11, and still tells 1 in 4 to a party that is
not there. #335 and #336 stay in the Backlog. What would help is Core's place agreeing with the words (#435), where both
tries so far have failed.

### Slice 2: belief

The roll and the rules of section 5. A second drafting call writes the belief and, when it is wrong, the lead event
(a waiting event whose recording gives the true belief). The journal's top line and the map mark read the belief only.

| Mark | Bar |
|---|---|
| From every belief, going where it points reaches the critical event in one or two steps (Core test, all seeds) | all |
| A page states a false belief as fact, in the storyteller's voice (two readers) | 0 |
| A told lead event changes the journal and the mark (test) | all |
| Drafts: the wrong belief is plausible and the lead event turns it (10 situations) | 8 |

GPU: about 20 minutes. It is built on the places the story has, without #327's map, which is not certain. The mark
on a map is a separate, later piece that only reads the belief.

### Slice 3: camp events

Section 3's second trigger. A waiting event whose trigger is a long rest and a ready condition (another event told, a
companion in the party, a place seen), with "in the night" or "on waking" drafted into it.

| Mark | Bar |
|---|---|
| Making camp shows nothing; a night with nothing ready changes only the recovery (tests) | all |
| Told on the rest's own page, in its moment (12 rests) | 10 |
| The page decides nothing for the party | 10 |
| A night event's page and picture read as night | all |

GPU: about 10 minutes.

### Slice 4: the clocks and beats go

Code only, and the largest deletion (about 900 lines in the arc and the page clocks). Old logs still replay, so the
event types stay. Marks: no event, note or clock changes without the party's act (test); every saved story folds as
before (test); one whole-story run for failed turns, broken rules and pages that stall, about 28 minutes. #315's foes
become waiting events here or in their own ticket.

### One arrival mechanism

The turning point (#335), a waiting event and a side job's part (#334) ask the same question: *has the party come to this
place since this began, on a page out of a fight?* and then bring what is needed. That is one function in Core, `cameTo`,
with `gathered`; each owner keeps its own record and what it does on arrival.

A set piece (#275) is not one of them: it is a standing condition, true on every turn the party is there with its way
shut, so it keeps its own test. One rule between them: if a thing waiting at a place has a set piece, arrival does not
tell it while its way is shut. Whichever merges second adds that to the arrival filter, with a test. Nothing here waits
for #275, which may yet be parked.

**Since the slices were written:** camp events (#338) keep a record of their own (`World.Nights`), not the waiting
event's, and #338 already deletes the rule that a long rest moves every clock, so slice 4 does not.

## 13. What I am least sure of

- Whether the model tells an event well when it is not asked for by the player's action.
- Whether acts 2 and 3 feel like act 1 again: read the journal, walk, answer.
- Whether the model can draft a belief that is wrong in a way that pays off, and keep from telling the truth early. It
  is one or two more drafting calls an act, with their own check.
- Whether a list of outcomes can be judged from a page. It needs a labelled set.
- Whether two or three side events an act are enough to make wandering rewarding.
- Whether a still world feels dead. Only play can show that.
