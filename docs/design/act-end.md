# Why act 1 does not end (#288)

27 December. The 12 stories of #469 (`way-to-event.md`): 36 turns each, the follower player. No GPU. Scripts:
`spikes/act-end-288/` (`trace.fsx`, `after.fsx`, `live.fsx`). Six new stories ran `503203c71`, six old ones the design
before it; `live.fsx` asks today's code (`db9d50509`) what it would do on the saved pages.

**Answer.** Two gates, both mostly the game. **Coming back: a place is pointed at once.** Events share places, so after
the one way there nothing points back. **Staying: the turning point needs two to four pages at its place**, and it has
been found due three times and given none. Some is the test player, and length is a small part.

## Each story

"Events" are the smaller events that code recorded (of 3; act 1 needs 2, then the turning point).

| New | Events (turn) | Way told and passed over | Awaited at the end | Would more pages end it? |
|---|---|---|---|---|
| Bell 1 | 1 (8) | none | two events and the turn, all at the Steps | no pointer back after turn 8 |
| Compass 1 | 3, then the turn (10) | none | nothing: act 1 ended | |
| Bell 2 | 2 (6, 35) | one event: there 1 page, left | that event, the turn | likely: enough on turn 35 (also: a way of turn 6 was followed on turn 34) |
| Compass 2 | 3 (4, 6, 10) | none | the turn | not for this player: 30 pages unused |
| Bell 3 | 3 (5, 7, 9) | none | the turn | not for this player: 29 pages unused |
| Compass 3 | 3 (3, 6, 11) | the turn: there 2 pages, held once, left | the turn | not for this player: 30 pages unused |

Old stories (no ways, no waiting at places, so they count for no cause below): Compass 1, Bell 2 and Compass 3 recorded
one event each (turns 30, 22, 16); Bell 1, Compass 2 and Bell 3 none. The turning point was awaited in all six. Blind
readers saw 9 events in these six, so code recorded less than the pages told.

**Events per page is not flat.** Compass 2, Bell 3 and Compass 3 had two events by turn 6 or 7 and one more in the 29 or
30 turns after. For a slow human explorer, "would more pages do it" is unknown: the follower is not one.

## The causes, from the five new stories that did not end

**1. The game: a place is pointed at once (4 of 5: Bell 1, Compass 2, Bell 3, Compass 3).** `wayToTell` passes over any
place already told in the act. After enough events the party won a look or a question elsewhere on 9, 12 and 15 turns
(Compass 2, Bell 3, Compass 3; 15 in Bell 1, after turn 8). Today's code offers the turning point's place on **none** of
those 51. In all six new plans at least two events of act 1 share a place; in five, the turning point shares one.

**2. The test player.** It goes where the last page points and does not try the map unprompted: with a button for the
turning point's place on offer, it pressed it 0 of 23, 0 of 25 and 1 of 27 turns. It followed all 14 ways it was told. It
also leaves early (below). A person may press the buttons; we do not know.

**3. Length: part of Bell 2 only.** It had enough events on turn 35 of 36, having left one way unfollowed for 28 turns.

## The second gate: staying

In the code an event is asked about after the party's first page at the place and told on the second. Nothing is asked
after a page that was given one, and smaller events come first. So the turning point needs **2 pages** at its place
alone, and **4** where a smaller event still waits there.

| New stories, stays where an event could come | 1 page | 2 pages | 3 or more |
|---|---|---|---|
| Stays | 3 | 9 | 11 |
| Stays that got an event | 0 | 5 | 10 |

In four of the five stalled stories the party did stand at the turning point's place after enough events: 11 pages in
all (7, 2, 1, 1), and Compass 2 came back twice with no pointer. The turning point was found due 3 times and given none:
held by a rule (Compass 3, once), or the party left (Compass 3, Compass 2). The one act that ended did so because a page
told its turning point unasked. So a second pointer brings the party back to a stay that has not yet worked.

Of the 5 times a due event was held on the next page, 3 were given a page later, 1 was recorded by the near match and
1 was lost (the turning point). The saved page does not record why.

## One rule to try

**A way counts as told only until the party has stood at that place.** If an event of the act still waits there when they
leave, a later won look or question points back to it ("Fresh tracks led back toward ..."). One pointer for each
departure. No clock. A few lines where `WaysFound` is read or written.

On the saved pages it could first fire on turn 10, 14, 9 and 12 in the four stalled stories: the earliest possible,
without the pipeline's own guards.

### Marks, set before any run

`v2` with #552 mended, against the same with the rule (#552 in both), 6 stories each (Bell and Compass, seeds 1 to 3), 36 turns, follower, eval mode.

| | Mark | Bar |
|---|---|---|
| R1 | stories whose act 1 ends | the rule arm has at least 3 more, of 6 |
| R2 | second pointers followed: the party is at the place within two pages | at least half |
| R3 | two blind readers: a second pointer that reads as old news repeated | at most 1 in the 6 stories |
| R4 | failed turns, broken rules | 0 |

Reported with no bar, so that a failed R1 can be read: for each return after a second pointer, the pages stayed, and
whether the event was found due and given. If returns are followed and the turning point is still lost, the next rule
is about staying.

**Added before any story was played (27 December, night).** #552's mend failed its harm mark, so the run goes without it
in both arms: `v2` at `34ba94dba` against `b83031600`, side by side, seeds 1 to 3 of each scenario (`event-469-bell`,
`event-469-compass`), difficulty normal. Fixed now: a *second pointer* is a way to a place that the story was already
pointed to; R2's two pages are the two after its page. R3 reads every second pointer (brief A in
`spikes/act-end-288/reader.md`; `OLD` counts when both readers say it). #552's cost, reported for each story: pages where
the player's line or the page names a place where an event of act 1 waits, the log has the party elsewhere after the
page, and both readers (brief B) say the page has them there.

**GPU: about 70 minutes** on two lanes (12 stories at 8 minutes each). A longer run is not needed to show this fault, and
a longer follower run would not show what a slow person does.

## The rule, built (27 December)

`Evolve`: on `PartyMoved`, the ways to events at that place are forgotten. Nothing else changes, so a way can be told
again only from somewhere else, and only while an event still waits there.

Replayed with no model. **Over whole saved stories the rule adds 8 second pointers** (`seconds.fsx`, ways carried
forward): Bell 1 turn 10, Bell 2 turn 7 (the Customs House, left unfollowed before), Compass 2 turns 14 and 22, Bell 3
turns 9 and 13, Compass 3 turns 9 and 12. Six of them are to the turning point's place, in four stories.

Of the 51 chances above, one was not a chance (Compass 3 turn 7, the page that told the way). Each of the other 50,
taken by itself, now offers the turning point's place or its own; before, none offered the turning point's
(`chances.fsx`). That figure counts every page as if no way had been told in between, so the 8 is the one to go by.

## Why the turning point was due 3 times and not given

The runs saved each closed question's odds (`calls.jsonl`).

| Case | What happened | A fault? |
|---|---|---|
| Compass 3, turn 9 | Held by "do the words take the heroes away?": NO 0.45 and 0.66 for a search of the shore at that place; 0.8 in both orders is needed | A wrong wait, of a kind measured before the build (`event-next-page-marks.md`: 15 of 39 talking, searching and looking lines wait) |
| Compass 3, turn 10 | Due again, and the party pressed the map's button away: page 9 had ended with a cry from that place | Not of the arrival rule, but the page itself called the party off a due turning point |
| Compass 2, turn 21 | Due, and the party left (a truth was also just earned) | No |

Not found due: Compass 2, turn 19 ("are the heroes there?" 0.68 in one order, asked again and found on turn 20), and
Bell 3, turn 11 (the page did not have them there: 0.98 NO, and it was right).

**The hunt's three stair pages** (9, 16, 19): the calls show the same question doing what it says. 9 and 19 are "We keep
fighting" (read as setting out to fight, YES 0.99 in one order). 16 is "We climb back up the stair to the gate" (YES
1.00): rightly held, and the log then left the party at the stair, which is #552.

Pages 6, 7, 17 and 18 of that story asked no such question: each holds an attack at a foe that is not there, refused
by the rules, and an attack makes an event wait whatever came of it. Page 8's like words were held by the question too
(NO 0.00 in one order), so a change to that rule alone would likely free nothing. It is #383's family: blows at a foe
that no page has made yet.

**No arrival fault mended.** The wrong waits are the question's wording, and a new wording is a new question with its
own labelled set, not a code change. If returns are followed and the turning point is still lost, that is the next thing
to try.

## Acts 2 and 3: events without a place

A gap, and one that can wait. An event with no place is asked about by the question "has it happened?", as before #469
(`ArcStep`, `waitsAtPlace`), so it can still happen. That is the weaker way: the old stories recorded 3 events in 6. Its
size: 12 of 16 events in four saved act-2 plans had a place (4, 4, 3, 1), but with today's wording it was 1 of 4, and in
act 1 only 13 of 24 had one before the placement question. Closing it needs new wording for that question, which speaks
of where the story starts. Do it once act 1 ends reliably (#551).

## The run (27 December, 12 stories of 36 turns): the rule fails

`v2` at `34ba94dba` against `b83031600`, counted by `spikes/act-end-288/count.fsx`.

| | Mark | Bar | Result |
|---|---|---|---|
| R1 | Act 1 ends | 3 more of 6 | **1 of 6 in each build: fail** |
| R2 | Second pointers followed within two pages | half | **5 of 15: fail** |
| R3 | Second pointers that both readers call old news | 1 in 6 stories | **8 of 15, in 5 of 6 stories: fail** |
| R4 | Failed turns, broken rules | 0 | 0: pass |

- **After the 5 returns** the party stayed 1, 3, 6, 20 and 5 pages; the events there were found due 9 times and given 2
  times, both in one story (Bell 2).
- **The turning point** was found due on one story's turn in each build.
- **The readers judged the sentence that code planned.** The Narrator words it anew on the page in 13 of the 15.
- **A pointer often pulls away from an event that waits** (counted after the marks): 4 of the 15 second pointers, 9 of
  the 14 first ones in the same build and 7 of 16 in `v2` were told while an event waited where the party stood. A rule
  for that would be: tell no way while an event waits here. It is not measured.
- **#552's cost** (both readers say the page has the party at a place where an event waits, and the log has them
  elsewhere): 15 of 93 pages asked, on which the readers agree for 91. By story: Bell 1 `v2` 4, Compass 2 `v2` 1, Bell 3
  rule 9, Compass 3 rule 1, the other eight 0. In Bell 3 the log has the party at "Customs House Quay" or "Fishing Net
  Pile" while the event is at the Customs House, and in Bell 1 at "the sunken crate": a spot by the place, so these may
  be #560's fault (a second place for one spot) and not a move that was lost.

**Verdict:** the rule does not go in. The code stays on `claude/point-again-288`.

