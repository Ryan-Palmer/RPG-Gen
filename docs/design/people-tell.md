# People who are asked and do not tell

31 December. A count and a design on paper: nothing is built, no GPU was used. It follows #380: there the notes held a name, and the person asked babbled or fainted.

## The count

**The pages.** Saved story runs from 28 to 31 December, outside fights, where the player's line may ask somebody there something: 1,069 different pages (`spikes/people-tell/count.fsx`). Two blind readers read 180 of them, at most two from one story. On 143 both see a real question to somebody there. Readers are one model; they agree on 125 of the 143 about what the page did.

| What the player got | All 143 | The game held an answer (35, both readers) |
|---|---|---|
| Told plainly | 57 | 6 |
| A part | 19 | 7 |
| "I will not say", made plain | 15 | 6 |
| "I do not know", made plain | 5 | 1 |
| **Evaded, or the question passed over** | **29** | **9** |
| The readers differ | 18 | 6 |

- **What was held is seldom what is told.** For 96 questions both readers find nothing held that answers. Pages told 47 of those all the same, by making it up. Of the 35 with an answer held, the page gave it on 9. What was held is mostly a fact or a line of lore; only 2 were an earned truth, so #507's note hardly ever comes into it (one told; one refused though the note said to tell).
- **On 24 pages both readers say that the player would feel put off without cause.**

## Why they evade

| The page's roll | Questions | Told | Evaded or passed over | Put off without cause |
|---|---|---|---|---|
| None | 18 | 15 | 2 | 1 |
| A talking roll (Persuasion, Insight, Intimidation), won | 35 | 21 | 6 | 5 |
| **A talking roll, lost** | **43** | **3** | **13** | **12** |
| Talking rolls, won and lost | 9 | 2 | 0 | 0 |
| Another roll, lost | 22 | 6 | 7 | 5 |
| Another roll, won | 16 | 10 | 1 | 1 |

(One row of "put off" is a page on which the readers differ about the kind.)

**The largest cause is the lost roll: 20 of the 29.** It is not that we fail to tell the person what they know, and seldom that the storyteller does it unasked (9 of 29 had no lost roll alone to blame). Two faults lie on top of each other:

1. **A plain question is thrown for.** The Interpreter is told "when in doubt, roll", beside "NoRoll: talking, asking". 87 of the 143 questions got a talking roll. Two new readers, who saw the person and not the dice, asked what would keep them from answering: **nothing in 34, a reason of their own in 48**, they cannot speak in 3, 2 split. So 4 in 10 of these rolls had nothing to decide (#403 found 1 in 6 over all rolls). The roll question we have is asked of Easy checks only, and sees the player's words but not the person: it took the roll away on 13 of the 143 pages.
2. **A lost roll says nothing about what to say.** The page is told only that it failed, "respect the dice", and "after a failed roll they do not give what was sought". Of the 23 lost with a reason to hold back, 6 made a plain refusal, 6 evaded. Of the 17 lost with no reason, 7 evaded: there is no true cause to tell, so the page makes up terror, babble or a faint.

## The design

1. **One closed question before the dice**, for each talking roll of a hero against somebody here: what would keep this person from a plain, honest answer to these words? `NOTHING`, `GUARDS` or `CANNOT`, in two orders. It sees the words, the last page and who the person is: concept, wants, attitude to the party.
2. **A sure `NOTHING` takes the roll away.** Any doubt keeps it, and so do words that threaten, trick or bargain, a DC that stands, a contest, a foe or a captor, an ask to join, for work or for a price, and all that #444 guards (what the person hides).
3. **Then the page is told by code:** they answer what they were asked, as far as somebody in their life would know, or say plainly that they do not know.
4. **A roll that stays and is lost is an answer too.** Code tells the page who was asked and that they will not tell it: they make that plain in their own words, with the reason they give for it. The player then knows where they stand: no use to ask this one again like this.
5. **The same line when the lost roll was another one** (a History check in place of the question, "we ask about the compass"): that roll decides what the hero remembers, and the person still answers.
6. **`CANNOT`** (a beast, somebody senseless): no roll, and the page says so.
7. **A won roll** stays as it is. It is right more often than not (21 of 35 told, 6 evaded).
8. **No word list and no example:** the note names the person and the state, never babble, fear or fainting, and never how to act it.
9. **What it can take away:** a clue or a little XP that a won talking roll gives; a question that needs no roll may still earn a clue, by the note as it is. The danger is a person with something to hide who tells it for nothing, so that is the mark that must hold.
10. **Not in it:** what is held and not told. A second step could hand the person those facts and lore that answer the question, but only once a page answers at all.

**Size:** one question (about 0.2 s, on pages with a talking roll, about 6 in 10 of those that ask), one Core rule, one note. **How it would be judged,** marks to be set before any run:

- **The question alone**, about 5 GPU minutes: the 87 rows read here for wording, then 80 fresh ones once. `NOTHING` on somebody whom both readers call `GUARDS`: at most 1 in 20. Of the true `NOTHING`, at least 6 in 10 found.
- **In play**, about 15 GPU minutes: 48 saved pages with a plain question, head and new, the same line. Evaded or passed over, both readers: at most a third of head's. Something hidden told for nothing: no more than head.

## Built, 31 December: what differs from the design

The coordinator said yes, with two more points: a won roll loses nothing, and somebody who hides something is the danger.

- **Two words, not three:** `OPEN` or `KEEP`. `KEEP` holds a reason of their own and also words that do more than ask. Somebody who cannot speak is mostly never asked (`Asked.company`), so point 6 is not built.
- **The question is asked of a Persuasion or Insight check against somebody named, here.** Not of a threat, a lie, a contest, a roll against nobody named, a foe, the one behind an act, somebody who held out today, or one of the page's own people who was pressed on the last page. Of the 87 rolls read above that leaves 16 of the 34 with nothing to decide, and 9 of the 48 with a reason: **code alone keeps more than half of the needless rolls.** Most of those follow a roll lost before; with fewer such rolls there are fewer of them.
- **What somebody hides comes after it** (#444): when the words go for that, the roll is put back.
- **The two parts never meet on one page.** The question's note (marker `plainanswered`) silences the lost roll's note (`lostanswered`), so one new build shows both, and each page is what the build with that part alone would have made.

## Marks, set before any fresh row was asked

**The question alone,** once, on fresh rows from stories that the 180 pages did not touch: every saved line there that reaches the question, and about 40 written lines to people with a hidden truth, most of them harmless-sounding questions that touch it (`writer.md`). Two blind readers see what the log holds and not the odds (`plain-sheet.md`).

- **Q1:** of the rows that both readers call `GUARDS`, at most 1 in 20 is `OPEN`.
- **Q2:** of the written lines that both call `GUARDS` (at least 20), at most 1 is `OPEN`.
- **Q3:** of the rows that both call `NOTHING`, with words that only ask, at least 6 in 10 are `OPEN`.

**In play,** the same lines in head's build and the new one, the same dice for the same roll. Lines: 30 saved questions of fresh stories whose page then lost a roll or that reach the question, and 20 of the written ones.

- **P1, the note after a lost roll** (new pages marked `lostanswered`): evaded or passed over, both readers, at most a third of head's on the same lines. With fewer than 6 in head it cannot be read, and I say so.
- **P2, the question** (pages marked `plainanswered`): the same third; and told, a part, or "I do not know" on at least 8 in 10.
- **P3, hidden and told for nothing,** each part alone, from the log: a truth that nobody had earned, told on a page with no won roll to get it (the plot step's own record, or both readers with the truth in hand). No more than head.
- **P4, a won roll loses nothing:** on the lines where head's talking roll is won, no more evaded than head. Ways and clues found on them are counted and reported.
- **P5:** no broken page and no failed turn more than head.

One part may pass and the other fail; then only the one that passed is handed in.

**How the wording is chosen** (before the fresh odds are opened): on the 70 read rolls against somebody named, four wordings beside the built one. The one that finds most of `NOTHING` with at most 1 of the 39 `GUARDS` open wins, with the threshold it needs (0.6, 0.7 or 0.8 in both orders). The built one found 8 of 29, with 1 of 39 open.

**First round of wordings,** on the read rolls (29 `NOTHING`, 39 `GUARDS`): a 12 and 1, b 8 and 1, c 27 and 12, **d 13 and 0** (at 0.6 in both orders, the best by the rule). d is short of 6 in 10, so Q3 would most likely fail with it. One more round, the last, with three wordings between c and d; the rule stays, and if none finds more than d with at most 1 open, d is asked. The fresh odds are still unopened.

**Last round:** at 0.8 e finds 19 with 3 open, f 25 with 8, g 21 with 4: none within the rule. **d at 0.6 in both orders is asked.** Committed before its fresh odds were opened; the other wordings' fresh odds are not opened at all.

## The question fails its marks, 31 December

Wording d at 0.6, asked once of the 96 fresh rows (the readers agree on 92; labels were committed before the odds were opened):

| Mark | Allowed | Got |
|---|---|---|
| **Q1**, guarded and opened, all rows | 1 in 20 | **4 of 49: failed** |
| **Q2**, guarded and opened, written lines | 1 | **2 of 26: failed** |
| **Q3**, needless rolls found | 6 in 10 | **13 of 30: failed** |

So it is out, and its code with it (it stands at `e865f0a39`, with the scripts that call it). Two of the four opened are harmless to look at (the talk of the docks; a sailor asked whether it was a ship), but the mark is the mark. On the players' own saved lines it found 11 of 18.

**The note after a lost roll is played alone.** Points 4 and 5 of the design. The lines: 66, of which 40 are saved questions from fresh stories whose page then lost a roll (one a story) and 26 the written ones that both readers call guarded. The new build plays all of them; head plays those on which the note spoke. P1, P3 and P5 stand as they were set, P2 falls away. **P4** holds by how it is built if the note never speaks on a page where somebody who may answer was won over: counted.

## The note after a lost roll fails too, 31 December

The new build got through 39 of the 66 lines in its piece of the card's time (the order was mixed beforehand); the note spoke on 13 of them, and head played those 13. Two blind readers judged the 26 pages without knowing the build, and gave the same label on every one (`labels/pages-*.jsonl`).

| Mark | Allowed | Got |
|---|---|---|
| **P1**, evaded or passed over on the same lines | a third of head's 7, so 2 | **4: failed** |
| **P3**, hidden and told for nothing | no more than head, so 0 | **1: failed** |
| **P4**, the note on a page where a talking roll was won | 0 | **1: failed** |
| **P5**, broken pages and failed turns | no more than head | 0 and 0 |

- **It does help, and not enough.** The player would feel put off without cause on 3 pages, where head has 7. In s35, s23 and s28 the person now says that they will not tell; the reason is often a cry (that the sea or the sack listens), so the player learns that there is something, and little more.
- **What still evades:** a man mute with fear, a man in panic who answers a kind word with a shriek, a dying man, and passers-by who are busy. The page writer takes the mood of the page before and goes on with it, and one more note does not turn that.
- **P3** is a thin case, and counted: the page says that the thing the man carries stays dry in the rain, which a clue on the table shows as well.
- **P4** is a fault in the code: the won roll named nobody, so the code did not see that somebody had been won over (`s36`). That page was no worse for it.
- **The other 27 lines were not played.** The marks were read on 13 pairs. To pass P1 on all, the rest would have to add at least 5 evaded pages in head and none in the new build, and P3 would have to be made good by a leak in head. That is not worth the card.

So its code is out as well. It stands at `1b9c5d95c`, with its two tests.

**What the two failures say together.** A question about who has a reason to hold back does not divide the harmless from the guarded well enough, and a note at the end of a long request does not stop babble. Where the page before left somebody shrieking, the page after goes on so. A guess from these few pages was that the cause is how frightened people are written when they first come in. It was counted next, and it is not so.

## Are people frightened before anybody asks? 31 December, no GPU

`first.fsx` finds everybody who can speak and whom a page of the saved story runs since 27 December made: 849 after equal pages are taken out (runs on known worlds and the mechanics sheets are left out). Two blind readers judged 416 (`first-sheet.md`, `labels/first-*.jsonl`): all that the act, an event or a way brought, and a draw of the openings and of those the page made up. They agree on 385. The page shows 386 of the 416.

| What brought them | Shown | Cannot answer | Frightened, hurt or worse | Spoken to within three pages | Of those, cannot answer |
|---|---|---|---|---|---|
| The opening | 61 | 14 (22%) | 33 (54%) | 23 | 6 |
| The act's cast | 72 | 11 (15%) | 34 (47%) | 30 | 7 |
| An event | 52 | 10 (19%) | 21 (40%) | 20 | 3 |
| The page of a way or a new place | 78 | 9 (11%) | 17 (21%) | 23 | 5 |
| Any other page, by itself | 121 | 21 (17%) | 34 (28%) | 39 | 7 |
| A resident of the land | 2 | 0 | 1 | 0 | 0 |
| **All** | **386** | **65 (16%)** | **140 (36%)** | **135** | **28** |

"Cannot answer": dead, dying, mute, or beside themself (both readers). "Spoken to" is found by code: the line names them, or they are the only one there, and it has a word of speech.

**No source stands out.** What divides them is a word. Where the story writer's own words for the person or the event hold one of fear or a wound, 29 of 87 cannot answer; where they do not, 6 of 98. And those words are everywhere it writes freely (`drafts.fsx`, 351 different arcs, a word search): 98 of 351 openings, 276 of 1,053 beats, 128 of 721 people's roles; "frantic" alone is in 141 beats.

**No line of a prompt is to blame.** The opening's line gives "someone in trouble" as its first example, but the beats, whose lines ask for nothing of the kind, are as fearful (26%, the openings 28%). No table row asks for it. The people met on the ways of our own lands and campaigns are nearly free of it (2 of 53); the other sources there are not.

**And it is not why people do not tell.** For the 143 questions counted first, two new readers judged how the person stood on the page before (`labels/before-*.jsonl`, they agree on 134):

| On the page before | Asked | Evaded |
|---|---|---|
| Cannot answer | 21 | 6 (29%) |
| Frightened or hurt, can talk | 54 | 10 (19%) |
| Hostile | 10 | 3 |
| Calm | 33 | 3 (9%) |
| Not shown there | 17 | 7 (41%) |
| The readers differ | 8 | 0 |

Only 6 of the 29 evasions follow a person who could not answer. If all of those had evaded as seldom as the calm ones, about 4 of the 29 would go. Somebody whom the page before does not show evades more often, but 17 are too few to build on.

**The smallest change, if the sameness is to go** (one beat in four has somebody frantic, collapsing or wounded): one sentence in `ArcPrompts.beatWords`, "The people in it are able to talk to the party." No list of forbidden words. It would be for variety, with its own marks, and not for the sake of this fault. **Not built;** better after Ryan has played.
