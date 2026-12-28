# What holds a waiting event back, and what two cures would do (#288, 28 December)

No GPU. `spikes/act-end-288/holds.fsx` reads the 21 long stories of `act-unended.md`.

## The hold on each page

The 13 stories where act 1 did not end: the 135 pages that end at a place where an event waits.

| Pages | Stories | Most in a row | What held it |
|---|---|---|---|
| 41 | 13 | 1 | The page that arrives is never told one |
| 20 | 8 | 3 | The going-away question (the party stayed on all 20) |
| 15 | 1 | 11 | A stand-off |
| 12 | 6 | 3 | The model was not sure that the heroes are there |
| 12 | 2 | 4 | It waits for a person who is elsewhere |
| 10 | 1 | 10 | A fight |
| 8 | 7 | 1 | Another event was told on this page |
| 7 | 7 | 1 | The opening page is not asked about |
| 5 | 4 | 1 | The page before told an event |
| 3 | 2 | 1 | A truth earned the page before |
| 2 | 2 | 1 | Only the turning point waits, and it is not open |

No page was held by a rest, by an ask to join, or by a side job. Another 11 pages began beside a due event and ended
elsewhere: 9 by a map press, 2 by typed words.

**The six stories where the turning point was open and the party stood there** (21 pages): the arriving page 8, not sure
4, another event told on the page 4, the page before told one 3, the going-away question 2. The longest run at the place
is Compass 2's four pages (7 to 10): arrive, then not sure three times.

## The cures, by replay

- **(a)** A map press to a near place tells the event that waits there, on that page. Fights, stand-offs and absent
  people still hold it.
- **(b)** Once the party is at the place, one event is held for at most one page (or two). Only a fight, a hero down or
  a party that sets out (a press, a flight) holds it longer. Any other hold gives way. Leaving starts the count again,
  so a party that walks past still finds it waiting.
- **Strict (b)** also keeps the stand-off and the absent person.
- **(c)** Both.

A **healthy page** is a page of one of the 8 stories where act 1 ended without any cure. A count stops where act 1 ends.
"New" is an event the story never told; "sooner" is one it told later anyway. A replay keeps the saved path, so every
"ends" is a ceiling.

| Cure | Ends, of 13 | Told in the 13 (new + sooner) | Healthy pages (new + sooner) | Pages the limit forced | Of those, the question said "they leave" |
|---|---|---|---|---|---|
| (a) | 2 | 9 + 21 | 4 + 21 | 0 | |
| (b) one page | 3 | 6 + 5 | 2 + 7 | 20 | 3 |
| (b) two pages | 1 | 3 + 2 | 1 + 3 | 9 | 4 |
| (b) strict, one page | 2 | 4 + 4 | 2 + 5 | 15 | 3 |
| **(c) one page** | **6** | 15 + 22 | 4 + 26 | 14 | 0 |
| (c) two pages | 3 | 10 + 22 | 4 + 22 | 4 | 1 |
| (c) strict, one page | **5** | 14 + 21 | 4 + 24 | 10 | 0 |

- **Walking away.** A typed departure reaches the log only through the Resolver, so code cannot see one before the page.
  The going-away question is the only sign, and it was asked only on some pages. In (b) one page it said "they leave" of
  3 forced pages; by their words 2 move on and 1 stays (a gondola at the Customs House moorings). Letting a sure "they
  leave" still hold changes no story's end with one page.
- **A person who is elsewhere:** the asked rule tells the event without them. The strict rule does not.
- **(b) is under-measured here.** A one-page limit acts on the third page at a place, and these players have mostly left
  by then. A slow player would meet it more often.
- **Not asked, for scale:** with no page held at all, (c) ends 10 of 13 and (b) 7.

## The run, if it is given

**(c), one page, passes your line of 5** (6 as written, 5 strict). Build first: the pressed page's note, and a count of
pages held for each event. Then 6 stories with it and 6 without, 36 turns, side by side: **about 1 GPU hour**.

Generated worlds (the run's two): act 1 ended in 2 of 12 saved stories, and (c) lifts the ceiling to 6 of 12 (strict 5). Six
stories cannot tell 1 of 6 from 3 of 6 with certainty, so the page marks decide and the ends are read beside them.

Marks, frozen before the run, two blind readers, on the pages that the new rule gave an event:

| Mark | Passes |
|---|---|
| M1 the page tells the event | at least 9 in 10 |
| M2 the page drops what the player's line did, or tells the event to a party that is walking away | at most 1 in 5 |
| M3 the event needs a person who was elsewhere, and the page contradicts where that person is | at most 1 in 5 |
| M4 one page tells two events | none |
| M5 act 1 ends | in more stories with the rule than without |

I would build the **strict** form. It gives up one story of six, and it tells nothing during a stand-off or without the
people whom the event needs.
