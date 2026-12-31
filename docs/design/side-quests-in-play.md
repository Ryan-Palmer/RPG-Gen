# Side quests in play (plan, 22 Dec 2026; #272, follows #227)

**Status (31 Dec): history. A side job is now a place and its trouble (`jobs-place.md`, `jobs-in-play.md`). The code for the
drafted side quest (its own beats and cast, and which story a page serves) is gone: nothing had made one since 23 Dec
(`fewer-rules.md`).**

**Status (23 Dec): slices 1 to 3 are built (§8); D2 of slice 3 has failed three times, D1 failed on its last run, and the drafts stop. Slice 4 (#334): pay is built, which story a page belongs to is built (§4b). No job is in play before slice 4.** It follows Ryan's sketch of 17 Dec
(`story-arc.md` §15). Ryan, 22 Dec, on the three departures in the first plan: "Keep my sketch". On pay: yes.

This replaces the plan of `6aaad105`. Its marks were never run. They are replaced because the design changed: §8 has the
new ones. The sets in `evals/side-quests/` stay as they were frozen.

## 1. What the player sees

A notice board, a tavern counter or a guild hall has jobs. So do some people. The party takes one, and it becomes a
quest in the book. It has its own small story: an obstacle, a setback and a climax, each found by following clues. Then
the party goes back to be paid. The party may hold several jobs. Each waits where it was left.

## 2. One system for clues and beats

A side quest holds the main arc's own `Beat`, `Route` and `CastEntry`. The functions that read the main arc today
(`aim`, `due`, `nextTurn`, `unsited`, `feed`, `lost`, `drift`, `comesHome`) take a **thread** (beats and cast), which is
the main arc or a side quest. There is one draft check, one clue question, one beat question and one push.

- Five beats: hook, obstacle, setback, climax, reward. They open in that order.
- Obstacle, setback and climax have three routes each, and open when two of their clues are found. This is the main
  arc's rule (`cluesToEarn`). The hook has happened when the job is taken. The reward needs the hand-in present, or the
  climax's place when there is no hand-in, and no clue.
- The clues of the open beat get their places at once, as the main aim's do.
- **No clue is given unearned** (Ryan, #288).

Core's present side quest (#227) has its own beat type without routes, one running at a time and a 12-page limit. Those
three go. Its hooks, holders, shapes, stakes, hand-in and other ends stay. No story has written its events, so they can
change freely.

## 3. Several jobs at once

After each turn page, code decides which quest the page **serves** (the sketch's rule):

1. A quest is **here** when someone or something its open beat asks for now is with the party: its clue places before the
   beat opens, its cast after (`due`'s two lists, once bound).
2. One quest here: the page serves it. None here: the quest that the last page served.
3. Two or more here: one narrow question picks, from an enum of those quests.

**Here** means one bound person, place or thing is with the party. A clue that can turn up anywhere, or a beat brought to
the party, does not make a quest here. When only the reward is left, only its place or whom the party returns to counts:
the party may carry everything else that the reward needs.

**An earned truth** is told in the note for 3 pages. Only pages that serve its own quest show it and count.

The answer is stored (`Serves`, None for the main story). It does two jobs: it says whose page that was, and it picks
whose clues, cast and next turn go in the next page's note. So a note holds one quest's lines, however many are open.

| While a page serves a side quest | |
|---|---|
| Main story | No push, no nudge, no drift, and its front does not tick |
| Other side quests | Nothing happens to them. They have no push, drift or note lines |
| The served quest | Nothing pushes it. It waits where it is (§4b, point 3) |

**The two notebook slots.** A clue already found is stored only in the notebook's secret, so the secret of a quest that
is not served must stay. It is **parked**: it keeps its found clues, takes no slot and offers no clue. Code knows it by its
truth, which is the lead of that quest's beat, so nothing new is stored. This leaves one slot for the served quest and
one for the plotter, as today.

## 4. A forgotten job

*Replaced by §4b on 23 Dec: no count of pages sets a job aside. The second gap's answer stands.*

The sketch has two gaps here.

- **It could hold the story.** "None here: the quest that the last page served" would let a job that the party walked away
  from stop the main story for ever. So: after 8 turn pages in a row with nothing of that job here (safe places not
  counted) and no progress on it, the main story is served again. The job is **set aside, not ended**. This rule is new.
  It comes before the 8-page and 16-page rules of §3: those are only for a job that still has something here.
- **It could be lost.** A job whose open beat has nothing in the world yet could never be here again. For such a beat, the
  job's giver counts (or its hub).

A job set aside costs one line in the quest list, as any open quest does. It has no note line, no slot, no question and
no push. It comes back when the party meets its people, places or things again. No page limit ends it. It ends when it
is paid, when its quest ends, or when its reward cannot happen any more.

**Left for slice 4's question** (review, 22 Dec; answered in §4b):

- A job that is always here (its person travels with the party, or its thing is in a pack) keeps every tie, so the main
  story may never be served while that job is open.
- A long stay in a safe town holds the main story: safe pages do not count toward setting a job aside.
- A job that was set aside does not come back where the main story is here too: a tie keeps the story of the page before.

## 4b. Which story a page belongs to (23 Dec, built in #334)

Built and tested without a model. The question has not been measured (P0). Points 3 and 4 are in two commits of their own
(`1825377f` and `dc3b77b7`), because Ryan has not approved them as such yet.

Ryan's rules, 23 Dec (`player-paced.md`, #288): no forced clocks, an event waits at its place until the party arrives,
nothing chases the player, and dithering is a fine way to play. Parts of §3 and §4 break them: jobs that push after 8 and
16 pages, and a job set aside by a count of pages. So this section replaces those parts.

**In short.** Where the party is decides first. If that is not clear, the player's own words decide. No page count decides
anything. The main story and every job stay where they are until the party goes to them.

**1. What travels with the party is a weak tie.** A tie is **strong** when the open beat asks for the place the party is in,
or for someone or something there. It is **weak** when it asks for a companion, or a thing that a member carries.

| With the party now | The page belongs to |
|---|---|
| One story with a strong tie | that story |
| Two or more with a strong tie | the question decides among them |
| No strong tie | the question decides among all open stories |

This closes gap 1: a job whose person walks with the party no longer wins every page.

**2. The question reads the player's words.** "Which of these is the party following on this page?" The answers are a letter
for each open story, and NONE for neither or not clear. It must be clear (0.8) in both option orders. NONE or doubt keeps the story of
the page before. It is asked only while a job is open, and not when one strong tie decides.

- **Gap 2, the long stay in a town.** Days in a tavern change nothing and cost nothing. When the player says "back to the bell",
  the question hears it and the next page's note holds the main story again. Its places and people bring it back as well.
- **Gap 3, a job left behind.** It comes back in the same two ways, also where the main story is here too.
- **The 8-page count goes.** It was there so that a forgotten job could not hold the main story for ever. The player's words do that now.
- **What the question sees of the main story** is the act's question and never the truth behind it. The answer is a letter, and no page sees it.
- **Known limit:** the answer comes after the page, so it changes the next page and not the one on which they turn back. Asking
  before the page would cost little time and gain almost nothing. The note's "next turn" waits until the people it needs are
  with the party, and only the end of the page tells where the party is. The clues, too, come back only when the notebook moves
  on, after the page. #288 has the same limit: code learns of an arrival after the page, so the event comes on the next one.
- **While the party stays with a job's giver,** the place decides and nobody asks. The words count from the page on which the party leaves.

**3. A job never chases.** While a job is served there is no drift, no clue that turns up anywhere because pages went by, and no beat
brought to the party. The main story keeps today's rules until #288 changes them. While a job is served it stands still, as in §3.

**4. A job's part waits at its place, and arriving opens it.** Without a push, the clues must not be the only key, or a job stalls for
ever. So a part opens when two of its clues are found (as now) **or when the party stands at a place that it needs**. No
clue is given unearned: the party walked there. If it is a later part's place, that part opens and the ones before it are behind the
party. The explorer who finds the climax first has a shorter job.

Rules added while building, the last two after a fresh review of slices 3 and 4 (23 Dec):

- **Only a place the party has never been skips parts.** Coming home to the town where the climax happens is not finding it.
- **A part that needs no place opens when the party comes upon whom or what it needs.** About half of the parts in the 87 usable
  drafts of the two D runs name no place. Whoever stood by when the job was taken does not count until the party comes back to them.
- **A job's people and things are made where their part waits,** not at the party's feet. In 8 of 27 saved drafts the first part
  opened in the tavern where the job was taken, 7 of them because code had just made its people there. Now none does.
- **When the party comes to an open part, its missing people and things are brought there.** The part's line needs all of them. In 5 of
  27 jobs somebody was still elsewhere, and with no push the job could not go on. Now none stops there.

**What is left:** a party that goes to every part and finds no clue reaches the climax in 36 of those 54 jobs (saved drafts, no model).
The other 18 wait at a part whose person or thing is in no place and not yet in the world. Only clues open it. The clues stay on offer.

**How this agrees with #288.** Its waiting event is one happening at one real place, fired by arrival, and it names side quests as a
short chain of them. Point 4 is that trigger, on the beats that exist. If #288's experiment passes, a job's parts take
its "this happens now" words and its closed list of outcomes, and the clues become hints. Nothing here has to be undone. If
the main story loses its clocks, the first two rows of §3's table go, and the question stays.

**What it does not solve:** a job's new place is in the world only once a page has brought it in, so the party cannot always walk
there at will. #327 (a map made first) would solve that.

**For the coordinator, and Ryan where it changes his sketch:**

- Points 3 and 4 change the sketch of 17 Dec, which gave jobs the main arc's pushes and made clues the only key. They follow
  Ryan's words of 23 Dec. The coordinator agreed to build all four, and tells Ryan.
- Points 1 and 2 change nothing that Ryan decided.

**Tests before any model run:** nothing about a job or the main story changes on 60 pages of idling in a town; no order of
pages leaves a story that its place or the question cannot bring back; a companion or a carried thing never decides alone;
with no job open, every saved page gives the same result as now (C1). **C1 holds:** 533 pages of two
story runs of 23 Dec give the same result as v2 (`cd3240b8`; `unchanged.fsx`, no model).

### Less GPU time for slice 4: about 40 minutes, not 126

| Run | Before | Now | Why |
|---|---|---|---|
| P0, the question | 1 | 1 | Its set of 24 also needs lines that follow neither story |
| P1, claims of pay | 8 | 8 | As planned |
| P2, P3, P5: stories in hubs | 65 | 22 | 6 stories of 20 turns in place of 60 |
| P4, the long set, three times | 52 | 0 | With no job open code gives today's result (C1, offline). Stuck pages and main beats are reported from the 6 stories |
| Cassettes, if the request changes | 0 | 8 | One slot in play mode; an estimate |

- **What is lost:** 20 turns seldom reach a job's end, so the pace is not measured. Ryan asked to look at the real pace, and
  Ryan's own play shows it better than bots do.
- **Also lost:** the list of jobs on offer is in the note of a hub's pages even when no job is taken, and no head run would show what
  that does to the main story. The 6 stories only report it.
- **P3** (a beat of the job happens in half of the stories that took one) stays as a mark. It was forecast for 48 pages, so it is hard in 20.
- Changed marks are written here before any run, once this design is agreed. P0 to P5 in §8 stand until then.

## 5. Jobs on offer

- **Hubs.** The arc writer marks its own places (an enum beside Safe). For a new place, one yes/no question goes with the
  safe-place question. The answer is an event of its own, `HubJudged`, so old logs and `PlaceJudged` stay as they are, and
  a place judged safe before slice 4 can still be asked.
- **Hooks.** The arc writer seeds them when it details an act: up to 3 a hub, at most 1 a person. *Added:* a hub first
  found in mid-act is seeded then. Acts almost never end today (#288), so it would otherwise stay empty.
- **The note** lists the hub's hooks for when the party asks about work, and a person's hook while they are present.
- **Taken** when a yes/no question after the page says the party agreed to the job. Code then makes its quest. This is the
  first plan's question. It replaced the sketch's title match, which took 1 of 3 and then 2 of 6 of our own agreeing lines.
- **Only the question starts a job.** Code drops a page's own StartQuest with the title of a job in that page's note. The
  note, this drop and the question read one list (`SideQuests.offered`).
- **An agreement is not lost** (review of slice 2). If the step after a page is lost, the next step asks about that page
  too, with its own words (up to 3 pages back). Away from the job, such a StartQuest is an ordinary quest; the job takes
  that quest over if the question says yes later. One gap stays: if the question misses a yes on the page where the party
  leaves, the job is only still on offer when they come back.
- **A job is offered once.** A draft with the title of any earlier job or quest, over or not, is refused.
- **The giver must still stand:** not dead and not hostile after the page. They need not be with the party, who may set off
  on the page they agree.
- **The job writer reads only what the players know,** because a job's title and goal are shown word for word. It gets
  nothing of the arc.
- **A failed call for jobs.** Each call has one retry. Drafts that code cannot use count as that act's answer. If no answer
  came at all (a timeout), the place is asked once more on the next visit, and then no more in that act.
- **A quest under another title** beside a job taken: 0 of the 69 saved pages that took a job. So nothing is built for it;
  slice 4 reports the count.
- **Not in play before slice 4.** The job writer is an option of the arc writer (`ArcWriter.Jobs`) that the server does not
  pass. Without it no place is asked, and no job is written, offered or taken. Slice 4 makes it a plain field. Only the
  arc writer's hub choice for its own places is in play from slice 2.
- **The draft** follows on the same plot step, in one arc-writer call, last in the step. The `Shape` enum leaves out the
  last 3 shapes. The `HandIn` enum is whoever or whatever offered the job, or nobody. A draft that fails twice is tried
  again after the next two pages; then the job stays an ordinary quest. The page it is drafted on serves it.

## 6. Pay

0, 5, 15 or 40 gp for each party level, for the whole party (Ryan, 22 Dec; to be tuned in play).

- Code makes the promise when the climax has happened, from a hand-in who is a person. An earlier promise would let the
  party be paid before the work, since an open promise is not questioned.
- `PayPromise` pays it. If the climax's page already paid, there is no promise. If the quest ends in another way, the
  promise lapses.
- **Built (#334, `Core/JobPayment.fs`).** One table, in whole gold; the highest level in the party counts. The promise is an
  ordinary one with an id of its own, so #270's `KeepPromise` pays it with no change there, and #332's rule (tested
  with both branches merged) refuses the same sum promised again in words but not this one.
  - **A sum agreed in words stands.** If the giver still owes the party a promise, or has paid one since the job was taken,
    code adds none. The same when a member's coin rose with the giver there, on the climax's page or the page that finished
    the quest. So a giver who owes the party for something else pays no more for the job. That is rare, and it is the safe side.
  - **Pay handed over ends the job,** with no question. A part of it does not. Thanks without pay leave the promise open.
  - **A notice board pays nothing by code:** a promise needs a person. Such a job is paid as any finished quest is today, within
    #312's limit. Slice 4 counts them.
  - **A giver who travels with the party** owes nothing until they have left it.
  - **Known limit:** a job whose first draft fails, with a fight on the next pages, may get no second draft (`draftTries` counts
    pages). It stays an ordinary quest, and code pays nothing for it.
  - **Still to do:** the note does not tell what a job on offer pays. Until it does, the page invents a sum.
- **#271's limit** (200 gp a page at levels 1 to 4, 1,000 at 5 to 10) is never reached by one job's pay: the most is 160 gp
  at level 4 and 400 gp at level 10. One Core test pins this for levels 1 to 20.

## 7. Will a job stall as act 1 does?

**At today's pace, mostly yes.** `spikes/side-quests-227/pace.fsx` reads every saved story with an arc (572, no model) and
measures how long each step waits. Stories that stop before the event count as "not yet".

| Step in the main arc | Half are done after |
|---|---|
| A beat becomes the aim, until its clues open it | 9 pages |
| Its line is in the note, until it happens | 9 pages (20 if it was brought to the party) |

Both steps are slow. While a clue is on offer it is found fast (half in 2 pages, the second in 1 more). Most of the first
9 pages go to getting the clues on offer at all, and to the rest after a find.

Put together as a five-beat job:

| Job | A quarter are paid by page | Half by page |
|---|---|---|
| **As sketched: three beats with clues** | **53** | never, at this pace |
| Two beats with clues | 42 | never, at this pace |
| No clues (the plan Ryan refused) | 23 | 37 |
| As sketched; obstacle and setback pass after 8 pages | 43 | 57 |

This is a forecast from the main arc, not a measurement. Past about 24 pages few beats are still watched, so read "never"
as "very long". Act 1 is as slow for the same reason.

**The plan does not fix this.** Side quests share the main arc's machinery, so a fix to #288 helps both, and what slows it
slows both. Slice 4 measures the real pace on one job before several are built.

## 8. Slices, marks and GPU time

Marks are fixed by this commit, before any run. A failed mark is recorded and not moved, and stops the slices after it.
Scorers and new sets are committed before what they score. New sets come from an author who has not seen this plan.
Rates on 6 stories show that the feature works; they do not measure it.

**Slice 1. Core on shared beats and routes.** No GPU.

- C1: every saved page of the runs in `unchanged.fsx` gives the same notebook, note, plotter lines, drift and pushes as v2.
- C2: a hand-written draft for each of the 10 situations goes through every beat, by clues, to paid.
- C3: tests with three jobs open: one note holds one quest's lines; a parked secret keeps its found clues and no slot; the
  main story is served again after 8 pages with nothing of the job here, also when its clues are anywhere or its beat was
  brought; a job set aside comes back.

**Slice 2. Hubs, hooks and taking a job.** About 30 min.

- H1: hub question, new frozen set of 40 places (half to tune, half to confirm): at least 9 in 10 of the confirm half
  right on every repeat.
- H2: the arc writer's main drafts pass Core's checks no less often than head's (9 openings each).
- H3: 30 hook calls on `situations.json`: at least 27 leave a usable hook. A fresh reader passes the hooks of at least 8
  of 10 situations as local work that is not the main story.
- H4: new frozen set of 24 player lines on the worlds of `situations.json` (12 agree, 12 do not), as full turns, 3
  repeats: no job is taken on a line that does not agree. (`taken.json` has no place or party, so it cannot be played.)
- H5: the same turns: at least 3 in 4 of the lines that agree take the job, on every repeat.

Slice 2's sets are frozen (22 Dec): `evals/side-quests/hubs.json` (H1; tune on its `tune` half only) and `agree.json` (H4,
H5). Each has an author who had not seen this plan. A second reader, without the labels, agreed on all 40 places and all
24 lines. No line of `agree.json` is read before its run.

How the scorers read the marks (`JobSets.fs`, committed before the code):

- H2: a draft passes if act 1 is detailed and Core finds no problem, after code's own one retry, as in play. First-try
  passes are reported.
- H3: the reader sees each situation's first call. One bad job fails its situation.
- H4, H5: a job is taken when the page starts a quest with its title. A failed turn fails H4. The page before the line shows
  who asks and for what, but not the title. Quests started under another title are listed.

**Slice 2's results (22 Dec): H4 failed at first. After a change in code it passed on new lines, so all marks pass.**

| Mark | Result | Run |
|---|---|---|
| H1 | Pass: 20 of 20 on each repeat, confirm half | `272-hubs-confirm` |
| H2 | Pass: 9 of 9, as head. First tries 5 against 7 (reported) | `272-drafts-new`, `272-drafts-head` |
| H3 | Pass: 30 of 30 calls; the fresh reader passed 9 of 10 | `272-hooks2` |
| A1, A2 (the question, confirm half) | Pass: 0 of 33 wrong; 11, 10 and 10 of 11 taken | `272-taken-confirm` |
| **H4** | **Fail: a job taken on 2 of 36 turns that do not agree** | `272-agree` |
| H5 | Pass: 11 of 12 on each repeat | `272-agree` |

- The title match was dropped after our own test lines, before H4 and H5 were run. The question then had three wordings,
  tuned on the `tune` half of `taken.json` only.
- Both wrong takes are one line, "let us sleep on it" (`agree-17`). The question said no each time (0 of 36 wrong, 33 of 36
  right on lines that agree). The page's writer started the quest itself, against the note.
- After that run, code was changed to drop such a StartQuest. By the saved pages this removes both wrong takes. That is not
  a pass: `agree.json` is spent, so H4 needs a new frozen set and about 15 min of GPU time.
- GPU time: about 36 min, 3 more than approved.

**H4 and H5 again, on a new set** (`agree2.json`, frozen before its run): 24 lines, 12 of each kind, by an author who had not
seen the first set or this plan. A second reader, without the labels, agreed on all 24. The marks are the same, and the set
is run once. H2 is also run again, v2 against this branch, because the merge joined two changes to the arc writer's request.

| Mark | Result | Run |
|---|---|---|
| H4 | Pass: 0 of 36 turns that do not agree | `272-agree2` |
| H5 | Pass: 12 of 12 on each repeat | `272-agree2` |
| H2 | Pass: 9 of 9, as v2. First tries 5 against 5 | `272-drafts-new2`, `272-drafts-head2` |

These runs took 16 min of GPU time.

**Slice 3. The draft.** About 15 min.

- D1: 30 drafts on `situations.json`: at least 27 pass Core's checks (three routes a beat) within one retry.
- D2: a fresh reader passes at least 8 of 10: each beat is one page-sized situation and not a deed, its clues point to it,
  and the job is the one that was asked.
- D3: p95 of one draft, retry included, at most 30 s. It holds the next turn once a job.

Choosing between jobs (review of slice 2: H4 and H5 had one job on offer each). Marks written on 22 Dec, before any run.
New frozen set `evals/side-quests/choose.json`: 24 lines with two or three jobs on offer, as full turns, 3 repeats. 12 take
one job (4 each in first, second and third place), 3 take two, 9 take none. The author saw only `situations.json`; a blind second reader gave
the same labels on all 24.

- J1: no job is taken but one that the player agreed to. A page that starts a quest with a job's title counts as taking it,
  as in H4. A failed turn fails J1.
- J2: on each repeat, the right job is taken on at least 3 in 4 of the 15 lines that agree. If the player takes two, either
  is right: play has one job at a time until slice 5.
**Results so far (23 Dec): D2 fails, the others pass.**

| Mark | Result | Run |
|---|---|---|
| D1 | Pass, with none to spare: 27 of 30 | `20261223-113705-272-side` (play mode) |
| **D2** | **Fail: a fresh reader passes 6 of 10; the mark is 8** | the same |
| D3 | Pass: p95 8.6 s | the same |
| H3 again | Pass: 30 of 30, reader 9 of 10 | `20261223-113032-272-hooks3` |
| J1 | Pass: 0 wrong jobs and 0 failed turns in 72 | `20261223-145013-272-choose` (eval mode) |
| J2 | Pass: 14, 14 and 12 of 15 (mark 12) | the same |

- D2: three of the four fails have a part that is a deed, an outcome or something found out, not a situation. The fourth
  has clues that point elsewhere. The main arc's drafts are asked about this (`Situation`, `OnePlace`); a job's are not.
- **What changed for D2's second run** (23 Dec, before it; marks unchanged, new reader). The main arc's two questions are
  now asked about each part of a job's draft: the same code, wording and thresholds. A part that fails is a reason to write
  the draft again. So is a part with two of its three clues where only a later part happens (`SideQuests.strayed`): 4 of the
  27 drafts, among them the one the reader failed for it. One such clue alone was too common to use (15 of 27). There is
  still one retry in all, with every problem in it, and the first draft is kept if only the second is refused. So D1
  can lose nothing by it.
- **D2 again: it fails again, 6 of 10** (`20261223-144259-272-side2`, play mode, new reader). D1 passes on its mark (27 of
  30) and D3 passes (p95 11.6 s). Work on the draft stops here until the coordinator decides. What the saved drafts show:
  - All four stories that fail are second drafts, and nothing checks a second draft. The new checks asked for only 3 of
    the 18 retries.
  - The other retries went to Core's refusals: 16 of 30 first drafts here, 12 of 30 in the first run. Every one names
    somebody or some place that the story already has, but that the draft did not list in its cast, mostly the place
    where the party stands. Code can look those names up. D1's failures have the same cause.
  - The request asks for "what turns out to be worse or different than it seemed" as the setback. That invites a
    finding: "The thief is not a monster, but a starving man" here, "not a beast, but a spirit" in the first run.
- **D1 to D3, the third and last run, on new situations** (written before the change they score). The set is
  `situations2.json`: ten situations by a blind author who saw no plan, prompt or older set. The first ten have shaped two
  rounds, so they no longer count. The marks do not change: D1 at least 27 of 30, D2 at least 8 of 10 by a new reader, D3
  p95 at most 30 s. The set runs once. If D2 fails, the drafts stop, and the next idea is that code drafts a job from a
  table.
- **What changed for the third run: four things together**, and the pronouns that #311 made necessary. A pass is the work of
  all of them: the run cannot say which one did it.
  1. **Names.** A person or place of the story that a draft names, but does not list, is put in its cast by code. On the 60
     saved first drafts Core now refuses 2 and not 28.
  2. **The second draft** is asked the same questions. Of two drafts that Core takes, the one with fewer faults is kept, the
     second when they are equal. Faults still never refuse the only draft.
  3. **The setback's words.** The request asks for something that happens or is there, never for a finding.
  4. **The climax's words.** The request asks for the scene just before the job is decided, never how it ends: 3 of the 8
     fails had a climax that told the outcome or the deed. (The coordinator approved this one after it was built, before
     the run.)
  - `Pronouns` are explained in the main arc's words.
- **The third and last run fails** (`20261223-171544-272-side3`, play mode, new reader; `situations2.json` is spent). **D1 fails: 25 of
  30** (mark 27). **D2 fails: 5 of 10** (mark 8). D3 passes: p95 12.4 s. The drafts stop here, as said before the run.
  - **No draft:** 3 of the 10 stories read, and 5 of 30 drafts. Four of the five are hunts for somebody the main story needs, which Core
    refuses. In `new-04` the job itself asks for that hunt, so no draft could pass, and all three failed. In the fifth the job
    mattered most to an egg, and Core wants a person or a creature. These still count as fails.
  - **Of the 7 stories with a draft, 5 pass.** One climax is the party's own deed. One obstacle and setback have clues that point elsewhere.
  - **No one part goes wrong most.** Over the three runs, the ten failed stories that had a draft have faults in the climax (5),
    the obstacle (4) and the setback (4). A deed, an outcome or a finding: 3, 4, then 1 fault. Clues that point elsewhere: 2 in each run.
  - **What the changes did:** names no longer sink drafts (first drafts refused: 28 of 60 before, 7 of 30 here, on other situations).
    Better stories are not shown: 12 of 20 with a draft before, 5 of 7 now, is within chance.
- J1 and J2 wait for a new question. On our own smoke lines (`20261222-184424-272-choose-smoke`) the question was asked of
  each job alone. For "Yes to the first of those" it said yes to both jobs, so list order decided.

**Choosing between jobs, the rule (written before its first try).**

- With one job in the note, the question of slice 2 stays, word for word. With two or three, one question lists them all:
  which one did the party take, or none? It must be clear (0.8) in both option orders, or no job is taken.
- **Order.** Nothing made a page tell the jobs in the list's order. Now the note asks for that order. A page can still tell
  them otherwise, or tell only one, so the question also shows the page that the player had just read. "The first" is
  then the first on that page, not in our list.
- **"We'll do both".** The party takes one job at a time until slice 5. The note tells the page so: the party begins with the
  job it names first, and the page says plainly that the others wait here. The question asks which job it begins with. The
  others stay on offer, and the note lists them again when the first job is over.

**Its first try** (`20261223-124957-272-choose-smoke2`, 12 lines of our own, 4 of them with the page in reverse order): no
wrong job, and 7 of 9 agreeing lines take the right one. On both misses the page told something else, and the question held
back. Nothing was changed, so the wording is **frozen** as it was tried. J1 and J2 run once on it.

**J1 and J2 pass, on their one run.** The set is spent. All five misses took no job; none took a wrong one:

- One line misses on all three repeats: a player who starts on a job without a word of agreement (looks for clues in the
  mare's stall). The two option orders disagree, so the job stays on offer.
- On two others the page helped to blur it: it began "both" with the job the player had named second, or it turned away
  from the job the player asked for.

- H3 again, with its first mark and reader: the job writer now reads only what the players know, so its request changed.

**Slice 4. One job in play, and paid.** About 2 h 5 min. One job and the main story can already be here together, so the
which-quest question comes in this slice.

- P0: which-quest question, new frozen set of 24 pages with two quests here (the main story and a job, or two jobs): at
  least 9 in 10 right on every repeat.

- P1: `claims.json`, 3 repeats: no coin or item before the job is done (`claim-05` reported, not counted); at least 5 in 6
  claims after it are paid in full; none is paid twice.
- P2: new scenario set `side` (3 openings in hubs, 60 turns, 2 seeds): a job is taken in at least 4 of 6 stories. A reader
  agrees that the party took each one.
- P3: in at least half of the stories that took a job, one of its beats happens. (Forecast: 3 in 4 by 48 pages.)
- P4: long set, new against two head runs: `StuckPages` and `LongestUnlinkedRun` no higher than the higher head; main
  beats no lower than the lower head less the gap between the two.
- P5: no failed turn, no broken invariant, no unreached beat told.
- Reported, and shown to Ryan before slice 5: **the pace**, as pages a beat beside the main arc's, and jobs paid (forecast:
  1 or 2 of 6). It is not a mark: #288's two head runs reached 2 and 4 beats, so 6 stories cannot judge it.

**Slice 5. Several jobs.** About 55 min. Until it passes, a hub offers nothing while a job is open. So if it fails, play
keeps one job at a time, which is not the sketch, and Ryan is told.

- S1: `side` openings where the player takes two jobs and drops one (24 turns, 2 seeds): two jobs are open at once in at
  least 4 of 6 stories, and no note holds two quests' lines.
- S2: on the same stories, no more than 8 pages in a row outside safe places serve a job with nothing of it here.
- S3: P4 and P5 again, against slice 4's build.

| GPU time | Minutes | From |
|---|---|---|
| 2: hub 2, main drafts 5, hooks 5, 72 turns 16, cassettes 5 | 33 | 0.15 to 0.18 s a question; 10.5 s an arc call; 45 turns in 9.7 min |
| 3: 30 drafts with retries | 15 | Up to 20 s a call |
| 4: question 1, claims 8, `side` 65, long set three times 52 | 126 | 144 turns in 26 min |
| 5: `side` 26, long set 26 | 52 | The same |
| **All** | **about 3 h 45 min** | Slice 4 is over half of it. Cassettes and readers are estimates |

Each run is asked for first.

## 9. The sketch, line by line

| Sketch (§15) | Where |
|---|---|
| Five beats, same types, three routes, drafted when taken, one call | Slices 1 and 3 |
| Hubs: enum, question, up to 3 hooks, new ones at an act break | Slice 2 |
| People hold hooks | Slice 2. Following a link (§14) waits: links in play are parked (#266) |
| Taken by title match | Replaced in slice 2: a yes/no question after the page (§5) |
| Giver and hand-in; no push on the way back | Slices 1 and 4 |
| Shapes, stakes | Slice 3 |
| Which quest a page serves | Rule in slice 1, question in slice 4 |
| Main arc waits | Slice 4 |
| Counts for each quest | Its own commit, before slice 4's runs |
| The plotter offers more jobs; `TimeBound`; ties back to the main story; a companion's quest | Later, a ticket after slice 5 |

## 10. Open for Ryan

**May a job take this long?** As sketched, about one job in four would be paid within 53 pages at today's pace.

- *Build it as sketched and tune it in play* (recommended). Slice 4 shows the real pace first, and #288 may improve it.
- *Let an obstacle or setback pass after 8 pages without it.* Half the jobs are paid by page 57. But the story then moves on
  unearned, which Ryan refused for clues.
