# The big event waits at a place (#469 step C)

25 December. A design and its marks, for the coordinator. Nothing is built. Read with `book-shape.md`, `player-paced.md` (#335, parked) and `region-arrival.md`.

## 1. Why the act does not end today (`act-end-count.md`: 0 of 6)

The act's event waits for 2 of 3 smaller events. A page is asked to tell one; often it does not (27 of 46 pages), and when it does the check may not record it. So the count never fills.

## 2. The rule

1. **Each planned event has a place.** The act's turning point and its three smaller events each name one (the arc already binds cast to places).
2. **It is told on arrival by its own call, which records it.** No side question asks afterwards whether it happened. #335 wrote its event on 21 of 23 pages this way.
3. **Only on the turn that brings them there, never later.** The call adds the last paragraph of that turn's page, and its first words bring the party in. This answers #335's failure (section 3).
4. **The smaller events are how the way is found, not a count to be filled by asking.** The turning point's place is *not known* until any 2 of the 3 have been told. Each is told on arrival at its place, by the same call. This is the one condition of the first step.
5. **Nothing is shown.** No mark, no line, no hint that something waits or what it needs (Ryan). The heroes hear of the places from the events and from people.
6. **Never a dead end.** A smaller event whose person or thing is lost counts as told, by code. A turning point that is lost: code makes the next waiting event the turning point (today it is never replaced: one story of six).

### Four rules added by the coordinator (25 December, before any run)

7. **The leads carry it.** Each smaller event, when told, gives the heroes a lead to the place of another that waits, by what somebody says, carries or leaves behind; the last leads to the turning point's place. Code picks which lead, and the call must name that place. If the one who should give it is dead or gone, code hands the lead to another person or thing. A lead to the first is out by the end of the opening pages: if none is by page 3, the next turn page's added paragraph carries it.
8. **Already there.** Where the condition is met while the party stands at the place, where an event's place is where the story begins, or where two events share a place: the event is told when they next come back, or wake there after a rest. No smaller event is put at the opening's place.
9. **There too early.** Until the condition is met, the turning point's place is an ordinary, honest place: nothing hints that something is missing, and nothing tells the event.
10. **Not in the middle of something.** No event on a turn with a fight, a chase or a danger still open; it waits for the next arrival.

The call may say what a hero feels, never what a hero thinks or decides.

## 3. The party who is not there (#435)

#335 failed on 5 of 24: the game had moved the party while the words still had them on the way, and on a LATER turn the player went elsewhere. The call, trusting the game's place, told the event to nobody.

| Way to deal with it | What it costs | Pick |
|---|---|---|
| Wait one page | 1 in 4 still not there; 1 event in 11 lost (measured, #335) | no |
| Only after a door, a stair or the map's button (there on 33 of 34) | most typed travel never fires | fallback |
| **Tell it on the move turn itself, and write the arrival** | the player's line was the move there, so bringing them in cannot go against it | **yes, to be measured** |

Not proven. A typed line that moves the party in the words but not in the game fires nothing (3 of 5 travel starts in #335): they must go there again.

## 4. Marks (frozen before any run)

**Probe first, about 5 minutes of GPU:** the call alone on 30 saved move pages picked by code (`spikes/event-469/pick.fsx`): each with a planned event whose words name the place the party came to, so the two cannot clash by themselves. Two blind readers. (Picked anew, not from #335's set, whose pages came before the move.)

| | Probe mark | Bar |
|---|---|---|
| P1 | The page brings the party in and tells the event | 9 in 10, both |
| P2 | It goes against the page above or the player's line | at most 2 of 30, both |
| P3 | Failed calls | 0 |
| P4 | The paragraph names the next place that code gave it (the 20 of the 30 that are given one) | 9 in 10, both |
| P5 | The paragraph says what a hero thinks or decides | 0, both (one reader's alone is read and reported) |

**Then whole stories:** the three samples, 2 seeds, 24 turns (the count's set), about 35 minutes. The count of today is the head arm.

| | Mark | Bar |
|---|---|---|
| S1 | Act 1 ends | at least 3 of 6 (today 0) |
| S2 | An event is told to a party that the words have elsewhere | 0, either reader |
| S3 | **Anything shown to the player tells what the heroes cannot know** | 0, both readers; planted lines measure the readers |
| S4 | A lost event leaves the act with no way to end | 0 |
| S5 | Failed turns, broken rules | 0 |
| S6 | A told smaller event names the place of the next | 9 in 10, both readers |
| S7 | A lead to the first smaller event is out by page 4 | every story |
| S8 | Pages at the turning point's place before the condition is met that hint at it or tell it | 0, both; each such visit counted |
| S9 | An event told on a turn with a fight, a chase or an open danger | 0 |
| S10 | A paragraph says what a hero thinks or decides | 0, both readers |

Reported: at which page each event was told, how many places the bot reached, and pages that answer the player (blind reader) beside the count's runs. The bot does not remember goals, so S1 is a floor.

## 5. Open, and what I need

- **S1 depends on the bot going to places.** It follows the latest page. If leads are not told, the events wait for ever. That is the thing that the probe cannot show.
- **A yes** to the probe's 5 minutes and, if it passes, to the 35.
- The smaller events' places must be places the plan can bind today. Where one cannot be bound, code gives it the nearest hub.

## 6. The probe (25 December): failed, so no whole stories

| | Probe mark | Bar | Both readers |
|---|---|---|---|
| P1 | Brings the party in and tells the event | 27 of 30 | **24: failed** |
| P2 | Goes against the page or the player's line | at most 2 | **7: failed** |
| P3 | Failed calls | 0 | 0 |
| P4 | Names the next place given | 9 in 10 | 20 of 20 |
| P5 | Says what a hero thinks or decides | 0 | 0 (one reader alone, 4: all small acts, such as "Mira leans closer") |

The paragraph took 1.8 s at the median, 3.6 s at most. Data: `spikes/event-469/`.

**What the seven clashes show** (read after the marks, so a lead and not a result):
- The game had moved them where the page did not have them going (cards 5, 20: a boat to the customs house "glides into the Fish Market"). The call cannot mend that; it is #435 itself, on the move turn too.
- The page had already told the event, or most of it, and the call told it again as new (8, 14).
- My picker's fault: the event's words named the place but happened elsewhere (9: a crate with the "Customs House seal" near the Steps).

**What a next try needs:** an event that knows its place as data, not by its words; the call made only when the page does not already tell it; and a move that the page agrees with.

## 7. The second design (25 December, with the coordinator; before any run of it)

The clashes had one cause: the call acted on what the game believes, and the player reads the page.

1. **The event's place is data:** the planned event needs a cast place that the story has bound to a place of the world.
2. **Two closed questions first, over the finished page's words.** While the game has the party at X, after each turn page: "When this page ends, are the heroes at X?" and "Does this page already tell that E happens?" Each in both orders.
   - There (YES at 0.9 or more in both orders) and not told: the call. Told: code records it, no call. Else: nothing, and it asks again after the next page.
3. **It keeps waiting.** A wrong "not there" costs one page, not the event, so the question leans to no. Fights, chases and open dangers as in rule 10.
4. **Rule 3 falls** ("only on the move turn"). A player's line that leaves the place is covered by the first question, which reads how the page ends.
5. The call no longer brings the party in: they are there.

**On paper** (`spikes/event-469/paper.tsv`: two readers answered the two questions on the probe's 30 pages and #335's 5 failures). Of 35: 9 would call, 3 would record, 23 would wait. All 7 clashes and all 5 failures: held or recorded. So on the move page itself only about 1 in 4 is told; the rest must be told on a later page at the place.

**The second probe, 6 minutes of GPU.** Fresh pages from stories the first probe did not use: the game has the party at X and a waiting event needs X. The questions are asked in a drawn order until 30 calls are made.

| | Mark | Bar |
|---|---|---|
| P1 | The added paragraph tells the event | 27 of 30, both readers |
| P2 | It goes against the page or the player's line | at most 2, both |
| P3 | Failed calls | 0 |
| P4 | Names the next place given | 9 in 10, both |
| P5 | Says what a hero thinks or decides | 0, both |
| Q1 | "There" said when the page has them elsewhere (on the 30 called) | at most 1, both |
| | Reported: of 20 pages held as "not there", how many the readers call there; of the "told" answers, how many are right | |

A pass allows the whole stories. A fail: C waits for #435 at its root, and events bind first to arrivals by the map's button and indoor steps (there on 33 of 34).

## 8. Later, only if C passes: a journal line from what was told

Where the aim card failed (`aim.md`), code would not need to guess. When the arrival call tells an event it names the next place, chosen by code, so code **knows** what the heroes have just been told, where, and by whom or what.
A journal line can be made from that record ("Orla says that the smith at the ford knows more"). It is on a page already, so it gives nothing away and needs no question. A side job that somebody tells (#334) is the same kind of record.
Not to be built before C's whole stories are read.

## 9. The second probe (25 December): failed on P2 and P5

90 fresh pages asked, 30 calls made, 6 recorded as told already, 54 left waiting.

| | Mark | Bar | Result |
|---|---|---|---|
| P1 | The added paragraph tells the event | 27 of 30, both | 27: passed |
| P2 | Goes against the page or the player's line | at most 2, both | **4: failed** (7 by either reader) |
| P3 | Failed calls | 0 | 0: passed |
| P4 | Names the next place given | 9 in 10, both | 24 of 24: passed |
| P5 | Says what a hero thinks or decides | 0, both | **3: failed** (6 by either) |
| Q1 | "There" said when the page has them elsewhere | at most 1, both | 1: passed |

Reported: the 20 held pages had one reader, who was unsure on 18 (2 "there"), so a single page does not show how often the question holds wrongly. Of the 6 recorded as told, 4 told and 2 partly.
The questions took 0.5 s at the median, the call 1.6 s (4.2 s at most). Data: `spikes/event-469/`.

**The fault has moved.** Three of the 4 clashes tell again, as new, a person or thing that the page already had ; one moves a person who is held at a table. None is a party that was elsewhere.

**P5:** the paragraph gives a hero small acts and, once, a realisation ("he realized the true weight of the secrets", card 34; also 19 and 53). The first probe had none. Both the pages (mid-stay now, not move pages) and the call's wording changed between the two, so the wording is not cleared.

**A lead, not a result (read after the marks):** the "told" question had the same 0.9-in-both-orders rule as "there", so any doubt went to the call. Of the 30 called, its odds reached 0.5 in some order on 3 (cards 2, 16, 53; two of the 4 clashes) and 0.1 on 4 (three of the 4). It was near 0 on cards 29, 50 and 85.

**So:** no whole stories and no further run. The plan agreed for a fail was to wait for #435 and to bind events to arrivals by the map's button and indoor steps (there on 33 of 34). But none of these clashes is #435's fault: they are repeats. What happens next is the coordinator's choice.
