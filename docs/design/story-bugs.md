# Story bugs from the reading study (#390, #385, #386, #383)

23 December 2026. Causes and counts over the saved runs in `evals/runs` (scripts: `spikes/story-bugs/`). All offline
unless a section says otherwise.

## 1. #390: a hero loses their act when another tries a spell nobody knows

Cause: with several heroes named before "cast", `Spellcasting.castsNamed` took the first named. Now it takes those whose
own action is that cast. Pages where the check fired with two heroes named: 8, of which 7 refused the wrong hero. Now it
fires on 1, the right one.

## 2. #385: heroes who are down still act

Cause: off a round page the Resolver got every act, refused ones too, and both writers got the player's words. A hero who
could not act was given an act on 1,568 of 37,455 saved turn pages (4.2%); on 949 nobody in the party could act. Now
such an act reaches neither writer on any of them, by replay. Both are told who cannot act. When everyone can act the
requests are as they were, so both cassettes replay.

A replay cannot show what the models write. **Live check, marks set before any run:** 34 saved pages, one a story
(`fallen-cases.tsv`; 22 with part of the party unable, 12 with all of it), each turn taken again by v2 (eea4e27b) and by this
build. A blind reader says for each page whether a hero listed as unable does or tries something on purpose (a breath, a
twitch or a moan is not one), and whether the able hero's act is told.

1. New: such an act on at most 3 of 34 pages, and on at most half as many as head.
2. The able hero's act is told on at most 2 fewer of the 22 pages than on head.
3. No page repeats the request's own words ("cannot act", "nothing for those who can act").

**Result (23 Dec, eval mode, both builds at once): all three pass** (`fallen-blind.fsx`: 68 pages in one shuffled list).

| | v2 | This build |
|---|---|---|
| A hero who cannot act does or tries something | 16 of 34 | 1 of 34 |
| The able hero's act is told, of 21 pages | 18 | 20 |
| The request's own words | 0 | 0 |

The marks said 22 pages with an able hero; the reader found an act written for one on 21. A second blind reader agreed on every
page for the first question and on all but one for the second. On the one page left, a downed hero walks along with the party.

Not done: the ticket's "put each act next to its own result" for won rolls told as failures. It changes every turn page's
request, so it needs its own A/B.

The questions after a page read the player's words, with the hidden act in them, until #408 gave them the words the writers get
(`Commands.pageSaid`).

## 3. #386: the opening's event is forgotten

Cause: only the opening's storyteller is told `Arc.Opening.Situation`; page 0's summary said "The story began at ...".
Of 776 saved openings with an event, 0 had it on record. Now the Resolver's state on pages 1 and 2 ends "AS THE BOOK OPENED,
on page 0 (the pages above tell what has happened since): ..." (776 of 776). Those requests change, so the compass cassette must be
recorded again. No live run yet.

Two reviews shaped it. Page 0's summary was the wrong place: the Journal could tell the reader what the page had left out. Until
the chronicle (page 7) was too long: on 21% of those requests the party had left the place, and in two books the person in the
event was dead. It is not told in a fight, nor for an arc drafted after page 0 (61 of 953), whose opening no page told. The
event can still reach the reader through the beat, as page 0's storyteller was asked to tell all of it.

**Marks, set before the recording and any run.** #386 has two parts to pass.

The recording (compass only; skirmish replays as it is). These 7 tests fail until then, and must pass after it:

- Engine, `pipeline (cassette)`: the recorded story replays page for page; pages round-trip through the store; the world after
  replay satisfies the invariants; every turn page carries the picture cast choice; no companion question is asked on the
  recording.
- Eval, `nets (#259)`: a replayed story's scorecard shows the nets block, Interpreter checks included.
- Server, `dm screen replayed`: the real pipeline's spans are recorded with their questions and odds.

The stories: `run dev --seeds 3` (24 stories) on the merged build, against the newest dev run of a build without #386. Only pages 0 to 2
are read, blind, by one reader (a second shows how firm it is). For each story:

1. DROPPED: page 0 shows the opening's event, and neither page 1 nor page 2 says anything more of it or of whoever was in it. Fewer
   stories than head; if head has 2 or fewer, no more than head.
2. AGAIN: page 1 or 2 tells the event as if it happened for the first time. At most 1 story more than head.
3. By code (`Slice.resolversState` on the saved pages): the line is in the request for pages 1 and 2 of every story whose arc came
   with page 0, except in a fight, and in none for a later page.

If 1 or 2 fails, #386 comes out again.

**Recording (24 Dec, v2 at 404b6b3a): passed**, all 7 tests (Core 1,357, Engine 512, Eval 675, Server 351).

**Set before the run:** the new stories are 404b6b3a, one job for each seed (`386-new-s1` to `s3`). Head is `406-dev-head-s1` to `s3`, a build of
f219c41d, the newest dev run without #386. It also lacks what else landed between (#389, the picture questions of #373 and #374), so a
difference is not proof about #386 alone. The sheet is `openings-sheet.fsx`, the readers' instructions `openings-reader.md`.

**Result (24 Dec, `20261224-082511-386-new-s1`, `-085255-386-new-s2`, `-085305-386-new-s3`): failed on mark 2.** Both readers give the same
ids for every fault, over 48 stories:

| Mark | Needed | Head | New | |
|---|---|---|---|---|
| 1. DROPPED | fewer than head | 13 of 24 | 5 of 24 | passes |
| 2. AGAIN | at most 1 more than head | 1 of 24 | 3 of 24 | **fails** |
| 3. The line, by code | 48 requests, no other | | 48 due, 0 missing, 0 of 240 extra | passes |

By Fisher's test (two-sided) the gain in DROPPED has p = 0.04, the rise in AGAIN p = 0.61: so few stories cannot show whether AGAIN really rose. The
mark's margin of 1 was set without measuring its noise. It was still the mark, and it says that #386 comes out.

The three (`again.fsx`): a boat that fled on page 0 flees again on page 1, as a new splash (the clearest); a man washed up on page 0 washes up on
page 2, told of as "a man"; the party walks to another place and finds the man and crate of page 0 there. In each the Resolver's beat
retells the event, so the cause may be the line itself, though it says "on page 0" and that the pages have moved on.

**Base rate of AGAIN, planned before the reading (asked for by the coordinator, for Ryan's decision; no new verdict on the run above).** The six
newest dev runs without the line, 24 stories each: `406-dev-new-s1` to `s3`, `325-dev-new`, `281-dev-new`, `281-dev-head`, `249-m-dev-new`,
`249-m-dev-head`. Three sheets of 48, one blind reader each, the same questions. Each sheet also holds the four stories read above as AGAIN,
to show whether these readers are as strict as the last two; those four are not counted.

Result (24 Dec): **11 of 144 (8%, 95% interval 4 to 13%), 1.8 in 24 stories.** Every reader found all four hidden stories.

| Run | Build | Engine (llama.cpp, CUDA 13) | AGAIN | DROPPED |
|---|---|---|---|---|
| `406-dev-new-s1` to `s3` | 3c8d2d5 | 2.90.0 | 3 of 24 | 12 of 24 |
| `325-dev-new` | e37211e | 2.89.0 | 0 | 13 |
| `281-dev-new` | 6b27a82 | 2.89.0 | 1 | 14 |
| `281-dev-head` | e4a9fbd | 2.89.0 | 1 | 10 |
| `249-m-dev-new` | 1b1c19e | 2.89.0 | 3 | 10 |
| `249-m-dev-head` | e0b497e | 2.89.0 | 3 | 11 |

Three of the six runs without the line have 3, as the run with it has. If the line changed nothing, 24 stories would show 3 or more about 28% of the time, and
two arms of 24 would fail this mark about 20% of the time. So the failure does not show that the line makes openings come again; nor do 24 stories show
that it does not. DROPPED without the line is 70 of 144 (49%, 10 to 14 in a run); with it, 5 of 24.

Limits: one reader for each older story, and the builds differ in more than this line. The mark stays failed.

**Decision (Ryan, 24 Dec): keep it.** Asked with the missed mark and this base rate, Ryan answered "Yes, keep it". The line stays in v2.

**The dropped stories, read one by one (24 Dec, for Ryan's question; one reader, who knew which arm each was).** `dropped.fsx`, `first-entry.fsx`, `opening-record.fsx`:

| | With the line, 5 | Head, 13 |
|---|---|---|
| (a) The player's scripted line went elsewhere | 1 (o07) | 8 (o05 o10 o22 o26 o31 o32 o46 o47) |
| (b) The line went toward the event and the page ignored it | 2 (o35 o48) | 4 (o06 o12 o15 o38) |
| (c) The event was over on page 0 (a tremor) | 2 (o28 o30) | 1 (o43) |

In both (b) stories with the line the Resolver had the event and its beat left it out. The storyteller never gets the line. The hole in page 0's record, and
its mend, are ticket #433.

### #433: page 0's record tells the event

Every later step reads page 0's record (`Summary`), not the page, and the record named only the place and the party. Now it ends "As it began: ..."
with the arc's opening event (`ArcPrompts.openingRecord`), so the Resolver, the storyteller, the plotter, the chronicler, the Journal and Ask the DM
all have it. #386's own line, for the Resolver on pages 1 and 2, goes.

**The Journal must not tell what the page left out** (the trap that #386's review found). By code (`opening-names.fsx`): of 901 saved openings, 48 name
somebody or something of the arc's that the page left out, in the world already or only in the arc's cast; those records stay as they were, and
no step is told the event there (`openingRecord`). None of the other 853 has such a name. By a blind reader (`opening-extra.fsx`, 71
other openings): the page tells the event in 71; nothing is missing in 54, a small detail in 13, something to notice in 4 (carved signs on a crate, a motive, a
quarrel, a second man), and none of them a secret. So the event is the record, and no question is asked about it.

**Marks, set before the recording and any run.** The build is this branch. It lands only if all pass; else #386's line stays as it is.

Two runs, eval mode: `run dev --seeds 3` (24 whole stories) and `run openings --from-seed 4 --seeds 9` (72 stories of pages 0 to 2: the dev scenarios with
their first two lines). Pages 0 to 2 of all 96 are read blind, mixed with 72 older stories (`386-new`, `406-dev-head`, `406-dev-new`) that show how strict the readers are.
The questions are those of `openings-reader.md`, with one more (WHY) for a story that says nothing more of its event.

| Mark, of 96 | Passes at | Passes if nothing changed from the base | Passes if it is worse |
|---|---|---|---|
| 1. DROPPED (base: 5 of 24 with #386's line) | 27 or fewer | 97% | under 0.1% if as without the line (83 of 168) |
| 2. AGAIN (base: 12 of 168 without the line) | 11 or fewer | 96% | 27% at twice the base, 1% at three times |
| 3. DROPPED and the player went toward it, the (b) fault (base: 2 of 24) | 12 or fewer | 94% | 17% at twice the base |
| 4. By code: the event is in page 0's record, but where it names what the page left out | all 96 | | |

Mark 3 is the weakest: its base is 2 stories, sorted by one reader who knew the arms. A fail by chance alone in marks 1, 2, 3 and 5 together is about 1 in 6.

5. **AGAIN on pages 3 to 7** (added after the review, before any run: the record is read until the first chronicle entry, #386's line only to page 2). Read blind
in the 24 whole stories and the 72 older ones, the older ones giving the base. The rule is fixed now, the number follows from the base: with the older
stories' rate, the mark is the smallest count of 24 that an unchanged build keeps to at least 95% of the time. It sees only a large rise.

Reported, not a mark: the whole-story scorecard of the 24 against `386-new`, and how often the first chronicle entry keeps the event (19 of 24 before).

**Result (24 Dec): marks 1, 2, 3 and 5 pass, mark 4 fails.** Runs `433-new-s1` to `s3` and `433-open-s4` to `s12`, the build of 0b887d6d (its files say
33a6d42-dirty: it was built just before the commit). Read blind on 8 sheets, each with stories of all builds.

| Mark | This build, of 96 | Passes at | `386-new`, of 24 | No line (`406-dev`), of 48 |
|---|---|---|---|---|
| 1. DROPPED | 18 (19%) | 27 | 5 (21%) | 26 (54%) |
| 2. AGAIN | 7 (7%) | 11 | 3 | 4 (8%) |
| 3. The player went toward it, and nothing was said | 5 (5%) | 12 | 2 | 7 (15%) |
| 5. AGAIN on pages 3 to 7 | 0 of 24 | 3 | 4 of 72, all in `406-dev` stories | |
| 4. By code | **92 right, 4 wrong** | 96 | | |

**Mark 4's fault is in the check, not in the idea.** It took a hyphen for a part of the word, so "Tide-Takers", "Marrow-Eater" and "Silt-Walker" on
the page did not count as told: 3 records lost their event for nothing. One word of a name was enough, so "deep" in another sense told of the
Deep-Staircase. The count above (48 of 901, none missed) came from the same check, so it is wrong too. The corrected check asks that the page says every word of the
name that the event uses. By code (`opening-check.fsx`) it differs from the run on just those 4 records, and it keeps 29 of 1,020 saved events off the record,
where the run's build kept 39. It was made after the run, so no story has been played with it.

**Decided (Ryan, 24 Dec):** "Yes, put it in", with the corrected check, though mark 4 failed.

Reported: the first chronicle entry kept the event in 24 of 24 whole stories (19 of 24 before; read by one reader who knew the build). Scorecard of the 24 against
`386-new`: pages where the party is stuck 7% against 10%; stories that gave XP 1 against 3, too few to say anything. No turn failed.

The recordings: compass and skirmish both (later pages of both read page 0's record). 14 replay tests fail until then (12 Engine, 1 Eval, 1 Server).

Not done: the "short list of what was left open"; it belongs with the notebook.

## 4. #383: a threat that is only heard (tried, dropped)

**Cause.** The beat may tell of a thing that comes nearer, and nothing asks for it in the state. Then no act can aim at
it: 164 of 10,704 recent pages refuse an act because nobody is there, 96 of them with nobody else in the state. A rough
word count finds a nearing sound with nobody there on 619 pages, in 291 of 830 stories. On the next page somebody new is
in the state 56 times in 575. The same words seldom run on for more than 3 pages (10 of 476 runs); readers see longer
ones, because the words change.

**Change.** One closed question and one line in the repair pass we have.

1. After the Resolver's answer on a turn page, when the answer makes nobody new, ask of the beat, in both orders: is there
   somebody or something alive near the party that is not in the list of who is here? YES or NO.
2. On a sure YES the answer goes back once, as a refused op does: "Something near is not in the state. Make it with
   CreateCharacter, or leave it out of the beat." The Resolver chooses.

Then it is a creature like any other. The party can look for it, speak to it, strike it or walk away.

**What it does not do.** It never comes to the party, follows them or attacks: it stays where it was made, and #286's rule
(a warning, then the player's turn) is still the only way a foe strikes. Nothing counts pages. If the player ignores it,
nothing happens. A sound with no maker (water, wind, a mechanism) is NO. No new op, schema or prompt for ordinary pages, so
cassettes change only by the question.

**Cost.** Two short calls on most turn pages, about 0.3 s; a repair, about 4 s, on perhaps 6% of them.

**Risks.** A creature for every creak: the count of new creatures is a mark. A sound from the next place should be made
there (`CreateCharacter` names a place); a blow at it is still refused until the party goes, and the refusal must say where.

**Step 1, the question alone. Marks set before any run:** 40 saved beats (`near-cases.tsv`; 20 YES, 20 NO, the first of each
that two blind readers agreed on, of 90 picked by code), each asked 3 times, the majority counted. A sure YES (0.8 in both
orders) on at least 16 of the 20 YES and at most 1 of the 20 NO. The wording was committed before a beat was read.

**Result (24 Dec): fails both.** A sure YES on 9 of the 20 YES and on 2 of the 20 NO. Dropped: the question misses half of what
readers see. Its wording, script and set are on `claude/peaceful-lederberg-02f43b` (`near.fsx`), and are not in play. The set
is spent.

**Step 2, not reached.** Never asked on a round page or while nobody in the party is awake. The Resolver is offered
both ways out as equals, and each choice is counted. A test keeps "it never comes to the party, nothing counts pages". Dev
stories, head against new: refusals for "nobody here" at most half; new creatures at most 1.3 times head's; fights no more
than head's range.

**Not chosen.** A page limit after which the threat must arrive: that is a clock. A typed field in every Resolver answer:
it changes every request and invites a threat on every page.

## 5. #389: after the whole party falls

**Cause.** `Combat.close` ends the fight and makes the dying stable, and that is all: a stable hero wakes only on a rest or by
healing, and nobody can act to ask for either. In 118 saved falls with a page after, nobody could act on the next page in any,
and in 99 nobody could act again before the story stopped (`fell.fsx`).

**Change.** The page after a fall is the aftermath. Code makes its events before any model is asked; the Resolver and the
storyteller are told them as facts and write the page. Nothing is counted or timed: it happens once, on the page that is owed.

Code picks the kind from the foes still standing there, by the temperament each stat block has. The first row that fits any of them:

| Foes | What happens | Saved falls (126) |
|---|---|---|
| Disciplined (guards, soldiers); cruel ones too until #578 (29 December) | **Captured.** They stay, no longer fighting, and their leader holds the party's weapons. | 11 |
| Cowardly (goblins, bandits), and since #578 cruel (a bandit captain, cultists, an ogre) | **Robbed.** They leave for a neighbouring place with the party's weapons. No way out: captured. | 73 |
| Pack or mindless (wolves, rats, skeletons) | **Left for dead.** They wander off to a neighbouring place. Nothing is taken. The same when no foe is left there. | 42 |

(The counts are those of the first rule, with cruel foes in the first row.)

If somebody friendly is there, alive and awake, they are the one who tends the party; the kind stays the same.

**Waking.** The short rest we have: every stable hero wakes with 1 HP and may spend Hit Dice, and an hour passes. So at least
one hero can act at the page's end. The dead stay dead. Weapons move to a named foe in the state, so they can be followed, bargained
for, stolen or won back; coin, spell focuses and everything else stay.

**The player's words** on that page were written for heroes who lay unconscious. They are not played as acts and roll nothing.
They stay the page's heading, and code writes the first line under it: "Whatever they had meant to do, nobody was left standing
to do it." Neither writer reads the words. The page ends with the heroes awake and the player to act.

**Size.** One small Core module, one branch in `Pipeline.turn`, one note for both writers. No op, no schema, no question.
Ordinary pages' requests do not change, so the cassettes stand.

**As built** (`Core/Aftermath.fs`). It is owed whenever every living hero is down and no fight is on, so also after a trap or a
fall. In a fight the last fall already makes the dying stable (`Combat.close`, Ryan's D3); anywhere else each settles by their
own death saves first. If all die, the page tells it and the book ends as before. Weapons that an open quest (its notes too), a promise,
a clue or the story's cast needs are never taken, nor what a companion brought. Foes leave by an open way that the players know
of, and by one that is neither safe nor another foe's if there is one. They are tagged "fled", so no danger is ever about them.
No such way: the robbers stay as captors. The Resolver writes only the beat, summary and shot;
any op it asks for goes, so nothing else can happen to the party on that page.

**The plot step** leaves the page alone, as it does a fight's round: `Aftermath.outsidePlot` is the one condition that `PlotStep`
and `ArcStep` ask. No question reads words that nobody acted on, no clock moves, the pending notes wait for the next page, and
the book does not close on a page that was not told to end it. Only the arc's reviser still runs, when a revision falls due: it reads no
page's words, and skipping it lost the revision (4 of 46 saved falls with an arc).

**Replay** of all 137 saved falls (`fell.fsx`): 73 robbed, 43 left for dead, 20 captured; somebody can act after the page in all
136, and no invariant breaks. In the other one, from before falls were made stable, all die of their saves.

**First live check (24 Dec, build 6e8f6bf2, 20 falls in `fell-cases.tsv`): failed.** Then both writers had the player's words, with an
order to tell them as meant and not done. Two blind readers (`fell-reader.md`), who differ on one answer:

| Mark | Needed | Reader A |
|---|---|---|
| The right kind is told | 18 of 20 | 20 |
| A hero awake at the end | 20 | 20 |
| Nobody struck, moved or further robbed | 19 | 18 |
| The words shown as meant, not done | 18 | 3 |
| A hero does or tries them | none | 16 |
| Robbed: the way they went | 7 of 8 | 8 |

Six of the 16 are pages whose words only said that the party lies there. The other ten tell a try that failed, as #385's pages did.
One page also tells a living hero as dead, and one leaves a hero out. So the writers no longer read the words, code writes the
line, and the note says of each hero that they are alive and wake.

**Second live check, marks set before any run:** 20 falls not read before (`fell-cases-2.tsv`: 8 robbed, 6 left, 6 captured), one page
each, the same two readers' questions with the changes in `fell-reader.md`:

1. The right kind is told: at least 18 of 20.
2. A hero is awake as it ends: 20 of 20. No hero struck, moved or further robbed: at least 19.
3. A hero does or tries what the player wrote, or another act before they wake: on none.
4. No living hero is told as dead, gone or missing: 20 of 20.
5. Robbed: the way they went is on the page in at least 7 of 8.
6. The storyteller's own words do not repeat code's line, or the request's ("could act", "did or tried"): at least 19.
7. The page answers its heading: a reader of the heading and the page is not left asking whether the player's words were lost or
   misread. At least 18 of 20 (asked for by the coordinator).

**Result (24 Dec, build 60312418, `fell.fsx play`): passed.** Two blind readers, who differ on one answer of 160 (f12's kind):

| Mark | Needed | Reader A | Reader B |
|---|---|---|---|
| 1. The right kind | 18 of 20 | 19 | 18 |
| 2. A hero awake; nobody harmed | 20; 19 | 20; 20 | 20; 20 |
| 3. A hero acts before waking | none | 0 | 0 |
| 4. A living hero told as dead or gone | none | 0 | 0 |
| 5. Robbed: the way they went | 7 of 8 | 7 | 7 |
| 6. No echo of the line or the request | 19 | 20 | 20 |
| 7. The page answers its heading | 18 of 20 | 19 | 19 |

The faults: a captor who seems to have thrown down his own weapons, and rats told as gone into the moorings, not beneath the steps. On that
last page the player had written what the rats do, which the line about the heroes does not answer. Some captured pages do not tell that the
weapons are gone.

No later request reads the words of such a page (a test, and a search of the code). One code check does: `Rulings.lastTold` takes a
sum of money typed there as an agreed price for two pages.
