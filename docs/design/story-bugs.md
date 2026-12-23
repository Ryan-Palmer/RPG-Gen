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

Not done: the ticket's "put each act next to its own result" for won rolls told as failures. It changes every turn page's
request, so it needs its own A/B. The questions after a page (plot steps) still read the player's words with the hidden
act in them.

## 3. #386: the opening's event is forgotten

Cause: only the opening's storyteller is told `Arc.Opening.Situation`; page 0's summary said "The story began at ...".
Of 776 saved openings with an event, 0 had it on record. Now the Resolver's state on pages 1 and 2 ends "AS THE BOOK OPENED,
on page 0 (the pages above tell what has happened since): ..." (776 of 776). Those requests change, so the compass cassette must be
recorded again. No live run yet.

Two reviews shaped it. Page 0's summary was the wrong place: the Journal could tell the reader what the page had left out. Until
the chronicle (page 7) was too long: on 21% of those requests the party had left the place, and in two books the person in the
event was dead. It is not told in a fight, nor for an arc drafted after page 0 (61 of 953), whose opening no page told. The
event can still reach the reader through the beat, as page 0's storyteller was asked to tell all of it.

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

**Risks.** A creature for every creak: the count of new creatures is a mark. A sound from the next place should be made
there (`CreateCharacter` names a place); a blow at it is still refused until the party goes, and the refusal must say where.

**Step 1, the question alone. Marks set before any run:** 40 saved beats (`near-cases.tsv`; 20 YES, 20 NO, the first of each
that two blind readers agreed on, of 90 picked by code), each asked 3 times, the majority counted. A sure YES (0.8 in both
orders) on at least 16 of the 20 YES and at most 1 of the 20 NO. The wording was committed before a beat was read.

**Step 2, only if step 1 passes.** Never asked on a round page or while nobody in the party is awake. The Resolver is offered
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
| Disciplined or cruel (guards, cultists, a bandit captain, an ogre) | **Captured.** They stay, no longer fighting, and their leader holds the party's weapons. | 11 |
| Cowardly (goblins, bandits) | **Robbed.** They leave for a neighbouring place with the party's weapons. No way out: captured. | 73 |
| Pack or mindless (wolves, rats, skeletons) | **Left for dead.** They wander off to a neighbouring place. Nothing is taken. The same when no foe is left there. | 42 |

If somebody friendly is there, alive and awake, they are the one who tends the party; the kind stays the same.

**Waking.** The short rest we have: every stable hero wakes with 1 HP and may spend Hit Dice, and an hour passes. So at least
one hero can act at the page's end. The dead stay dead. Weapons move to a named foe in the state, so they can be followed, bargained
for, stolen or won back; coin, spell focuses and everything else stay.

**The player's words** on that page were written for heroes who lay unconscious. They are not played as acts and roll nothing;
the storyteller has them as what the heroes meant to do. The page ends with the heroes awake and the player to act.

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
the book does not close on a page that was not told to end it.

**Replay** of all 126 saved falls (`fell.fsx`): 70 robbed, 39 left for dead, 16 captured; somebody can act after the page in all
125, and no invariant breaks. In the other one, from before falls were made stable, all die of their saves.

**Live check, marks set before any run:** 20 saved falls (`fell-cases.tsv`: 8 robbed, 6 left, 6 captured, picked by code), one page
each, with the words the player really wrote next. A blind reader, told what code made, answers for each page:

1. The right kind is told (who stayed or left, and the weapons taken or not): at least 18 of 20.
2. A hero is awake as it ends: 20 of 20. No hero struck, moved or robbed of anything else: at least 19.
3. The page shows that what the player wrote was meant and not done: at least 18, and nobody does it on any page.
4. Robbed: the way they went is on the page in at least 7 of 8.
