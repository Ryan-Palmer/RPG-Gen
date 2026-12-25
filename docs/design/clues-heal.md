# Clues that heal themselves (#486)

24 December 2026, on v2 `303ad7d7`. Paper and counts only: nothing is built, no model was asked.

Ryan, the same day: "The acts will have a narrative of a journey to a place / event and the world will inform and encourage the
quest right?" So a clue here is **the world pointing the way**: people, rumours, letters, things seen. It is not only a key.

**Healing is right, but it is the smaller half. No clue in the saved stories lost a good holder. The way to the act's end
was missing from the start: of 34 long stories, 2 had one clue that names the place, and none had three. So lay three
real clues first, then heal them with the same code. And in none of 30 stories could two readers both say, after five pages,
where the act leads and why: the first clue must be told early, on a page.**

## 1. What happens to a clue today

A beat has three clues ("routes"). Each is held by a person, a place or a thing, or can turn up anywhere.

| The holder is | Today |
|---|---|
| dead, destroyed | The clue can turn up anywhere, in its old words. The reviser is asked only if the beat itself needs that person |
| hostile | Nothing: it is still offered when they are with the party, as if they would talk |
| fled, captive | Nothing: it waits with them |
| left behind | It waits there. After six pages with no clue in reach, all move to "anywhere" |
| a thing taken from the party | The clue goes with the thing |
| never made | Made only when the story leans toward its beat; the turning point's come last |

After 8 idle pages the reviser may add a clue. It gave 121 of 194 to a holder who was not in the world.

## 2. The counts

`spikes/clues-486/count.fsx`, full output beside it. Bots played these stories. "Where" is Core's place, often wrong (#435).

| | 64 long stories (20+ turn pages) | 1,085 stories (6+) |
|---|---|---|
| Pages where the turning point's clues are in the notebook | 7.8% | 1.4% |
| Pages where one is on offer | 2.7% | 0.6% |
| Act 1's turning point, as first written, is not where the story starts | 34 | 614 |
| ... no findable clue lies somewhere else | 16 | 231 |
| ... no findable clue elsewhere names the place | **32** | **598** |
| Clues whose good holder was lost in play | **0** | **0** |
| Beats lost because their person died or their thing broke | 5 | 15 |

- Over half of the turning point's clues lie at its own place, so they point nowhere (53% where the beat itself says its
  place, which is 811 of 1,071; for the rest the count takes the place from a clue's holder).
- "Names" is a match on the full name, so it counts too few. I read 31 of the others: 5 clearly point to the place, 3 may.
  Three are still out of reach: only 56 of the 614 have three findable clues elsewhere, whatever they say.
- In 19 of the 34 long stories no page ever names the place. The party came there in 7.
- The zero is a floor: only 942 clues ever had a person or a thing to lose, and bots seldom kill or anger. Ryan may.

### After five pages, does a reader know where to go and why?

30 saved stories (runs since 22 December, ordinary openings, picked by code), pages 0 to 5. Two readers who knew nothing of the
arc (`spikes/clues-486/reader.md`, answers in `first-pages/`).

| Both readers say | Of 30 |
|---|---|
| The pages point somewhere | 24 |
| ... and give it a proper name | 2 |
| It is clear what the party is trying to do | 6 |
| Clear goal, and somewhere to go for it | 5 |
| The place is plainly the turning point's own | 2 |
| **... with a clear goal** | **0** |

The pages do point, but at the next noise in the dark: down these stairs, the cave above this beach. Three of the five with
a goal are stolen-bell openings, where a missing thing sets the goal. In 15 of the 30 the act turns where the story began or
where the party stands, so there is no way to point; of the other 15, 2 do (one reader found the goal clear in one of them).
The readers agree on whether there is a place (28 of 30), less on the goal (22 of 30): the goal is the softer number.

## 3. The design

**The rule, checked by code after each page: an act's turning point has three clues, found or live.** *Live*: the holder is
in the world and not lost, does not stand at the turning point's own place, and the words send a reader there. No clue is
needed while the party stands there already.

**The way is told in two steps** (the coordinator, after #469's finding: if page 0 names the place and arriving starts the turn,
act 1 can end on page 2 or 3).

1. **The opening gives the reason and a first lead near by**: somebody to ask or something to look at, by name, and where. It
   does not name the act's place. Code picks the lead from the open carriers: not hostile, not behind the act, not in the
   party, a few steps or a short walk away. The line stays due until a page has told of the lead, then never again.
2. **The lead names the act's place**, how far it is (words from the way's miles) and why one would go. This line is due only
   while the party is with the lead, until a page has named the place. A party that never looks for the lead is never told by it.

Both are quiet in a fight, on a journey and in a side quest, and set no task or deadline. The lead is one of the three clues; the other
two lie elsewhere and may name the place too, so one missed lead ends nothing. No clue is on offer before page 2. Why "until a page has told
it": #337's seen run gave the storyteller the goal and place, and the opening named it in 1 of 3 stories.

**A lead that is lost after a page sent the party to it** is a special case: a new one somewhere else would leave them at a dead
end. So its carriers are only what they find where they were sent: the body, the home, whoever is there now. If no page has
told of it yet, any carrier near by will do.

**Lost** is only what the state proves: a person dead, hostile or tagged `fled`; a thing destroyed or gone. That hostile
counts is my choice: they could be made to talk, but the party should not need to. Somebody left behind or a stolen thing is not lost: the party can go after them. Captive must wait until Core has a state for it. No
model is asked: the last three questions about the state failed (#336, #435, #327).

**One step fills every gap**, at the act's start and after a loss, behind the picture:

1. **Code lists the open carriers**, at most eight, each with a reason: tied to the old holder or the plan's owner (the web
   of links), or seen with them; someone who has been at the turning point's place and is elsewhere now; what the dead holder carried, or where they fell; a
   place the party knows, or one next to it. That last kind always exists, so the list is never empty.
2. **The model picks one and writes the clue.** It sees the turning point, its place, the reason, what the pages told of
   the carrier, and the old clue.
3. **Code checks**: the carrier is on the list and holds no other clue, the words name the place and do not tell the turning
   point. Naming is not enough (section 5), so one closed question follows: "Which of these places does this send you
   to?", four places, the clue alone. A wrong answer is a refusal. One retry, then code's plain words ("Tracks lead from here toward the mill"). Count those.
4. The move is one event in the page's log. The DM Screen shows it behind the spoiler toggle.

**The player never sees it.** A found clue never moves. A live one waits at its holder: no page count moves it, and it
never comes to the party. A party that looks nowhere finds nothing.

- **Goes**, for the arc's beats: a dead holder's clue turning up anywhere, the move after six pages, the clue added when idle.
- **Stays**: the reviser replaces a beat whose needed person is dead; this step then gives the new one its clues.
- **Moves**: the turning point's clues are in the notebook from the act's first page, not after most other beats, in a place
  of their own (it holds two open secrets, and the plotter needs one).
- **Early finds**: two found clues open a beat today, and the push brings an opened beat to the party 4 pages later. The
  turning point must still wait until the other beats let it, or two early finds would pull it to the party. **The pushes
  stay until the turn can start at its place (#339)**; until then it can still come to a party that did not go.

## 4. How it fits the others

**The borders** (both sessions agree). The act's place is `Beat.Goal = { Place; Far }` on the turning point; its id and name come
from that cast entry once it is bound. The people the turn needs will be made there, so they carry no clue.

| Who | What |
|---|---|
| 7b1623e6 (`act-journey.md`, #469) | the act's place: away from the start, how far, made when the act begins; the turn waits there |
| this ticket | the early telling, three clues, mending them; then the journal's line and the map's mark |
| #347's session | the road itself, and how far it is in words on the map's slip |
| #426 (not landed) | a person who is *asked* may name the place: one more allowed name in its rule, after it lands |

**Order**: the place, then this (both steps), and "the turn waits there" last, or a story waits at a place nobody spoke of.

**Can the journal's line and the map's mark ("We think we must ..., at ...") land alone, without #335 and #336? Yes**, by reading
the code; I have not built it. Only a *Mistaken* belief needs #336's events, for the lead that mends it. The rest needs one small
function of #335 (`placeOf`), which #469's chosen place replaces. So the smallest part is: no Mistaken beliefs, no leads;
the line, who told them, the red ring on the map, and the truth behind the DM Screen's spoiler toggle.

- **But not first.** On v2 as it is, 454 of 1,068 first acts turn where the story starts, and in only 110 has a page named another
  place by page 5. The journal would say "at" the place they stand in, or a place no page has spoken of. Right after the
  place and the telling, it is worth having.
- **The line follows the pages, in the same two steps.** First the reason and the lead ("We think we must find who took the
  bell. The ferryman may know."), with the ring on the lead's place; then the act's place, and who named it. The journal
  never knows more than the pages.
- #337's branch holds the turning point's clues back while a belief stands. That goes: clues are what the belief rests on.
- Mistaken beliefs come later. The lead can then be an ordinary clue lying at the wrong place, and the wrong place gets its
  distance by the same roll, so that distance gives nothing away.

## 4b. What is built (24 Dec, `claude/clue-lead-486`), and where it is simpler than section 3

`Core/Leads.fs` holds every rule, `LeadPrompts` the words, `LeadStep` the calls: one before the opening, at most one after a page.

- **The lead is made, not picked.** After page 0, 636 of 667 saved stories have nobody anywhere else, and 152 have no way out.
  So it is a new person at a new place a short walk off. The players know of neither until a page names them.
- **When the lead tells**: Core says the party is with them, or, once a page has sent the party there, the player's own words
  name them. Core's place alone is often a page late (#435).
- **The words are checked by one yes/no question**, not by a choice of four places: would somebody who knows nothing else go to
  this place next? Sure in both orders, or the draft is refused. Its threshold is the arc checks' 0.8. A smoke test (24 Dec, `spikes/lead-486/sends-run-1.txt`, 12 labelled clues, each asked twice): it let through 6 of 6 good clues (mark: at least 5) and 2 of 6 bad ones (mark: at most 2), so it passes with nothing to spare. The two: a clue that lies at the place itself, and one that lies at a third place. A third bad one, a place only spoken of, came within 0.01 of the threshold in one order. It stops clues that point the wrong way; it is no proof for the rest.
- **No plain words of code's** after two refused drafts: it is asked again after the next page. A failure is in the page's log.
- **The carriers' list gives no reasons** for each, and not "who has been at the act's place". What the party finds where it was
  sent always includes that place itself, so the list for a lost lead is never empty.
- **The DM's notes do not name the act's place** (`NotebookPrompts.notebookNote`: scene, clues, earned truths, wants, arc lines)
  until a page has, by its whole name. With a place planted in the saved stories the guard keeps back 6% of scene questions
  (227 of 3,947) and 1% of clues, truths and wants (`spikes/lead-486/guard.fsx`). The quest, night, asked and reply notes are
  not guarded, and the state slice still holds the name.
- **Known to the party** means that the players could read the name (`PlayersView.couldRead`). The map's own rule (`told`) also counts the
  picture's prompt, so the map can show a place that only the prompt named while the journal stays silent. Not changed here.
- **How far it is** comes from the map's slip (`Road.farOff`). For a short walk the slip says nothing and the page says "a short walk away".
- **What that leaves** (`spikes/lead-486/leaks.fsx`): pages 1 to 3 named 69 of 479 places that the arc made behind page 0. Page 1
  named 14, in 10 of them with the name in the notes; in 4 the state slice or the beat alone had it. In 30 of the 69 only the
  slice had it. So a page can still name the place by chance, most of all on pages 2 and 3.

**Test A, by code** (`spikes/lead-486/losses.fsx`): 644 of 713 saved stories could have such a place. After page 0 a lead was laid
in each and then lost (dead, hostile, fled), before and after a page sent the party there. In the 631 where page 0 had not named
the place, the right thing was asked for every time; after the mend, a party that went there two pages later was told the place.
No saved story changes. Not tested: a loss later than page 0, a destroyed thing (no lead is a thing yet), a found clue.

## 4c. Without #469 (25 Dec)

#469's third form failed its marks, so its place (`Beat.Goal`) will not land, and what is built here cannot land as it is. **Section 5's
run is on hold: no shared worlds are coming.** One line reads that place (`Leads.destination`); making the place before page 0 is #469's code too.

v2's own plans could give the place for some stories. `spikes/lead-486/places.fsx` counts act 1's turning point in 715 saved openings. **These are 715 plans
of few worlds**: 686 of them tell the three samples, over and over (`worlds.fsx`), so the shares below say little about a new world:

| Where the plan puts it | By what the turn needs | By its needs, then its clues |
|---|---|---|
| away from the start | 325 (45%) | 417 (58%) |
| at the start | 151 | 284 |
| no place | 239 | 14 |

- The other stories would have no lead, and play as today. So section 5's bars (16 and 14 of 20) could not be met: they would need new marks, over the stories with a lead.
- **Not known: whether the turning point really happens at that place.** By hand, #469 found it in about 4 of 7 plans that name one. A lead
  to a wrong place is worse than none.
- **First check, with no GPU** (coordinator, 25 Dec; frozen before a reader starts): 30 drawn by a hash (`draw.fsx`; from 310 of the 325, without runs dated 25 December), two fresh
  readers who see the plan only (`plans/reader.md`, `plans/sheet.md`). **Bar: both readers say `PLACE` in 24 of 30.** How far the place is, and
  the causes of a miss, are reported only. A pass does not start a build: the coordinator decides it together with #469. #469's count of 4 in 7 says a fail is likely; the bar does not move.

**Result (25 Dec): fails, 17 of 30** (`plans/reader-1.tsv`, `reader-2.tsv`). The readers gave the same answer for 29 of the 30.

| Where the event happens, both readers | Of 30 |
|---|---|
| at the named place | **17** (bar 24) |
| where the party already stands | 6 |
| at some other place | 3 |
| the plan does not say | 3 |
| the readers differ (start, or not said) | 1 |

| World | Openings | Place away | Drawn | Both readers: at the place |
|---|---|---|---|---|
| The Drowned Bell, Saint Orla's Steps | 255 | 123 (48%) | 10 | 5 |
| The Silver Compass, Cliff Foot | 253 | 78 (31%) | 9 | 5 |
| Under Greyhollow, The Broken Gate | 178 | 118 (66%) | 10 | 6 |
| 25 other starts | 29 | 6 | 1 | 1 |

It fails in each of the three alike, so no one world made the result. For a world of the player's own it says almost nothing: one plan.

So the place a turning point "needs" is wrong or unsure in 13 of 30: no lead may point there. Distance is no trouble: both called the place away from the start in 28.

## 4d. Healing alone, on v2 (25 Dec)

Ryan asked for clues that heal themselves. **That half needs no act's place and can land alone**, for all the clues of the act in play, on a new branch from v2
(this branch stands on #469's). Counted in 1,173 saved stories of six turn pages or more (`spikes/lead-486/heal.fsx`):

| | All 1,173 | 68 long ones (20+) |
|---|---|---|
| A person or a thing holds a waiting clue: healing could ever matter | 493 (42%) | 34 (half) |
| Such a holder was lost while the clue waited | **0** | **0** |

These too are three worlds: 1,167 of the 1,173. By world a person or a thing holds a waiting clue in 272 of 382 (The Silver Compass), 152 of 439 (The Drowned
Bell) and 63 of 346 (Under Greyhollow), so 42% is no estimate for a new world.

The count can see a loss: 239 of 239 planted ones. 21 beats were lost for good, none with such a clue. So bots never need it. A player who kills, robs or angers people may.

- **Today**: the clue of a dead holder or a destroyed thing can turn up anywhere, in its old words. A hostile or fled holder keeps it, and nothing mends that.
- **To build**: one event that moves a clue to a new holder with new words, the check for a loss after each page, the list of carriers (that part
  of `Leads.fs` can be used again), and one model call, only when a clue is lost. No request changes in a story without a loss, so the cassettes should stand; to be shown by replay.
- **To test**: by code, a planted loss in each story that has such a holder, no GPU. The words: test B of section 5 (8 seen clues, 16 unseen twice), about 5 GPU minutes
  and two readers. Its last mark changes: the clue must tell what the old one told, not name an act's place. How often it helps in play cannot be measured with our bots.

## 5. The test

**The set must be new.** #469's 20 worlds (`spikes/act-journey/worlds.json`) were agreed for this run, but on 24 Dec #469 read its own results on them and changed
its design by what it saw (`act-journey-results.md`), so they are spent. The run waits for 20 new worlds, shared with #469 (coordinator, 25 Dec): 14 open, 3 in one town, 3 shut in, by an agent that sees no code, after both sets of marks are committed. If #469 changes its design by what it reads there, they are spent for this run too. The marks and bars below stay. They are frozen here first, and nobody tunes on the new worlds.

**First, the mark that matters: after five pages a reader can say where the party might go and why; the first lead is enough.** 20
unseen openings, eight pages each, played by the ordinary cooperative bot; 10 of them five pages on unchanged v2 too. The same brief, two
new readers.

| Mark | Bar | Today |
|---|---|---|
| After page 5 both readers name the lead, or the act's place, as where to go | 16 of 20 | 2 of 30 (the place) |
| ... and give the reason the opening gave, with a clear goal | 14 of 20 | 0 of 30 |
| By page 8 a page has named the act's place, of the stories where the party went to the lead (a reader judges) | 8 in 10 | not counted |
| The party went to the lead by page 8 | reported; under 10 stories, the mark above is not judged | |
| The act's place named on page 0, or on page 1 when the party did not go to the lead | at most 2 of 20. A typed quest that names the place itself is counted apart. Set from saved stories, not from these worlds: the same search finds one on page 0 or 1 in 17 of 493 (`rules.fsx`) | not counted |
| Act 1 over before page 6 | 0 | not counted |
| A page sets a task or a deadline, or gives away what waits there | 0 | not counted |
| The journal's line and the ring agree with what a page has told | all, by code | none |

**How it is scored** (frozen on 24 Dec 2026, before any run, and once more the same night after a review of the code, still before any run; `spikes/lead-486/five-play.fsx`, `five-score.fsx`):

- The new build plays all 20 worlds for 8 pages. v2 (commit `f055772a`, built apart) plays 10 for 5: the first 7 open ones by id, the first 2 of the town and the first shut in. One try each; an opening may be asked for twice, as in every story run. A story that stops early, or never opens, counts as a miss in each mark that
  has a bar "of 20"; it is not played again.
- Two readers get both builds mixed, with no word of which is which (`spikes/clues-486/reader.md`, the brief of the count of 30). A third
  reader, who judges no story, matches each answer with the key (`matcher.md`). The first mark is met when both readers' answers match `LEAD` or `ACT`; the second
  when both match the reason too and both say the goal is clear.
- The readers may not name the place where the party stands. So a story whose party stands at the lead on page 5 (Core's place) leaves the first
  two marks; the bars keep their shares (8 in 10 and 7 in 10), and with under 12 stories left they are not judged. These stories are listed.
- Two other readers get the new build's eight pages with the act's place and its secret (`eight-reader.md`). "By page 8 a page has named the act's place" needs
  both. A task, a deadline or a secret counts when both say so; when one does, I read it and report it beside the count.
- Went to the lead, named early, act 1 over, and the journal and ring: code. "Named" is a search of its own (`names.fsx`: whole words, with their capitals) over
  what a player can read (narration, journal line, the DM's answers), not the journal's rule, so a fault there shows. On saved stories the two agree in 4,437 of 4,437 checks. (A planted one did, before the run: the journal named a place that only the picture's prompt had named. Mended.)
- "The party went to the lead" is Core's place, which can be wrong (#435): the stories where Core and the second readers disagree are listed.

**A. By code.** A loss planted in every saved story (killed, angered, fled, destroyed): the rule holds after the step, no
found clue moves, the list is never empty, and stories with no loss fold as now.

**B. The clue alone.** Planted losses on saved pages: 8 seen, for the wording; 16 unseen, frozen first, twice each.

A free pilot says the last mark is the hard one. #337's seen run wrote six leads of this kind (lies here, points there). All six
name the place; by my reading 3 fail: one points the wrong way, one lies at the place itself, one lies at a third place.

| Mark, 32 unseen clues, two readers | Bar |
|---|---|
| Kept with at most one retry | 30 |
| True to what was told | 30 |
| This carrier could know or hold it | 28 |
| The clue alone tells a reader where to go | 30 |

**C. A player who looks for clues.** Our bots follow the latest page. This one keeps a list of leads: after each page one
call copies out, in the page's words, each place, person or thing it points to, and code drops any that are not on the page.
Code picks the oldest untried lead; the bot writes the line that goes there or asks. Two tries, then the next. It sees only
the pages and the journal. Checked first on 20 saved pages, half with a planted clue: it takes up 9 of 10 and invents at
most 1. Then 6 unseen openings of 15 pages, unchanged v2 twice (the noise) and new once, one loss planted at page 5 in each.

| Mark | Bar |
|---|---|
| A page names the turning point's place | new 5 of 6, and 2 more than the better v2 run |
| The party goes there after that (a reader judges, not Core's place) | new 4 of 6 |
| Failed turns, broken rules | 0 |
| Pages that answer the player's action (two readers) | below the worse v2 run by no more than the gap between the two, or 5 points |

This player never forgets, doubts or gets bored, and six stories show only a big change. Ryan playing one act is the real
test.

**GPU: about 135 minutes, in stages.** The five-page mark 53 (210 pages), B 5, one more seen run 5, the player's check 3, C 68 (270 pages at 15 s, #336's measure). The
first step changes the arc writer's prompt, so the cassettes need the shared slot.

**Odds, my guess**: A 95%; the lead known by page 5 65%, the act's place by page 8 50% (it needs Core to see that the party is
with the lead, and Core's place is often wrong, #435); B 50%, for the pilot's reason; C 40%, since a clue on offer must still be told on the page,
and nobody has measured that for clues that name a place.

**Order**: A, the five-page mark (it needs #469's place), B, then C. If B fails, try code's plain clues at known places: they need no model.
