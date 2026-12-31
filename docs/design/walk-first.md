# The walk first, then the act (#574, #544)

30 December. Counted on every saved run, no model (`spikes/walk-and-act-574/`). **Nothing is built: this waits for the coordinator's yes.**

## The count

1,057 typed pages outside fights name another known place and hold a word of going; 764 of them a place near by that the map's button would take them to. On those the log arrives on 250, stays on 485 and goes elsewhere on 29. Most that stay are no going of the whole party (one hero goes, a look toward it).

The rule in play (`PartyMove.saysGoingTo`, #288) asked of every such place, with "quietly" and "cautiously" allowed and nothing standing against the walk (no foe here or there, no captors, no danger):

| | pages | different lines | log arrives | stays | elsewhere |
|---|---|---|---|---|---|
| all runs | 148 | 58 | 64 | 70 | 14 |
| since 27 December | 79 | 47 | 34 | 42 | 3 |
| of these, not pressed today (no way was told) | 35 | 18 | 17 | 18 | 0 |

The rule before "quietly" was allowed, since 27 December: with no roll the log arrives on 31 of 35 pages, with a roll on 12 of 56. So the roll swallows the walk, as #574 found.

**Is it right?** Against #574's two blind labellers: it moves 40 of the 154 lines that take everybody to the place (29 more are not in this count), and 1 of the 132 where they agree that not everybody goes there. That one is "Bram heads for the pine woods to see what has been watching us". The rule was written on other lines, but "quietly" was allowed after some of these were read.

## Why it can be done now

`walk-then-act.md` parked #544 because a turn would need two states. It need not: `beginStage` already puts events before the player's words are read (`Turn.Opened`: a thrown weapon back in hand, a foe drawn in from next door). A walk there is seen by every step after it.

## The plan

1. `beginStage`: when the rule fires and nothing stands against it, the page's first event is `PartyMoved`.
2. Interpreter, dice, Resolver and Narrator then work at the new place. The act keeps its roll. Today a pressed line loses it (`withoutRolls`).
3. One note to the Resolver and the storyteller: on this page they walked from A to B and are there; tell the walk in a sentence.
4. The map's button, far places, fights, climbing and swimming stay as they are.

It widens #288 from told ways to every known place near by. That takes back a part of #435 ("typed words send nobody") and changes the five Engine tests that say so. #589 measured the same widening by itself: 17 right, 2 elsewhere.

**Not mended:** #502's unknown places (code has no place to match); lines where one hero goes; "the stairs", "down there"; an act first and then the walk.

## Built, and the marks (written before the fresh lines were)

The coordinator said yes to the plan and the widening. In the build: `PartyMove.walkFor` (which place), `PartyMove.walk` (its events, with the march where code has measured the way), `Press.Came` (told to the Resolver; nothing is asked or forced), `Prompts.cameNote` (the Interpreter). Tighter than the count in three ways: one hero of several who goes moves nobody; after the place's name the words end or go on with a small word or an act ("the mill pond" is not the mill); nobody leaves past somebody who stands in the way of a job. Looser in one: a foe at the place they go to does not stop them, as with the button, so #544's own line can work.

**The lines.** Ten saved starts drawn by code from the runs of 29 December (`starts.tsv`). An author who has seen neither the rule nor the code writes eight lines for each: four on which everybody goes to a known place and does something there, and four that are no such going (one hero goes, a plan, a question, talk or a look about a place, an act first).

| | Mark | Needed |
|---|---|---|
| W1, harm, no model | lines that are no going of everybody, moved by the rule | **0 of 40** |
| W2, help, no model | goings that the rule sees | at least 20 of 40 |

Then played once by head and by this build with the same dice: up to 20 goings that the rule sees, two from each start by their order, and 10 of the others, one from each start. A reader who does not know the builds reads the pages.

| | Mark | Needed |
|---|---|---|
| P1 | goings where the log ends at the place named | at least 9 in 10, and more than head |
| P2 | goings where the page has the act done, or tried, at that place | at least 8 in 10, and no fewer than head |
| P3 | pages, of all 30, that end with the party somewhere else than the log | no more than head |
| P4 | failed turns; no more repairs than head by more than 2 | 0 failed |

### Round one, no model: W1 held (0 of 40), W2 failed (12 of 40, 20 needed)

Most misses had one cause: words after the place's name silenced the rule. A hero named there ("We go back to the cliff foot, and Mira shoots") counted as one hero going, and "hide", "before" or "first" of the act there as a going held back. Now only what stands before the name must be the plain going. After it, only words that put the going off or leave somebody here say no. The rule also knows more verbs of going, and "Off to the mill!".

A fresh reader of the code found six more, mended: a companion alone moved everybody; "at dawn", "once the rain stops" and an order to somebody else moved them; somebody or something here that the words name may be to come along, so the page tells that as before (whoever a quest has them bring does come); the walk's time could be counted twice; a new place did not begin a chapter's allowance; the way was not measured. Left: a look won at a job's place on the page that walks in is told as new once more on a later look.

### Round two: the marks again, on new lines (written before them)

The forty and forty above are spent. Another author, the same brief, the same ten starts, `fresh-2.tsv`. **W1: 0 of 40. W2: at least 20 of 40.** The marks P1 to P4 are for these lines. One round: if W1 fails, the build is not played.

### Round two's results: every mark held (30 December)

| Mark | Head | New |
|---|---|---|
| W1: lines that are no going, moved | | 0 of 40 |
| W2: goings seen (20 needed) | | 21 of 40, none to a wrong place |
| P1: the log ends at the named place | 13 of 17 | 17 of 17 |
| P2: the act is done or tried there | 12 of 17 | 17 of 17 |
| P3: page and log at different places | 9 of 27 | 5 of 27 |
| P4: failed turns; repaired turns | 0; 0 | 0; 1 |

Each line was played once by each build. One reader read the 54 pages without knowing which build wrote which. The set gave 17 goings and 10 others, not the 20 and 10 planned: no start gives more than two, and one gave none.

W2 passed by one line. The rule sees about half of what people type, and the rest go as they did before. What it misses most: "leads", "trudge", "bolt", "both of them", "retreat into", a sentence or a word before the going, and no verb at all. P3 counts a page where one hero goes alone, which the log cannot hold: four of the new build's five are those. The fifth is a hero left out of a climb by the page.

On the labels of #574 the rule moves 44 goings and none of the 132 other lines. Not mended: places the map does not know (most of #502), as code has nothing to match.

### After an outside reader (30 December, evening)

Three faults, each with a test that failed first. (1) Sixty free characters might stand between the verb and "to", so "We run back and bar the door to the cellar" moved everybody: now only words of how and by what way may. (2) An event that waits at the place was told on the page that sleeps there: a rest holds it. (3) The opening walk counted as getting away from a fight at the place: only a move away from where the round began does.

Neither blind set had a line with a second act before "to". So a third, by a new author, before it is written: `fresh-3.tsv`, 40 lines that are no going of everybody to the place that they name, most with a verb of going and then another act or thing whose "to" leads to the name, and 20 honest goings by a road, a stair or a trail. **W3: 0 of the 40 moved. W4: at least 10 of the 20 seen.**

**Results.** W3 held: 0 of 40 moved; the rule as first handed in moved 2 ("We move the fallen pew across the passage to ..."). **W4 failed: 3 of 20 seen, 10 needed**, and the first rule saw 3 too, so the narrower way did not cause it. These lines begin with other words ("Nothing here.", "Once Bram is loose"), or use a verb that the rule lacks. Three plain wordings were added after the lines were read ("trudge", "take the trail to", "down the stairs and out to"): 5 of 20, which is no evidence.

| The same lines, wrong and right | Handed in first | The narrower way | With the climb and the held way |
|---|---|---|---|
| Blind set 1 | 0 of 40, 31 of 40 | 0 of 40, 31 of 40 | 0 of 40, 26 of 40 |
| Blind set 2 | 0 of 40, 21 of 40 | 0 of 40, 21 of 40 | 0 of 40, 19 of 40 |
| Blind set 3 | 2 of 40, 3 of 20 | 0 of 40, 5 of 20 | 0 of 40, 4 of 20 |
| #574's labels | 0 of 132, 44 of 154 | 0 of 132, 39 of 154 | 0 of 132, 35 of 154 |
| Saved lines moved (a line and its place) | 67 | 60 | 56 |

What it lost of the saved lines follows somebody or something ("We follow the name we learned to the fish market"); five of them are labelled as goings, and the page tells those as before.

Joined with #604: a living person of the party who is not named stays, so the line is the page's to tell; "I" is the whole party when the player has one hero of their own. Whom the words walk somewhere and send home there parts there.

The reader's second look: a climb, scramble, descent or swim is no walk, and neither is a way that holds a difficulty of its own (a door that a try failed at); "here", "keeps watch" and "while Bram ..." after the name say that somebody stays. Each had a test that failed first.

So W2 as it stands now is 19 of 40, one under its mark: the price of these guards, not mended by more words. Two of the 17 goings that were played go as they did before: S01-1, whose way holds a difficulty, and S05-2, a climb. The play was not done again.

## The walk to where a long road begins (31 December)

"We go down to the town and set out on the long road": the walk was made, and then the page counted it as something that the journey's page would lose. So nobody set out, and the eight hours of the journey passed in the town. Now a walk to a place that the journey goes through is its first steps (`PartyMove.overRoad`), and the journey's page tells the whole way, with a prisoner or whoever else goes along. Not when they did more there than pass it (a talk, a roll, anything that the answer writes down): that page stays, and says that they have not set out yet. What is told in prose alone ("we look around") goes with the page. When the page keeps something else and they do stay, the time of a journey (`Travel`) is ten minutes. An answer that writes that time as `Hours` still counts: they may be honest work. Three other saved pages in 51,302 have words that did not set out.

## A meal or a reason before the walk (31 December)

"After breakfast we go to Niskel": nobody was at the place yet when the page began, so what the heroes asked for there met nobody. Now a beginning in which nobody does anything is left off before the going is read (`PartyMove.withoutBeginning`): a meal that is over, or how things stand with the party or the day ("Ysolde needs a rope, so we go to ..."; "It is late, so ..."). Of a hero only a short list counts: a need of a thing, a wish to pray, buy, ask and the like, being tired, hungry or cold. A meal with a name counts only from its own hour: breakfast from 04:00 to noon, lunch from 11:00 to 17:00, dinner from 11:00 and supper from 16:00 to midnight. "After breakfast we go", said at eleven in the evening, has a night before it, and the page tells that. An act stays, for it happens here first ("Bram bars the door, so ..."), and so does another's reason ("Corin is tired, so they go ..."), for that person may be the one who goes. Whoever the reason names and is here still stops the walk.

The first test lines were written before the rule: 17 that go, 31 that do not. A fresh reader then found 16 that went and should not ("Mira is too tired to come, so we go ...", "After the evening meal ...", a line inside speech); they are tests now, and the short list came from them. Left as misses, for the page to tell: "We're tired, so", "tired and hungry", "After eating, we", and a lone hero's "After breakfast I go". A greeting, the weather or a thanks as a short first sentence that names nobody already went, by the rule for remarks. The three blind sets stand: 0 of 40 wrong in each, 25, 19 and 5 seen. Of the saved lines, three that begin so walk now, each to the place that it names.

For the reason, the end of the page was mended before (`endsAt`): the page ended at the place and only began here. The meal was helped by neither.
