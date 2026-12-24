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
request, so it needs its own A/B. The questions after a page (plot steps) still read the player's words with the hidden
act in them (#408).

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

Not done: the plotter is not told, and the scene question it writes after page 0 may point elsewhere.
Not done: the "short list of what was left open"; it belongs with the notebook.

## 4. #383: a threat that is only heard (design, not built)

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

**Risks.** A creature for every creak: the count of new creatures is a mark. A sound from the next place is made here, since
`CreateCharacter` puts people where the party is; if that reads wrong, the question must ask about here only.

**Marks.** 40 saved beats labelled by two readers (20 with something alive and near, 20 without): YES on at least 16 and at
most 1. Then dev stories, head against new: refusals for "nobody here" at most half; new creatures at most 1.3 times
head's; fights no more than head's range.

**Not chosen.** A page limit after which the threat must arrive: that is a clock. A typed field in every Resolver answer:
it changes every request and invites a threat on every page.
