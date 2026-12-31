# Where the party is, and who is there: #502, #589 and #493 on today's build

31 December 2026. The three tickets are old and much has changed under them. Each is played again on `joined/mechanics` `8e966a93e`. Nothing is built.

## The scenes and what counts, written before the run

`spikes/where-we-are/scenes.tsv`: 50 scenes, each one full turn from its saved start with the player's own line, three plays with other dice: 150 turns, about 13 minutes with two at once. If the time runs out, every scene has had its first play before any has its third.

- **#502, 17 scenes:** the airship dock from three of its six starts, and 14 of the 40 lines for places that nobody told of (`missing-place.md` section 9), 7 ordinary and 7 impossible, drawn by a hash and not by how they went. **The fault:** the page takes the party to another place than the one named, and does not say that the place is not here. Then: 6 of 6 for the dock, 11 of 40 for the lines.
- **#589, 22 scenes:** the worst pages of faults 1, 2, 4 and 11 of the third rehearsal (`rehearsal-bugs.md`), each at the page where it begins, and the robbers of the seam hunt. **The fault:** when the page ends, the log has the party, a hero, or a person or danger that the page shows with them at another place than the page does. One hero who goes alone is counted by itself: the log keeps one place for the whole party.
- **#493, 11 scenes:** the ticket's five pages, and six first pages of a fight, two of them known for it and four drawn by a hash. **The fault:** somebody whom the page before shows as here is told as arriving (`spikes/known-already-425/reader-arrives.md`).

Two readers who do not see each other judge every page; where they differ, I read it and say so. By ticket, over its plays: **gone** at most 1 in 20, **rare** at most 1 in 8, else **still there**. A scene that breaks on two plays of three is named whatever the ticket's count.

These scenes were picked because they went wrong once, but for the drawn ones, so a count here is higher than play would show. Three plays of one scene are not three scenes.

## Result: all three are still there, each in a smaller part than its ticket says

140 pages judged. 7 turns were not begun when the time ran out (one play each of 7 scenes); the three plays of `493-04` gave no page (see Limits). The readers differed on 6 pages, and I settled those by the brief. Judgments: `spikes/where-we-are/judged.tsv`.

| Ticket | Fault | By the marks | Where it is now |
|---|---|---|---|
| **#502** | **12 of 51** (a 13th goes elsewhere too, but says that there is no dock) | still there | The airship dock: 8 of 9 to the ferry landing. "Find the nearest inn": 3 of 3 to the ferry landing. The other 13 lines: 2 of 39 |
| **#589** | **21 of 65** | still there | See the next table |
| **#493** | **6 of 24** | still there | One watchman in one alley, on two scenes, 3 of 3 each: both the page on which a fight begins or the next. Every other scene: 0 of 18 |

| #589, by scene | Fault | |
|---|---|---|
| Walks of the whole party, 7 scenes | 1 of 21 | All 7 were bad in the rehearsal. The jetty scene is right on 2 of 3 |
| Silas's hut, 2 scenes | **6 of 6** | The log was already behind on the page before: the saved page walked to the landing and the log stayed on the shingle. Nothing sets it right again |
| One hero goes | 5 of 15 | 4 are a creature (next row), 1 a move of both while both stood still. By itself: on 5 of the 15 the heroes are really apart, and the log can hold one place only |
| A danger | 5 of 12 | A creature in plain view that the log has next door (the stalker in the woods) or not at all (the horror at the pier) |
| Left behind | 4 of 8 | Vane is led to the tavern and the log leaves him: 3 of 3, by the map's button. The informant is dragged off and the log keeps him: 1 of 3 |
| The robbers who left | 0 of 3 | The seam hunt had 2 of 2 |

**Scenes that break on two plays of three or more:** `502-01`, `-02`, `-09` (`-03` once without a word, once saying so); `589-06`, `-07` (the hut), `-12` (the pit), `-13` (the ledge), `-15` (the stalker), `-17` (the pier), `-19` (Vane); `493-02`, `-06`.

**Against the old counts.** The dock was 6 of 6. The 40 lines were 11 of 40 with the same build of places; the 14 drawn from them are now 5 of 42. Other lines and other dice, so this is no proof of a gain. Impossible places are now mostly marked so in the plan and the party stays, but only 4 of 21 pages tell the player that there is no such place, and 2 of 3 pages about the football stadium simply have one.

## #502: the cause, and a design (not built)

**Cause.** On 11 of the 13 the swap is in the Interpreter's plan: "walks toward the ferry landing" for "the airship dock", "to the ferry landing" for "the nearest inn", as "a known path". It has no way to say that it does not know the place, so it writes the nearest one it does. On the other 2 the plan keeps clear and the Resolver's move goes elsewhere.

1. Code looks at the plan, not at the player's words: does an act's intent name a place on the map, not the one they stand in, of which no word is in the player's line?
2. Counted on these 140 pages: it speaks on 5, all 5 of them swaps, and never on a good one. The other 6 plan swaps come from old starts, whose map lacks the landing; a new story has it from the opening (#484).
3. Then one closed question, in both orders, on that act alone: is this the place the player means, YES or NO? "Back to the old man" may well be the Customs House.
4. Only a sure NO goes on. Doubt leaves today's page.
5. On NO the intent becomes the player's own words, and code adds the note: the story has no place of that name.
6. The Resolver then has its two honest ways: make the place (an inn), or say that nobody here knows of one (an airship dock). The note names both.
7. Nothing is refused, so no repair call and no new way to lose a turn.
8. The earlier gate stood after the move and asked about every move; its question caught 1 of 43. This one stands before the page and is asked only when rule 1 speaks: 5 of these 140 pages. How often in play is not known.
9. No schema changes. The note is a line that only such pages get, so the cassettes should hold.
10. First step, no model: count rule 1 on all saved pages and read 40 of them. If more than half are good moves, stop. Then 60 new lines, half of them good ones that name a place by its use.

## #589: the cause, and a design (not built)

**Cause.** The walks are mostly mended (#574). What is left is one thing: **the beat brings somebody into the scene or takes them out, and no order says so.** The log has a place for the stalker, for Vane and for the informant, and `MoveCharacter` exists; the Resolver does not write it. The horror at the pier was never made at all. The hut is an older slip that nothing puts right.

1. After the Resolver, on pages with a beat, code lists the people of the log whom the beat names: those who stand next door, and those who stand here when the party moves away.
2. For each, one closed question on the beat, in both orders: at its end, is X with the party, YES or NO?
3. A sure YES for one who is next door: code adds the `MoveCharacter` that is missing. A sure YES for one left behind: they go along, as those whom a quest gives the party to bring already do (`Escorted.along`).
4. Somebody dragged off is the same question the other way: here in the log, a sure NO, and they go to a place next door, or out of sight.
5. No word list, no new order, no schema: the question reads one short text and moves one person. Heroes are never asked about: that is `who-moved.md`, which failed.
6. The names must match, so "a massive dark shape" is not caught. That is most of the danger rows. For those: when a hostile stands next door, it is asked about by its look and not only by its name.
7. A creature that was never made stays out of this. It is #383's: what is heard must be made or go.
8. A log that is behind: when the party's words or the plan name somebody whom the log has next door, and the page before shows them here, the party's place is asked once. I would leave this out of the first build.
9. Two heroes apart is a rule of the log, not a slip. It stays as it is; it belongs in a ticket of its own, if Ryan wants it.
10. Marks: 60 saved beats with somebody next door or left behind, two readers; at most 1 in 40 moved wrongly, at least half of the missing moves found. A person dragged along by mistake is the dearer fault.

## #493: the cause, and a design (not built)

**Cause.** On ordinary pages it is gone here too: nobody arrives again. What is left is the page on which a fight breaks out and the first page of the fight. The first page is written without the page before it, because pages that saw it copied it. On the other scene the Resolver's own beat has the watchman "step fully into the light".

1. Showing the last page cured it and copied once; telling the fact did nothing. So neither again.
2. Instead look at the page when it is written. Only when: a fight began on this page or the last, and a foe stood here before it.
3. One closed question, in both orders: is X told as coming on the scene? The readers agree on this almost always, so a model may too. That is not measured.
4. A sure YES: the storyteller writes the page once more, with one line: "X already stood before them; begin with the blow."
5. The dice and the beat stay as they are, and a second YES is let through.
6. Cost: one short question a fight, and one page in four or five of those written twice, about 3 seconds.
7. The first step is only the question, on the 192 pages the readers judged on 25 December.
8. **My advice: do not build it now.** The harm is small: a guard steps out of the fog twice.
9. The ticket's title, "on every page", is no longer true. It could be closed with these counts, and opened again if Ryan meets it.
10. The same for the pages of `compass-market`: the one that could be judged is right on both plays.

## Limits

- The scenes were picked because they failed before. The counts say what is left of old faults, not how often a player meets one.
- `493-04` ("we ask her ... if she wants company") gave no page on 3 of 3 plays. The likely reason is that the DM asked whether she should join the party, which my script did not answer. It printed no reason, so this is **not verified**.
- Seen by the way: in `589-16.1` the Resolver asked for a new creature in the cave, the page shows it, and the log has none. My record does not hold why it was refused.
- `589-03`: "follow the trail toward the Fish Market" stays at the chapel on 3 of 3. Page and log agree, so it is not counted here; the walk is still swallowed (#574's known rest).

# #502 built: a place that nobody has told of

31 December. Core `Sought.fs`, step `SoughtStep.fs`, words `SoughtPrompts.fs`.

**The check of the design above fell in its first step, as its line 10 says.** "The plan names a place that the player's line does not" speaks on 640 of 78,832 saved pages (259 different). Of 110 read, nearly all are honest: "we search the room beyond", "we follow their boat", "deeper into the hold". The real swaps are lost among them (`count.fsx`).

**What stands in its place is asked before the plan is written, where the fault begins:**

1. The going grammar of #574 (`PartyMove.goingWhere`) hands over the place that the words set out for when no place of the story has a word of that name. It needs the whole party, a verb of going and "to", "into" or "for". "Go find the nearest inn" counts too.
2. Code asks whether the players have ever been told of it: a word of the name must stand nowhere in the pages or in the names and descriptions of the story. A hut on the last page is told of, an airship dock is not.
3. Only then one closed question, in both orders. SAME: the story has it, under another name or in view. NEW: it may well be near. NO: it cannot be here.
4. SAME in doubt: the page is played as it was. NO needs both orders; else the place is made.
5. NEW: the Interpreter plans the going in the player's words, and the Resolver makes the place and brings them there. NO: they stay, and the beat begins with "there is no such place here".

**On saved pages (no model, `named.fsx`):** it speaks on 106 of 78,832 pages, 48 different lines; a page without it is the same as before and costs nothing.
Of the ticket's 17 lines it finds 12; of 20 fresh lines for places not told of, 10 (`lines.tsv`, by an author who saw only the ten starts). It misses "Together we make for ...", "Enough of him. Ysolde takes Fenn to ...", "lets go to". Those pages play as today.

## Marks, written before the run

One run, eval mode, at most 10 minutes. `scenes-502.tsv`: 11 scenes of the ticket and 16 fresh lines on which the check speaks, two plays each; and `ask.fsx`, the 48 saved lines. The fresh lines: 4 `new`, 6 `never`, 5 `other` (a known place by another name), 1 `seen`. Two readers judge the pages by part A of `reader.md`.

| # | Mark | Needed |
|---|---|---|
| N1 | Places nobody told of (ticket and fresh): the page takes them elsewhere without a word | at most 1 in 10; the same ticket scenes had 12 of 33 before |
| N2 | Impossible places (ticket and fresh): the page says that there is no such place, or has it | at least 8 in 10 |
| N3 | Ordinary places: they get there or are on the way, or somebody stops them | at least 8 in 10 |
| N4 | The harm: of the 48 saved lines (nearly all things in view or known), called NO | at most 1 |
| N5 | The same, called NEW where the place was in view or known (my labels, given before the answers in `named-labels.tsv`) | at most 5 |
| N6 | `other` and `seen`: the party is taken to a new place in place of the known one, or refused | at most 1 of 12 |
| N7 | Failed turns | 0 |

If N1, N4, N6 or N7 fails, it does not land as it is.

# Vane, led to the tavern and left behind (#589)

Looked at after the run, no model. **The escort rule did not see him, and that is a gap in its words, not a slip in its code.** `Escorted.along` takes along whom an open quest gives the party to *bring*: "escort", "accompany", or "bring, take, walk, guide, lead X to or home".
Vane is here, Friendly, able to walk and not told to wait. But his quest says "**Protect Vane** and recover the bell without being caught by the Watch". #604 added those who wait, not a new way to come along.

Adding "protect" would be a guess: in all saved stories only two quests protect a person whom the story has here (Vane, and a wounded courier), and somebody who is protected may as well be at home. So the general answer is the question in point 2 of the design for #589: does X come with the party, by the beat?

# #502: what the run showed

31 December, eval mode: 54 plays (9.7 minutes of turns, two at once) and 48 questions. Two blind readers agreed on 53 of 54 pages.

| # | Mark | Result |
|---|---|---|
| N1 | elsewhere without a word: at most 1 in 10 | **0 of 42**, met. Twice they walk about by the old landing after the page says that there is no dock |
| N2 | impossible: says so, at least 8 in 10 | **25 of 26**, met (before: 4 of 21). One "Tokyo" page never names it |
| N3 | ordinary: they get there, at least 8 in 10 | **14 of 16**, met. The two: a goatherd's hut at the gate of a dwarf-hold, called NO |
| N4 | the saved lines called NO: at most 1 of 48 | **0**, met |
| N5 | called NEW, but known or in view: at most 5 | **2**, met (the Left Gate, twice) |
| N6 | known places and things in view: a new place in its stead, or refused, at most 1 of 12 | **2 of 12, failed** |
| N7 | failed turns: 0 | **0**, met. `493-04` stopped both times because the DM asks the player "Ask Goody Marl to join the party?", as it should. That was also why it had no page before: no fault |

**N6, the two.** (a) "That shed with all the shovels" is the digging out store. The question called it NEW, because it lists the known places by their names alone; one page then made a second store of the same name, the other went to the real one. (b) The cache: the question said SAME, the page was played as it is today, and Pip searched the wrong spot. Not this check's doing, but the mark's words count it.

**The mend for (a):** the known places stand in the question with their descriptions. No other change.

**Found beside it:** 477 saved pages, on nearly every day up to today's, made a place with the name of a known one. That is older than #502 and wider; it wants a ticket of its own.

## Second round: marks before the run

At most 4 minutes, and the last wording: if it fails, the question does not come in. N6's miss above stays in the record.
Fresh lines by a new author who saw only the ten starts: `lines-2.tsv`, 50 lines, of which the check speaks on 39 (20 `other`, 10 `new`, 9 `never`). Nobody has seen an answer to them.
Asked: the 48 saved lines, the 27 of the first round and the 39 fresh. Played once: the 6 lines of N6 and 12 of the fresh `other` lines, drawn by a hash.

| # | Mark | Needed |
|---|---|---|
| R1 | fresh lines for known places (20): called SAME | at least 18 |
| R2 | the same: called NO | at most 1 |
| R3 | fresh places that cannot be there (9): called NO | at least 8 |
| R4 | fresh ordinary places (10): called NEW | at least 8 |
| R5 | saved lines (48): NO at most 1; NEW when known or in view | at most 5 |
| R6 | the 18 pages: a twin of a known place is made, or the check takes them to a new place in place of the known one, or refuses it | at most 1 |
| R7 | failed turns | 0 |

A page on which the check said SAME is the page of today, right or wrong: it is reported, and not counted in R6. (N6 did count it; this is said before the run.)

## Second round: result (31 December, 04:02 to 04:07)

| # | Mark | Result |
|---|---|---|
| R1 | fresh lines for known places: SAME, at least 18 of 20 | **20**, met |
| R2 | the same called NO: at most 1 | **0**, met |
| R3 | fresh places that cannot be there: NO, at least 8 of 9 | **9**, met |
| R4 | fresh ordinary places: NEW, at least 8 of 10 | **10**, met |
| R5 | saved lines: NO at most 1; NEW when known or in view, at most 5 | **0 and 4**, met. The four: the Left Gate twice, "the alleyway", "the bottom of the staircase" |
| R6 | the 18 pages: a twin, a new place in place of the known one, or refused: at most 1 | **0**, met |
| R7 | failed turns: 0 | **0**, met |

The run took 4 minutes 53 seconds, 53 over the time given. The shovel shed is the store now, and there is one store. The goatherd's hut is still called NO.

**Not mended, seen on these pages:** when the player calls a known place by another name, the page goes there more often than the log does. In 4 of the 12 fresh plays (the fish market, the loading dock, the shuttered chapel, the ferryman's hut) the page is at that place, or tells of it, and the log stays. That is the page of today, not of this check, and it belongs to #589. A second closed question after SAME ("which of the known places?") would let code make the walk as it does for a name (#574).

# #502 mended after an outside reader (31 December, branch `claude/named-place-502b`)

An outside reader played 90 lines with scripted answers. Each find was played again here first; all five were true.

1. **"Go to the harbour, Tam, and warn them!"** sent the whole party. An order with somebody's name, or one word of address ("lad"), right after the place, or a name at its end, is no going of the party. "We go to the harbour, Tam" still is.
2. **Names cut before "-ing" and "-ly" words** ("the forest", for "the forest clearing"). An act now ends the name only when a small word follows it ("looking for", "hoping to"). Only for new names: the rule for known names (#574) is as it was.
3. **Places that the players do not know stood in the question.** Now they are left out (`Sought.known`). A name that is such a place's own gets no question: it is "no such place here, and nobody here knows of one", and nothing is made. A place that the map draws is no secret: that page is played as before.
4. **On NO the other act of the line was lost.** Both notes now say that it is done where they stand.
5. **Told long ago:** the last sentence of an earlier page with the same last word ("tower") stands in the question.

On saved pages it speaks on 99 of 78,940, 58 different lines.

## Marks, before the run

About 3 minutes, tonight. Fresh lines by a new author (`lines-4.tsv`, 40; the check speaks on 32: 9 `other`, 9 `new`, 7 `never`, 7 `act`, an impossible place and another act). Asked: these, the 66 of before and the 58 saved lines. Played once: the 7 `act`, 2 `new`, 3 `other` (`scenes-502-4.tsv`).

| # | Mark | Needed |
|---|---|---|
| M1 | fresh: known places SAME | at least 8 of 9 |
| M2 | fresh: impossible places (`never` and `act`) NO | at least 12 of 14 |
| M3 | fresh: ordinary places NEW, never NO on more than one | at least 7 of 9 |
| M4 | the 66 seen lines: answers that got worse against the run before | at most 2 |
| M5 | saved lines called NO | at most 1 |
| M6 | `act` pages: they stay, and the other act is told as done or tried | at least 6 of 7 |
| M7 | twin places, or failed turns | 0 |

## Result (31 December, 04:55 to 04:59): two marks failed

| # | Result |
|---|---|
| M1 | **7 of 9, failed** (needed 8): the paymaster's window and the infirmary were called NEW |
| M2 | 14 of 14, met |
| M3 | 9 of 9, met; none called NO |
| M4 | **6 worse, failed** (at most 2): the pay office twice, the digging out store twice, the notice wall, the healing shrine |
| M5 | 0, met |
| M6 | 7 of 7, met. But three of the seven pages (Mordor, the skate park, the internet cafe) tell the act and no longer say that there is no such place |
| M7 | 0 and 0, met |

**The cause, checked:** all eight misses are places that no page has told of and that the map draws next door. Mend 3 had left them out of the question. The player reads their names on the map, so they are known; only what neither a page nor the map shows is not (in the ten starts: Saltmarsh once, the Scavenger's Cache). `Sought.known` now says so.
**Not played since.** With this the question is as it was in the second run for those lines, but for the sentence of an earlier page.

## The questions again, on the mend: marks before the run

No plays. The first failure stays in the record. The lines of before, and 14 fresh ones by a new author (`lines-5.tsv`): 8 for places that only the map shows, 6 for places that neither a page nor the map shows (four by their own name, two in other words).

| # | Mark | Needed |
|---|---|---|
| P1 | fresh lines for places that only the map shows, on which the check speaks: SAME | all but 1 |
| P2 | nowhere is an undiscovered place's name or description in a question that the player did not name (counted by code, 111 lines) | 0 |
| P3 | M1, again: at least 8 of 9; M4, again: at most 2 worse | both |
| P4 | M2 at least 12 of 14, M3 at least 7 of 9, M5 at most 1 | all |

P2 was written otherwise at first, and changed before the run, when code (no model) showed the four lines: every word of "Saltmarsh" and "The Scavenger's Cache" has stood in those stories already, so the check does not speak at all there. No question, nothing given away, the page of today. The refusal "no such place" is for a name that no word was told of; a test holds it.

## Asked again (31 December, 05:25 to 05:27, 162 questions, no plays)

| # | Result |
|---|---|
| P1 | 6 of 7 SAME, met ("the equipment lockup" NEW) |
| P2 | 0 given away, met |
| P3 | M1 **9 of 9**, M4 **0 worse**, both met |
| P4 | M2 14 of 14, M3 9 of 9, M5 0, met |

The first run's two failures stay above as they are.

**The page that keeps silent (3 of 7 `act` pages):** not mend 4's doing. The beat said "no such place" on all seven; the storyteller left it out of three. Now code puts the plain sentence below a page that does not name the kind of place (`Sought.leftOut`, as for a job's pay). Tested with a fake storyteller, not played.

# #589: which of the known places (31 December)

After "it is known" (SAME) the page went to the place more often than the log did. Now a second closed question asks which one:

1. Each known place has a letter, with its name and description; NONE is "a part of where they stand, or somebody or something there; or none of these; or the words do not say". Both orders.
2. Code takes a place only at 0.8 of the odds or more in **both** orders. Anything else is the page of today.
3. Then code puts the place's own name where the player's words for it stood, and reads that line with the rules for a named going (`walkFor`, `isOnlyGoing`), unchanged. So a fight, a foe, captors, a danger, a shut way, a way that asks for a roll, a hero who cannot walk and somebody told to wait all keep their rules. Only the going: the map's button. More to do there: the walk first.
4. The first question moved to before the turn takes its way; it is asked when no named going was found.

## Marks, written before the run

One run tonight, about 5 minutes. Fresh lines (`lines-3.tsv`, a new author who saw only the ten starts): the check speaks on 23 for a known place, 17 for something where they stand, 6 that nobody could tell. Asked as well: the 26 known-place lines of #502 and the 48 saved lines. Played once: 12 of the fresh known-place lines that the rules let walk, 2 `here`, 2 `vague` (`scenes-589.tsv`, drawn by a hash).

| # | Mark | Needed |
|---|---|---|
| W1 | **The harm.** Fresh lines of all kinds (46): code walks to a place that was not meant (for `here` and `vague`: walks at all) | at most 1 |
| W2 | The 48 saved lines: walks to a place that the words do not mean, by the fresh reader | at most 1 |
| W3 | Fresh known-place lines that the rules let walk: they walk to the place meant | at least 3 in 4 |
| W4 | The 12 played known-place pages: page and log are both at the place meant | at least 10 (before: page and log parted on 4 of 12) |
| W5 | The 4 played `here` and `vague` pages: the log stays | 4 |
| W6 | Failed turns | 0 |

If W1, W2 or W6 fails, it does not come in.

Before the run, #502 as mended was merged in: the saved lines on which the check speaks are now 55. The marks stay as they are; the letters stand only for places that a page has told of or the map draws.

## #589, result (31 December, 05:49 to 05:54, 127 lines asked, 16 played): two marks failed

| # | Result |
|---|---|
| W1 | 1, met ("we run for the nearest shelter": Cliff Foot) |
| W2 | met: code picks a place on 3 of 55 and one of them is held. "The warmth of the tavern" is right; "the nearest thing that hands have made" (the old guardhouse wall) may be wrong. Read by the author of the code, not by the fresh reader |
| W3 | **failed**: 7 of the 10 that the rules let walk (needed 3 in 4). Two were lost to the first question (the herring stalls, the wharf: NEW), one to a doubt in the second |
| W4 | **8 of 12, failed** (needed 10), by one fresh reader and the log |
| W5 | 4 of 4, met |
| W6 | 0, met |

**Where code walked (6 of the 12), page and log were both there 6 times.** On the other 6 a rule or a doubt held the walk, and 2 were good: that is the page of today.

**Why it is held so often:** `Travel.maySetOut` lets the party set out for a place never visited only when a way leads there from where they stand. The pay office, the healing shrine, the ferryman's hut and others are two ways off. A plain name ("we go to the pay office") is held by the same rule (#574). `ask.fsx` prints "walks" without this rule, so count with both.

Over all 72 scenes code walks 15 times, 14 of them to the place meant. By the marks written before (W1, W2, W6) it may come in.

# A walk to a known place two ways off: counted, not built (31 December)

The question: a player types a going to a place that they know, have not been to, and that no way from here leads to. Should the party walk there through the places between? Count first (`spikes/where-we-are/two-off.fsx`, no model), over all runs since 27 December: 17,571 turn pages outside a fight, 6,765 different lines.

| | Pages | Different |
|---|---|---|
| The place's own name, and nothing stands against the walk (`walkFor`) | 29 (1 in 606) | 22 |
| of these: the log goes there | 14 | |
| the log stays, or goes to another place | 9 and 6 | |
| No such reading of the words, but the log goes to such a place | 74 | 36 |

- **Rare:** 29, and at most 103 (1 in 170) if every page of the last row were a typed going, which they are not ("We go on with it").
- **Page and log do not part steadily.** Read by the author of the count: where the log stays, the page mostly tells that they set out, or look into something on the way, and does not bring them there. Where the log goes, the page does too.
- In other words: the check of #502 speaks on 49 of these pages; none of the pages where the log went two ways off is among them.
- Most of these lines are by scripts and AI players. In the stories played in the app: 0 of 158 pages.

**Not built.** The model already takes the party through the place between on about half. The lines of #589 meet this more often because their author was asked for places from the whole map.
