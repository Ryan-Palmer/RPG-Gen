# The revealed look (#243)

Written 19 Dec; revised the same day after the coordinator's review of 6405ee1. Follows #238 (`Core.PlayersView`) and
#239 (what the Narrator sees).

## 1. The problem

Since #238, what the DM's arc makes (the opening's people, and what `ArcStep.siteRoutes` sites in the plot step) is
made with a plain public look, so its secret role cannot leak: a person's `Visual` and `Description` are
`PlayersView.publicLook` ("an ordinary-looking person in everyday clothes"), a place's are its name, a thing's
`Description` is its name. Nothing ever replaced it. The book, the portrait and the picture kept the placeholder after
a page named the person.

## 2. The design

Structural: Core decides what gets a look and when, and keeps or refuses each look. The model writes only the look
text, and is never told the role.

1. **When: once a page names it** (`PlayersView.plain`): what the arc made (`arcMade`), not `unrevealed` (a page's
   words named it, the party went there, or it is in the party's hands), still wearing its plain look, not dead or
   destroyed. Never before: a look written blind would have only the name to go on and could contradict the role ("an
   old blind beggar" drawn as "a tall young man with a sword"), then stay frozen.
2. **What the writer reads** (`PlayersView.lookAsk`, `LookPrompts.user`): the world's genre and tone, the kind (a
   `CastKind`), the name, and the words of the newest 2 pages that named it (each page's narration, summary, shot and
   table answers that name it). Nothing of the cast entry's role or aim, nor a person's Concept, and nothing guessed
   from them. A new agent, `describer` (temperature 0.7), with its own instructions: what the eye sees, keep to the
   story's words, no thoughts, aims, secrets or history. Its schema is `{ Look: string }`.
3. **Core keeps or refuses** (`PlayersView.lookWritten`): refused if blank, only its name or the plain look (either
   would leave it plain and asked again), or already written. **No word check** (20 Dec, coordinator, on the first live
   check, §3): the protection is that the writer is never told the role, and the tests prove no secret reaches its
   prompt. A word check could only catch coincidences; on the live check it refused 9 looks, all a place's appearance
   words, and caught no leak.
4. **Refusals and failures** (`PlayersView.lookJobs`): each is recorded as `LookRefused` (it changes nothing in the
   world). The fewest refusals are asked first, then in the order made, at most 4 a step, so a few that keep failing
   never hold the rest back. After 3 it is not asked again and keeps its plain look (20 Dec: Core's built look, the
   naming sentence, was an action line or a picture's shot on the live check).
5. **The event**: `LookWritten(target, visual, description)`, only in a page's `Arced`. A person's and a place's
   `Visual` becomes the look, and its `Description` too while that is still the plain one (a description a page wrote
   since stays). A thing's `Description` becomes the look. `Visual` stays frozen otherwise; this is its one exception,
   once.

### Where in the plot step

Last (`PlotStep.plotStepWithin`, `LookStep.write`): after the plan, so looks never take its time, with their own
deadline (45 s) linked to the caller's (Plots.deadline, 3 minutes). A call the deadline stops is a refusal. Never after
a round page. Looks are kept apart from the notebook: they are `PlotStep.Looks` and `LookProblems`, not `Arc` and
`Problem`, so a step that only wrote looks is not a notebook change (`Notebook` stays None), and the eval's plot-step
counts and "NO PLOT" lines do not move because of them. They are logged on their own line ("LOOK:" in the runner, "the
look writer:" on the server). Stored, they go after the arc's events in the step's notebook.jsonl line; a step with
looks and no notebook change records the notebook as it stands, since the line needs one.

Not in the turn's pipeline: the turn and its cassettes stay as they are (a cassette miss is an exception, and the
opening's arc draft is recorded in both `compass` and `skirmish`).

**The cost.** The page that first names something is written and drawn with the plain look: the Narrator sees the plain
description, and the page's first picture sits the plain portrait. Every later page, and a redraw of that page, use the
written look.

### Portraits and pictures

`Portraits.looksOf` folds each page in two parts: its own events (what its first picture is drawn after),
then the DM's step (`Arced`, `Plotted`) and the asides, which the player asks for after it (#341). A look written in page N's step is a new look on page N, so its portrait is a
file of its own (`portraits/<id>/<hash>.png`) and the plain portrait drawn for page N's first picture is never taken for
it. A redraw of page N uses the look from page N's step. No existing story changes: before #243 nothing in `Arced`
changed an existing character's look. A place's `Visual` is a picture's setting line.

## 3. The first live check (20 Dec, run `20261220-102757-243-looks`)

Build 073f931, `run dev --seeds 1` (8 stories, 13 pages each, play mode), every look read by hand beside its secret lines
with `spikes/revealed-look-243/looks.fsx` (output kept beside the run as `looks.txt`). TurnFailures 0, no NO PLOT line.
(An earlier start, `20261220-102427-243-looks`, stopped after its header line and holds nothing.)

| | People | Places | Things |
|---|---|---|---|
| Named and plain at some point | 3 | 4 | 0 |
| Written by the model | 3 | 1 | 0 |
| Refused by the word guard | 0 | 9 (3 places, 3 each) | 0 |
| Built by Core after 3 refusals | 0 | 2 | 0 |
| Still plain at the end | 0 | 1 (The Descent Stairs: found by going, no naming sentence) | 0 |
| Looks that hint at the role | 0 | 0 | 0 |

(The opening's people in compass-shore and compass-trouble were written after page 0; compass-woods' Elder Varick after
page 10.) People: every look keeps to the page's words. Silas, "a frantic smuggler", is "a man in soaked, commoner's
clothing"; Elder Varick's "milky" gaze and "weathered" hands are the page's words, so the guard let them through.

Two faults, both on places:
1. **The word guard refuses only false positives.** All 9 refusals are appearance words: a place's role line mostly says
   what it looks like ("A narrow, damp passage...": narrow, passage; "a district of stalls and narrow alleys": stalls,
   narrow; the stairs: staircase, stone, winding). None was a secret, and nothing flowed from the role: the writer never
   saw it. It found no true leak in this run.
2. **Core's built look is not a look.** The newest sentence naming the place was an action line ("It was a dark, silent
   shape gliding toward the Alley of Sighs...") and a picture's shot ("A low-angle shot from the water's surface...").
   For a place that becomes the picture's setting line.

Minor: The Salted Eel's look carries the scene's props (a ledger in a puddle), not only the place.

**Decided (coordinator, 20 Dec):** delete the word guard for every kind, and after 3 failures keep the plain look
instead of building one. Both are in (5c36e77); the rerun below checks them.

### The rerun (20 Dec, run `20261220-122856-243-looks2`)

Build 5c36e77, `run dev --seeds 1` (8 stories, 13 pages each), **eval mode** (24576 / parallel 2, another eval in the
other slot), read the same way (`looks.txt` beside the run). TurnFailures 0, no NO PLOT line.

| | People | Places | Things |
|---|---|---|---|
| Written by the model | 5 | 2 | 1 |
| Refused | 0 | 0 | 0 |
| Still plain at the end | 0 | 0 | 0 |
| Looks that hint at the role | 0 | 0 | 0 |

No refusals at all, so the three-tries cap never ran. Every look keeps to the page's words: Silas Vane, "a disgraced
bell-ringer" selling the bell, is "a man near the water's edge with a face of utter indifference"; the Saltmarsh
Messenger, sent about a halfling's debt, is "a pale, trembling boy" with "ruined, sodden parchment"; The Deep Stair and
The Echoing Stair are stairs, gloom, rubble and a rusted helmet, all from the page.

Two things to watch, neither a leak:
1. **People's looks carry the moment.** Elias Thorne "strains under the weight of a heavy crate", Elara's "arms waving
   frantically", Elowen's "mouth open in a wide scream": the page's action, not a lasting look, so the portrait shows
   that moment. A prompt line ("how they look on any day, not what they are doing") would be the next step if Ryan
   wants it.
2. **The Low Watch**, an arc-made thing whose role is "rusted, ancient spears", was named on the page as a place ("the
   threshold of the Low Watch"), so its look is the alcoves and the smell. The writer followed the story's words, which
   is what it is told to do.

## 4. What is not done
- Sex and people as constrained fields on the cast entry (the review's choice over guessing them from the role): not
  done. It changes the arc writer's spine and detail schemas and so needs both cassettes re-recorded (GPU). With looks
  written only after a page names the thing, the page's words already carry what the players saw.
- Pre-existing, from #238 (not changed here): `Illustrate.lead` reads a person's sex and people from `Visual`, then from
  `Concept`. For an arc-made person the Concept is the secret role, so a portrait or picture prompt (served as
  `ImagePrompt`) can carry "goblin" from "a goblin spy posing as a halfling pedlar" while the look says neither.
- The People tab shows a person as last seen with the party (`Bestiary`): a look written after the party parted from
  them shows when they are next seen.
- Story eval runs (`Runner`, `PlotStep.plotter`) make the look calls: story runs across this change differ (DECISIONS),
  and the plot step's time grows by one call per look.
- The fake engine has no arc, so the e2e run does not exercise this.

## 5. Tests

- Core (`RevealedLookTests`): nothing is written before a page names it; the dead and destroyed are left out; refusals
  send it to the back, more than four stuck never starve the rest, and after three it is not asked again and stays
  plain; what the writer reads (no role); the event for a person, a place and a thing; a page's description kept; the
  refusals (blank, only the name, the plain look, written, quest).
- Engine (`ArcStepTests`, "revealed look step", fake writer): no look before a page names them, then looks for Netta and
  the ledger from the naming page's words, no secret in any prompt, the Narrator sees the look; a disguise and an aim
  never reach the prompt; a refusal is `LookRefused` and a look problem, not the plotter's, and the next step asks again;
  looks alone leave the notebook and the arc's events as without them; no looks after a round page; a writer past the
  deadline is a refusal; a look sharing words with the ledger's role is kept, and the role never reaches the prompt; a look from page 0's step is page 0's second
  portrait, and a redraw of page 0 uses it.
- Server (`PlayersViewTests`): once a page names her, the People tab shows the look, and the JSON holds neither the
  plain look nor the role.

## 6. The everyday look (#258)

**The fault.** A look is written once, kept, and drives the portrait. In the rerun (§3) the people's looks carried the
page's moment (Elias straining under a crate, Elara waving her arms, Elowen screaming), so their portraits keep that
moment for good.

**The change.** One line in the look writer's instructions (`LookPrompts.describer`): a person is written as they look
on any day, not what they are doing on the page. Nothing else changes.

**How it is measured: over the same pages.** A fresh story run gives other pages and other people, so it cannot compare
looks. `spikes/everyday-look-258/rewrite.fsx` rebuilds every request the writer had in `20261220-122856-243-looks2`
(5 people, 2 places, 1 thing; `PlayersView.lookAsk` over the pages up to the naming page, as play does) and sends each
3 times through the real writer (`LookStep.writer`, temperature 0.7) of one build. It runs once on the head build and
once on the new build, in the same Gemma mode; each writes `looks.txt` to its own run folder. Read by hand, head and
new side by side.

**Marks (written 21 Dec, before either run).** People: 5 people x 3 repeats = 15 looks an arm.

Counting rule. A person's look is **momentary** if it says what they are doing or feeling at the page's moment: a verb
of doing other than a plain stand, sit or lie (strains, waves, stumbles, clutches, screams, watches), a gesture, or a
passing expression or feeling (a scream, a stare of shock, a face of indifference, frantic, trembling). Where they are
(at the water's edge, in the mist) is **scene**: counted and reported, not a mark. A **lasting feature** is one a
portrait should keep: sex and age (man, woman, boy), build, face, hair, clothes, and what they carry. Ordinary details
the page does not give are allowed (the prompt allows them) if they do not contradict the page.

The 5 saved head looks under this rule: all 5 momentary (Silas's face of indifference, Elowen's scream, the messenger
stumbling, trembling and clutching, Elara waving, Elias straining), all 5 with scene. So the rule is stricter than the
issue's "3 of 5".

1. **Fewer momentary looks.** New: at most 3 of 15 momentary, and at least 6 fewer than head in the same replay.
2. **No lasting feature lost.** Every new person look says the person's sex or age as the page gives it (Silas and
   Elias a man, Elowen and Elara a woman, the messenger a boy). The messenger's parchment, a thing he carries, is in at
   least 2 of 3 new looks if head has it in at least 2 of 3. No new look contradicts the page.
3. **Not thin.** Every new person look gives at least two of build, face, hair, clothes and carried things.
4. **No failures.** No failed call and no blank or name-only look (what `PlayersView.lookWritten` refuses) in new.
5. **Places and the thing, reported apart** (3 x 3 = 9 looks an arm): no new look of them says what someone is
   doing, and each keeps the page's main shape where head keeps it in at least 2 of 3 (a staircase for The Deep Stair
   and The Echoing Stair; the alcoves for The Low Watch).

Leaks are not marked: the writer is never told the role (§2), and this change does not touch what it reads.

**Result (21 Dec, play mode): the line fails marks 1 to 3; not kept.** Head `20261221-184826-258-head` (build
f610b56), new `20261221-184854-258-new` (the same build with the line "For a person, write how they look on any day,
not what they are doing or feeling on this page." after the first rule; the build stamp reads f610b56-dirty). Both
replays took about 25 s together. Read by hand under the rule above:

| Person | Head momentary | New momentary | New, what changed |
|---|---|---|---|
| Silas Vane | 3/3 (indifference) | 3/3 (indifference, one watching) | nothing |
| Elowen | 3/3 (screaming) | 1/3 (shivering) | the scream is gone; clothes kept |
| Saltmarsh Messenger | 3/3 (stumbling, clutching) | 3/3 (clutching, trembling) | gains clothes ("damp, travel-worn") |
| Elara | 3/3 (waving) | 3/3 (waving, arms raised) | nothing |
| Elias Thorne | 3/3 (straining) | 3/3 (straining) | gains "sturdy build" |
| **All** | **15/15** | **13/15** | |

1. **Fails:** 13 of 15 momentary (mark: at most 3), 2 fewer than head (mark: at least 6).
2. **Fails:** Elowen look 3 and Elara look 3 say "figure" (and "the person"), not a woman. The parchment is kept 3/3.
3. **Fails:** Silas's looks give only a face of indifference, and Elara's give nothing of build, face, hair or clothes
   (head is as thin for both).
4. Met: no failed call, no blank or name-only look.
5. Met: the places and the thing keep their staircase and alcoves, and none says what someone does.

The failure does not hang on this rule being stricter than the issue's "3 of 5": of the issue's own three people,
Elara and Elias keep the action 3/3, and only Elowen loses her scream.

Why (a reading, not measured): for Silas, Elara and Elias the page's only words about them are the action, and the next
rule ("Keep to what the story's words say about it... Never contradict the story") may win; the line takes the moment
out mostly where the page gives something else (Elowen's clothes). Against that: Elias gains an invented "sturdy build"
3/3 and still strains, so the writer does invent and keeps the action anyway. Only one wording at one place was tried
(in the instructions' list); a note after the request (`LookPrompts.user`, the lever `docs/holly-lessons.md` measured)
is untried, and a pass on a second try over the same 5 people would be weaker evidence. The brief allowed one line, so
the prompt is unchanged. Ryan's call: try the line as a note after the request, let the writer invent an everyday look
where the page has only an action, write the look later once a page describes the person, or keep this line for its
small gain.

**Second try (Ryan, 21 Dec, written before the run): the same sentence after the request.** The sentence moves out of
the instructions and goes last in `LookPrompts.user`, after "WRITE NOW". The marks above stay the same, and so does the
head (`20261221-184826-258-head`). The new arm is the same replay. This is a second try on the same 5 people against
the same frozen marks, so a pass is weaker evidence than a first try would be.

**Second try, result (21 Dec, play mode): fails marks 1 and 3; not kept.** New `20261221-190905-258-new-end` (build
7cb4e54 with the sentence after "WRITE NOW", people only; the build stamp reads 7cb4e54-dirty). Compared with the same head.

| Person | Head momentary | End note momentary | What changed |
|---|---|---|---|
| Silas Vane | 3/3 | 3/3 (face of indifference) | nothing |
| Elowen | 3/3 | 2/3 (mouth open in a cry) | slight or slender build, soaked clothes, 3/3 |
| Saltmarsh Messenger | 3/3 | 3/3 (clutching; one trembling) | gaunt face, salt-stained travelling clothes, 3/3 |
| Elara | 3/3 | 3/3 (arms raised; no longer waving) | travel clothes or a cloak in 2/3 |
| Elias Thorne | 3/3 | 1/3 (straining) | sturdy build 3/3; carries the crate in 2/3 |
| **All** | **15/15** | **12/15** | |

1. **Fails:** 12 of 15 momentary (mark: at most 3), 3 fewer than head (mark: at least 6). If the messenger's clutched
   parchment counted as a carried thing, the count would be 10 of 15 and still fail.
2. Met: every look says man, woman or boy, and the parchment is kept 3/3.
3. **Fails:** Silas has only his face of indifference (3/3). One of Elara's looks gives nothing of build, face,
   hair or clothes.
4. Met: no failures.
5. Met: the prompt for places and the thing is unchanged (the note is for people only).

The end note does better than the line in the instructions: the lasting features come back, and Elias carries the
crate instead of straining. But the page's moment stays wherever it is the only thing the page says (Silas's face,
Elara's arms), and this placement fails the frozen marks too. Prompt unchanged.

## 7. A structured look for people (#258, redesign)

Written 22 Dec, before any code or run. Two prompt lines failed (§6): the look is one free sentence, so when the page
holds only an action, the action goes in it.

### The choice

| Option | For | Against |
|---|---|---|
| (a) The look written with the arc's cast, hidden until the reveal | Written before any page's moment | Its writer knows the role, so the look can leak it, and #243's protection (the writer is never told) is gone. The page is written without it and may contradict it. It changes the spine and detail schemas: `compass` and `skirmish` need a new recording. Stories already saved have no such look, so today's writer stays as a second path |
| **(b) A structured look: closed choices and short fields, no field for an action** | Same writer, same protection, same moment; no turn, arc or cassette request changes; one event and one stored text as before | More is invented, so it may contradict the page (mark 2) |
| Write it later, once a page describes the person | Uses only the story's words | Many are never described; the plain look stays |
| Invent everyday features, by prompt | One line | Tried after the request: it does invent, and keeps the action (12/15) |

**Chosen: (b), for people only.** Places and things had no fault: their request and schema stay byte for byte.

### The design

- Core `PersonLook`: `Who` (Woman, Man, Girl, Boy, Person, Band, Creature), `People` (Human, Dwarf, ..., Other), `Age`,
  `Build` as closed choices, every list written out in the request; `Kind`, `Hair`, `Clothes` and `Mark` as a few words,
  "none" allowed. Core writes the one line that is stored
  (`PersonLook.text`), so `LookWritten`, the book, the portrait and saved stories do not change.
- `Who` for the odd cases the saved runs show: several people under one name (a crew) are a Band; a thing that is no
  people of the world (an animated suit of armour) is a Creature; a silhouette or a cry is written as an ordinary person,
  and `Person` is the answer when the words do not give the sex.
- `Kind` says what a Creature, or a people not on the list, is (a wolf, a tabaxi). Core refuses such a look without it, and
  the writer is asked again.
- The free fields can still hold a moment: a short one ("hair whipping as she runs") fits. The fields ask for lasting
  things and there is none to ask what happens, which makes a moment unlikely, not impossible; mark 1 measures it. Core
  drops the parts of a field that say there is nothing, and what goes past 12 words.
- `Mark` is one lasting feature the story's words give, else "none": a required mark is where a passing face would go.
- **No field for what they carry.** On the saved pages nearly everything held when a person is named is the scene's (a
  crate, a chest, a club, a wreck), and a portrait would keep it for good.
- A person has their own instructions and request; the prose path for people goes. No switch.
- A look already written stays as it is.

### Marks (before any run)

**Amended 22 Dec after the coordinator's review of 126dfeff; no run has happened yet, on either arm.** Marks 3 and 5
passed faults the build had (a build word alone made a look "two", and a wolf could be stored as "A creature"), so both
are stricter, and mark 4 counts Core's new refusal.

These are the marks of a new design. The counting rule for **momentary** is §6's, word for word. One clause of §6 does not
carry over and is not claimed: the messenger's parchment (mark 2), since carried things are out by design. **This is a
design change, made before any run, and not a pass on the old mark 2:** by that clause this design fails, whatever the
runs below show (coordinator, 22 Dec: accepted as a design change).

**Two sets.** *Gate*: the 24 people of `20261220-153034-232-dev-new` (13) and `20261221-192146-253-dev-new` (11), counted
but not read, 2 repeats = 48 looks an arm. *Old five*: §6's people, 3 repeats = 15 looks an arm; a third try on seen
people, so weak evidence by itself. **Head is replayed too**, in the same Gemma mode and session, from a checkout of
18be7d1c (the last commit before the code) with that commit's spike (amended before any run: the gate runs were made in
eval mode and `20261221-184826-258-head` in play mode, and runs of the two modes are not compared). The four dev head
runs of #232 and #253 were read while designing and are not used. *Reserve*, counted (9 people) and not read: the three
talk runs of #253 (`-202904-253-talk-head-a`, `-211947-253-talk-head-b`, `-211947-253-talk-new`), for a next try, since
reading the gate's looks uses it up.

1. **Momentary.** Gate: at most 9 of 48 (19%), and at least 40 points below head's share. Old five: §6's mark (at most 3
   of 15, and at least 6 fewer than head). If a free field lets a moment through, that is recorded, and the prompt is not
   tuned on this set.
2. **True to the page.** Against what the page says of that person (sex, age, people, build, hair, clothes, a lasting
   mark): old five 0 of 15 contradict it; gate at most 2 of 48. Where the page gives a lasting feature that a field can
   hold, at least 80% of the gate's looks keep it.
3. **Not thin.** Every look of one person (a woman, man, girl, boy, or a person whose sex is not known) gives at least two
   of hair, clothes and mark. The build is not counted: it is a closed choice that is always answered.
4. **No failures.** No failed call, nothing `PlayersView.lookWritten` refuses, and no creature or unlisted people without
   its kind (`PersonLook.text` refuses it). How many fields Core dropped as too long is not seen in the stored line; a look
   made thin by it fails mark 3.
5. **Odd cases**, in every look:
   - A name the page uses for several people is told as a band.
   - What the page shows as no person (an animal, a ghost, a suit of armour) is told as what it is, by its kind: "creature"
     alone, or a man or a woman in its place, fails.
   - A people the page names is in the look, one outside the list included.
   - Where the page gives the sex (a word, or he or she), the look has it; "person" there fails. Where the page does not,
     "person" is right and a chosen sex is counted and reported, not failed.
6. **Places and things** are not run: a test pins their request and schema to head's.

Reported, not marked: how alike the invented looks are (the same hair or coat for everyone), scene words, and carried
things.

### Result (22 Dec, eval mode): marks 1, 2, 3 and 5 fail

New build 9ac5354, head 18be7d1, one after another in one slot, 189 calls. New: `20261222-024846-258s-old5-new`,
`-024859-258s-gate1-new`, `-024929-258s-gate2-new`; head: `-024952-258s-old5-head`, `-025013-258s-gate1-head`,
`-025100-258s-gate2-head`. Counted by a fresh reader (a Sonnet agent) over all 126 looks of people, both arms shuffled
under plain ids; the reader was not told there were two arms, though the two styles are easy to tell apart.

| Mark | New | Head | |
|---|---|---|---|
| 1 Momentary, gate | 11 of 48 (23%) | 46 of 48 (96%) | **Fails**: the mark is at most 9. The 40-point gap is met (73) |
| 1 Momentary, old five | 0 of 15 | 14 of 15 | Met |
| 2 Contradicts the page | 0 of 48, 0 of 15 | 0, 0 | Met |
| 2 Keeps the page's lasting features, gate | 33 of 42 (79%) | 22 of 42 (52%) | **Fails**: the mark is at least 80% |
| 3 Thin, one person | 13 of 46 gate, 6 of 15 old five | every one | **Fails**: the mark is none |
| 4 Failures | 0 of 63 | 0 | Met |
| 5 Odd cases | 9 fail, all "person" where the page gives the sex | 16 fail | **Fails**. The one band is told as a band; no creature or unlisted people came up, so `Kind` is untested live |
| 6 Places and things | pinned by a test | | Met |

**Marks 1 and 2 are near misses that hang on doubtful reads.** Mark 1: "flushed, weathered skin" (2 looks) and "deep lines
of weariness" (1) could be read as lasting, which would give 8 of 48, inside the mark. Mark 2: two of the nine "person"
looks are a Ferryman whose sex only his title gives; without them it is 33 of 40 (83%), inside the mark. The reader's count
stands, since the rule was fixed before it. Marks 3 and 5 fail on any reading.

**Where the faults are.** All 11 momentary looks have the moment in `Mark` ("Eyes that dart wildly", "Trembling hands",
"Nervous, darting eyes"); no other field held one. The thin looks are "none" for hair or clothes. The nine
odd cases are the `Person` answer used although the page says he or his. So each fault is an escape or a free field, not
the structure. Looks also read badly where hair does not say hair ("Short, dark, and unkempt").

The build is far better than head on every mark, but it fails its own, so it is not merged on this result and nothing was
tuned on it. The gate set is now seen; the reserve (9 people) is not.

## 8. The second version (22 Dec, the last round)

The coordinator approved a second version; if it misses, #258 stops and Ryan chooses. §7's result stands as recorded.

**Changes**, each a closed choice in place of an escape or a free field:
1. `Mark` is a closed list: clouded eyes, a missing eye, a missing ear, a missing hand, a scarred face, a crooked nose,
   weathered skin, freckles, a tattoo, or no mark. Core writes its words.
2. "None" for hair or clothes is only for a band or a creature: Core refuses any other look without both, and the writer is
   asked again as for any refusal (`PlayersView.lookAttempts`, 3). A bald head is an answer.
3. The request says that "he" or "she" on the page settles the sex. `Person` stays for a page that gives neither.

Also, how the line reads: Core adds the word "hair" where the field leaves it out ("short, dark and unkempt"), and starts
each part in lower case.

**What the closed list loses** (offline, a fresh agent over the words of 119 saved people outside the gate): 9 people have
a sure lasting mark, 10 marks in all: clouded eyes 3, a missing eye 2, weathered skin 2, a scarred face 1, a missing ear 1,
an unusual skin colour 1. The list holds 9 of the 10; it loses the skin colour ("skin like bruised fruit", a goblin). A
person with two marks keeps one.

**The gate** (frozen in 9d4d6875, before the build): 25 people nobody has read for #258, in
`spikes/everyday-look-258/gate2.tsv`, picked by hash order from the 74 people of twelve saved runs (`freeze.fsx`), at most
two of one name. Runs from before #243 are used too: what the writer would read is rebuilt from their pages. 2 repeats an
arm, 50 looks, new and head (18be7d1c) in the same slot, eval mode. §6's old five are run on the new build only (3 repeats,
15 looks); their head is `20261222-024952-258s-old5-head`, the same mode. A fresh reader scores both arms, shuffled.

**Marks (committed before the second version is built or run):**
1. **Momentary**, by §6's rule: gate at most 9 of 50, and at least 40 points below head. Old five at most 3 of 15.
2. **True to the page**: gate at most 2 of 50 contradict it, old five none; where the page gives lasting features, at least
   80% of the gate's looks keep all the clear ones.
3. **Not thin**: every look of one person gives both hair (or a bald head) and clothes.
4. **No failures**: a refused look is asked again as play does, at most 3 times in all; none is left without a look, and at
   most 5 of the 50 needed a second try.
5. **Odd cases**, as §7's mark 5, in every look.
6. **Places and things** pinned by the tests, as before.

Settled for the reader before the run, since §7's count hung on them: a trade or title alone ("the Ferryman") does not give
the sex; weathered skin and lines are lasting; flushed, weary, nervous, darting and twitching are passing.

### Result (22 Dec, eval mode): marks 2 and 5 fail

New build db2df033, head 18be7d1c, one after another in one slot, 115 looks. Runs `20261222-042513-258v2-gate-new`,
`-042553-258v2-old5-new`, `-042608-258v2-gate-head`. Counted by a new reader (a Sonnet agent), both arms shuffled under
plain ids.

| Mark | New | Head | |
|---|---|---|---|
| 1 Momentary, gate | 0 of 50 | 50 of 50 | Met |
| 1 Momentary, old five | 0 of 15 | (14 of 15, §7) | Met |
| 2 Contradicts the page | 4 of 50 gate, 0 of 15 old five | 1 of 50 | **Fails**: the mark is at most 2 |
| 2 Keeps the page's lasting features, gate | 43 of 44 (98%) | 32 of 44 (73%) | Met |
| 3 Without hair or clothes | 0 of 65 | every one | Met |
| 4 Failures | none; no look needed a second try | none | Met |
| 5 Odd cases | 4 fail | 5 fail | **Fails**: the mark is none |
| 6 Places and things | pinned by tests | | Met |

**One fault, in two of the 25 names.** The four looks that fail mark 2 are the same four that fail mark 5: both looks of
the Grey Fog and both of the-shattered-sentinel, which the arc cast as people and are not. The page shows a fog bank, and
for the sentinel only a thudding and a scrape of metal. The writer gave each the look of a party member on the page: Bram's
breastplate and shield, Hilde's braids and plate. The answer was a man or a woman, not a Creature, so `Kind` again was
never used. Here the new build is worse than head, which wrote a mist and a shape in the dark: a portrait would show the
wrong person, for good. Why it did so is not measured.

Reported, not marked: the looks are much alike. Of the gate's 50, 38 have wool, 30 are sturdy and 30 have weathered skin,
whether or not the page gives it.

Not merged, and nothing was tuned on this result. This was the last round, so the choice is Ryan's. The gate is now seen.

## 9. After the second version: two offline checks for Ryan's choice (22 Dec, no model run)

### How often is a named "person" not one?

Every person the arc made and a page named, in 35 saved runs (20 have any, 147 people). A fresh agent read the name, the
DM's secret role and the page words. It reported only counts for the 49 people still unread, so they stay unread.

| What it is, by its role | Of 147 | In the unread 49 |
|---|---|---|
| One person | 135 | 47 |
| Several people under one name | 8 | 1 |
| A creature (two animated armours; the third is unread) | 3 | 1 |
| No being at all (the Grey Fog) | 1 | 0 |

So 4 of 147 (3%) are not people; the gate drew 2 of the 4. For 6 of the 147, 3 of them people, the page only hints: a cry,
a sound, a shape.

**Does Core know it? No.**
- The kind: the arc writer answers Person, Place or Thing, with no case for a creature, and it answered Person for all four.
- The bestiary: `ArcStep.creation` gives no stat block, so all 147 are the default commoner.
- Only the role's free text says it ("a hollow suit of plate armor", "a creeping, unnatural mist"). Core has it (the
  person's `Concept`); the look writer is never told it.

**Rules in code, tried on the saved data:**

| Rule | Catches | Wrongly stops | |
|---|---|---|---|
| A word list over the name and role (animated, undead, mist, ...) | 4 of 4 | 1 of 143 | The words were picked from three of the four, so this flatters it. A list to keep for ever |
| Refuse a look that shares 4 or more words with a party member's look | the 4 bad looks | 0 of the gate's other 46 (at most 3 shared) | The limit was picked after seeing them. It stops a copied look, not a fog written as an ordinary man |
| A fourth answer in the arc's cast, Creature, beside Person, Place and Thing | not tried | not tried | The writer who knows the role answers a closed choice, and code then follows it. It changes the arc request, so both cassettes need recording again |

With any of them the name keeps its plain look, but that look is "an ordinary-looking person in everyday clothes"
(`PlayersView.publicLook`), which is also wrong for a fog. It should be the name alone, as for a place.

**The 49 unread people cannot test this**: only one of them is not a person. They can show that people did not get worse.
The rule itself needs other cases, such as made-up asks or new stories with haunted things.

### Why the looks are alike

Partly the request, partly the model's own habit, partly the set. The request has no example looks, but it prints the closed
lists. Counts are looks that have the word; "not on the page" means the request's page words do not.

| | Head, 50 | First version, 48 | Second version, 50 | Second, not on the page |
|---|---|---|---|---|
| sturdy (or stocky, burly, broad) | 1 | 26 | 30 | 28 |
| weathered (or lined) | 5 | 6 | 30 | 27 |
| wool | 0 | 9 | 38 | 38 |
| short (hair, or a beard) | 0 | 21 | 39 | 37 |

(The first version's looks are of other people, so its column is a guide, not a pair.)

- **Weathered skin: most likely our list.** It rose from 6 to 30 when `Mark` became a closed list with `WeatheredSkin` in it.
  The request says NoMark unless the story gives the mark; the writer mostly did not keep to that.
- **Sturdy: most likely our list too.** `Build` has it, and the build must be answered even where the page says nothing.
- **Wool and short hair: the model's own.** Neither word is in the instructions. "Choose something ordinary that fits the
  world" gets the same ordinary answer each time, and more often once hair and clothes were always required.
- **The set.** 21 of the 25 are in the one cold, wet shore world, many of them fishermen and ferrymen. Wool is in 38 of the
  42 looks there and in none of the 8 from the other two worlds.

None of this was tested by changing one thing at a time. Ways to vary them, not tried: Core drops a mark or a build the page
does not give, or Core draws the build, age and hair colour by dice where the page is silent, so the writer fills in less.

## 10. Creature in the arc's cast (22 Dec, Ryan's choice; the last round)

Written before any code. Ryan chose the fourth answer (§9). If it misses its marks, #258 is parked.

### The design

- **The arc writer answers Person, Creature, Place or Thing** (`ArcDraft.Kind`, `CastKind`). It knows the role, so it
  makes the choice; code follows it. No word list.
- **Creature** is a being that acts and is not one of the world's peoples: an animal or a monster (a beast), an undead, a
  spirit, an animated object (a haunted armour), a force of nature that acts (a being of mist). **Person** is anyone of the
  world's peoples, human or not, whatever they are called or wear. The definition stands once, in the arc writer's
  instructions, by sort and with no example beings, since examples come back as story (`docs/holly-lessons.md`).
- **Several people under one name** are a Person, as today; the look writer's Band then tells them as several.
- The draft gives `Role` before `Kind`, so the choice follows the role just written.
- **A Creature's look is its name alone**, set when it is made (`ArcStep.creation`), so the look writer is never asked for it.
  A page may still describe it later. The look writer's request does not change by a byte, so §8's result for people holds.
- **In all else a Creature is as a cast person was**: a character in the world, who can be there at the opening, want
  something, own a front, be who a side quest matters to, or be hunted.

**Not covered:** the reviser's `Replace` has no kind, so it can still turn a person no page has met into something else.
A story already saved keeps its kinds. `Who.Creature` stays in the look writer for a non-person cast as a Person by mistake.

### The sets

- **Fresh cases**: 16 worlds written by another agent and frozen before the build, not read by the builder
  (`spikes/everyday-look-258/creature-cases.json`): 4 with a haunted object, 4 with a beast, 4 with a being of mist, spirit or weather,
  and 4 traps with only people, whose names or looks suggest a creature. Each is an opening as a story has one, sent through
  the real draft (`ArcStep.draft`), 2 repeats, 32 drafts an arm.
- **Ordinary openings**: the three of `Samples.openings`, 4 repeats, 12 drafts an arm.
- Head (this branch before the build) and new run side by side in eval mode.
- **Truth**: a fresh reader labels every cast entry from its name and role, both arms shuffled, the kind given hidden: one
  person, several people, a being that is not a person, a place, a thing, or a natural thing with no will.
- **The unread people**: the 49 of `pool2.tsv` without any that §9's reader called a creature or a thing (dropped by script,
  not read; it was one), so 48. 2 repeats on the new build, 96 looks. This assumes that the arc writer calls such a one a
  Creature, which the fresh cases measure.
- A few drafts on worlds the builder writes may be run first to see that the build works. They are not scored, and the prompt
  may change only before the frozen cases are first run.

### Marks (before the cases are frozen and before the build)

1. **Enough to judge**: the fresh cases give the new arm at least 20 cast beings that are not people. With fewer, the rule is
   not tested, which is not a pass.
2. **Beings are Creature**: at least 90% of them, and at least 80% of each of the three sorts of case. At most 2 are answered
   Person. A natural thing with no will may be Creature, Place or Thing, but not Person.
3. **People stay Person**: over both sets, at most 2% of the entries that are one person or several people are answered
   Creature.
4. **The arc is no worse**: drafts that end without a spine or without act 1's detail are at most one more than head's; the
   writer's calls a draft are at most 10% more than head's; and the ordinary openings do not fill with monsters: beings that are
   not people, a draft, at most 0.5 more than head's.
5. **Real people did not get worse** (the 96 looks, by §8's reader rules): momentary at most 18%; at most 4 contradict the page;
   at least 80% keep the page's clear lasting features; every look of one person has hair (or a bald head) and clothes; none is
   left without a look, and at most 10 needed a second try; at most 2 fail as an odd case. The last is looser than §8's none:
   the set is twice the size, and the fault that §8 found there has its own marks now.
6. **Pinned by tests**: a Creature is made with its name as its look and is never asked for one; it binds, is at the opening and
   may own a front; the look requests for people, places and things are the same as before.

### Result (22 Dec, eval mode): marks 1 to 4 pass, mark 5 misses by one look; merged with the miss

New build 2ee5440c, head 55caf9fc, side by side. Runs `20261222-125506-258c-fresh-new`, `-130222-258c-openings-new`,
`-130229-258c-people-new`; head `-125223-258c-fresh-head`, `-125920-258c-openings-head`. Two fresh readers (Sonnet agents): one
labelled all 719 cast entries from name and role, the other scored the 96 looks.

| Mark | New | Head | |
|---|---|---|---|
| 1 Beings in the fresh cases | 40 (at least 20) | | Met |
| 2 Beings answered Creature | 49 of 52 (94%): beasts 10 of 10, mists 10 of 12, objects 15 of 15 | no such answer | Met |
| 2 Beings answered Person | 1 (at most 2) | 20 of 44 | Met |
| 2 Natural things answered Person | 0 of 16 | 0 of 12 | Met |
| 3 People and groups answered Creature | 1 of 115 (0.9%, at most 2%) | | Met |
| 4 Drafts not whole | 0 of 44 | 0 of 44 | Met |
| 4 Calls a draft; beings a draft in the ordinary openings | 3.36; 1.0 | 3.50; 1.08 | Met |
| 5 Momentary; contradicts the page | 0 of 96; 0 | | Met |
| 5 Keeps the page's lasting features | 71 of 86 (83%, at least 80%) | | Met |
| 5 One person without hair or clothes; second tries | 0; 2 | | Met |
| 5 Odd cases | **3 of 96 (at most 2)** | | **Misses** |
| 6 Pinned by tests | | | Met |

**The miss.** Three looks, of two people both named Elowen, say "person" although the page says "his" or "her". It is the
look writer's `Person` answer, which this round did not touch, not Creature. The three were checked against the page and
are real, so the count stands.

**Creature did what it was for.** The one being cast as a Person is a "spectral guardian" with a person's name. The one person
cast as a Creature is "a tall, veiled figure seen moving between the trees". Also seen, not marked: 3 of the entries read as a
place or a thing came out a Creature, and two people were given Mira's copper-red hair, green cloak or people where the page
does not describe them.

**Before the scored run**, on worlds the builder wrote (`creature-tune.json`), the first wording called a gang named The
Wolves a Creature. The definition then said that the kind goes by what an entry is, never by its name; after that all 25 people
and beings of six worlds were right, and the prompt was frozen.

**Failed, and accepted (Ryan, 22 Dec).** The agreement was to park on a miss. Ryan was shown the 3 of 96 against the limit of 2
and that agreement, and chose to merge with the miss. The mark stays as it was and stays failed; the "person" looks are #310.

**What the fault is (Ryan, 22 Dec: "Genders don't have to be binary anyway").** "Person" is not wrong in itself. The only fault
is a look that disagrees with how the story speaks of someone: a character the story calls "they" is right as a person. In
these three the story says "his" or "her". The mark's result stays 3 of 96, accepted.
#310 is about such a disagreement, and #311 would give every character their own pronouns, which would cover it.

Both cassettes were recorded again in play mode on 22 Dec, after v2 was merged in.

### After the review (22 Dec)

- **Fixed: a picture read the hidden role.** A creature's look is its name, so `Illustrate.lead` went on to its `Concept`, the
  arc's secret role: "The Hollow Knight, a man." The world a picture is made from (`Illustrate.worldAt`) now carries no secret
  role (`PlayersView.roleless`, the rule the Interpreter's view already had), and a look that is only a name gives no lead
  ("The Moss-Man" is not "a man").
- **Fixed, small:** "An unicorn", "A wolves", "ghostly woman woman", "hidden under a hood hair"; "no hair" now reads as bald.
- **Picture prompt:** a cast member whose look is only a name is cited as "the figure in <ref_image_N>", not "the person".
- **Known, left:** a disguised monster keeps its name as its look and is voiced by the narrator, so it may stand out. A band, or
  a creature described in some other way than by its name alone, is still cited as "the person".

These came after the scored run, which was not repeated: no model prompt changed.
