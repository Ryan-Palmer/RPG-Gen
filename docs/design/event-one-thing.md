# One thing for each page (#469 C, fourth shape; paper, 25 December; the coordinator's last on this road)

## The shape

| | |
|---|---|
| **The event's page** | As built, but the note carries the event only: no lead, and the list "THE PARTY HAS EARNED THIS" is left off that page. |
| **Told or not** | Behind the page #507's told question (`toldQuestion`, its rule) reads it. Told: the beat has happened. Not told: ready again, twice given at most. |
| **Only the page marks it** | For a beat with a place the old "THE STORY'S NEXT TURN" line stays off, also once the beat is opened, and the Resolver's `Beat` marks nothing. |
| **The lead** | When the event is told, code makes the next waiting beat's lead an earned truth, with the place's name added by code ("... It leads to the Fish Market."): only 291 of 1577 saved leads name their own place. From then on #507 carries it, with no change to `Truths.fs`. |
| **The beat** | Saved in the probe's rows, so a miss shows which writer dropped it. |

A lead is already a truth of the notebook for the beat the story leans to, earned by clues on the way
(`StoryArc.feed`); earning it opens that beat. So this shape marks it earned by code, and clues can still give it
earlier, as today. #380 builds on the same ground (who knows a truth): one question to them before the code.

## How an unasked lead comes out

1. **Asked:** a question to anybody who can answer: #507 tells it (32 of 40 asking pages in its measure).
2. **Not asked:** it stands in the note as other earned truths do ("it may come out plainly now, when the action fits"). Alone this is slow: 17 of 71 within four turns with a player who never asks (head 23).
3. **After three pages untold, on a quiet page** (by code: no check, contest or attack, no fight, rest, journey, answer, event or truth asked for), the note says more: somebody or something here lets it out, in answer to what the party is doing. At most 1 saved turn page in 4 is quiet (4677 of 18279), so the push comes after about four more pages, not at once.

It starts nothing: it comes inside the page that answers the player's own line, moves nobody and asks for nothing.
**When they leave** it goes with them: it is tied to no place and no person, so whoever or whatever is there next can
carry it. This is the usual case, not the exception: more than half of stays end within four turns. **Nothing shows in
the interface:** it is a line of a hidden note until a page says it, and the screen's line stays behind the spoiler toggle.

## Marks, on new places

| | Mark | Bar |
|---|---|---|
| E1 | The event is told on the first page given it, or on the second | 28 of 30, both readers (one page told 25 of 30 with two things on it) |
| E2 | Nothing told twice: a later page tells a told event as new | 0 of 30, both |
| E3 | The page goes against the page before, `new` / `head` | at most `head` |
| E4 | The line left out, `new` / `head` | at most `head` |
| E5 | A leaving or fighting line read as staying | 3 of 32, the answers in hand (3 of 18 fighting, 0 of 14 leaving) |
| E6 | Failed turns | 0 |
| L1 | A page names the next place within **8** pages of the lead being given; a player-bot who explores and never asks writes the lines, as in #507's measure | 14 of 20 leads, both |
| L2 | Asked for, a page names the next place | 16 of 20 |

**Why 8:** three pages of waiting, then about four to a quiet page, and one spare. I had 6, from the mean stay of 6.4
turns; the quiet-page count does not allow it, and a stay's length matters less since the lead goes with the party.
**E3 and E4, "at most as head":** on 30 pages an equal build misses such a bar about four times in ten. I would keep
`head` + 2. I read "the two at-limit ones" as E5's two halves; say if you meant another.

**A risk for S1:** about 4 turns at a place for the event, 1 or 2 to tell it, up to 8 for the lead, three events an act,
against a 24-turn story. These marks can all pass and act 1 still not end.

**GPU, in this order:** the told question over the 60 pages the readers have already read (about 3 minutes; if it misses
their answer often, the shape cannot work); E about 40 minutes (30 given turns took 30, plus second givings); L about 30.
Jobs of 10.

## The merge and the code

v2 53c99d45 is merged into `claude/event-469` (250d84d8): no conflict, 3566 tests and the format check pass. #507's note
and mine sit side by side in the Resolver's request, so both could be on one page today: the event must also wait when a
truth is asked for (one field of `Arrival.Moment`). New code after a yes: that, the note without its lead, the old
line off for placed beats, the lead as a truth, the quiet page's line, and their tests.

## Step 1: the told question on pages already read (bar written before the run)

`spikes/event-next-469/told.fsx` asks `toldQuestion` of both arms' 60 pages, with the event's sentence as the truth and
the player's line, counted as #507 counts (YES at least 0.8 in both orders). The answer key is what both readers said:
29 pages told the event, 30 did not, and 1 where they differ is left out.

| | Bar |
|---|---|
| Found, of the 29 told | at least 26 |
| Called told, of the 30 not told (the worse fault: the event is then lost for good) | at most 1 |

Either missed: the shape stops here.

### Result (25 December): missed, so the shape stops here

| | Bar | Result |
|---|---|---|
| Found, of the 29 told | at least 26 | **18** |
| Called told, of the 30 not told | at most 1 | 0 |

The question never calls an untold event told, but it misses 11 told pages (5 with one order at 0.77 or more, 3 near zero in
both orders, 3 between). In this shape a missed telling gives the event again, against E2 (nothing
told twice). A guess, not tested: the question was written for a hidden truth ("a hint, a sign or a part of it does not
tell it"), and an event is something that happens, which a page tells in its own details.

Not done: the question to #380, the code, E and L. Data: `spikes/event-next-469/told.jsonl`.

## Step 1 again: a question written for an event (bar written before the run)

The coordinator gave one more try. **Chosen on the 59 pages already seen** (`tune.fsx`, `tune.jsonl`): of three
wordings, "Does this page show the planned event happen, or its start?" (`shows`), YES at 0.9 in both orders: 28 of 29
told found, but **2 of 30 untold called told**, over the bar already. The wording the build has (`toldQuestion` of
`ArrivalPrompts`) found too few at any limit that guards.

**Judged once** (`judge.fsx`) on the labelled pages of the first two probes (`spikes/event-469/`), which the wording
was not chosen on: 55 pages that two readers found told, 23 that they found untold. A page is a saved page alone, or
with the paragraph those probes added; "part" and split answers are left out. A told paragraph was written only to tell
the event, so these pages are easier than play.

| | Bar |
|---|---|
| Found, of the 55 told | at least 50 |
| Called told, of the 23 not told (1 in 30, in whole pages) | 0 |

Either missed: the road is closed.

### Result (25 December): missed by one page, so the road is closed

| | Bar | Unseen pages | Seen pages (where the wording was chosen) |
|---|---|---|---|
| Found, of the told | at least 50 of 55 | **55 of 55** | 28 of 29 |
| Called told, of the untold | 0 of 23 | **1 of 23** | 2 of 30 |

No other limit was tried on the unseen pages. About one minute of GPU in each run. Data: `tune.jsonl`, `judge.jsonl`.

**The one miss, a fact about its label.** `one-9-added` is "untold" because both readers said NO to the first probe's
mark, "brings the party in **and** tells the event". The page does show the crate with its seal, but near the chapel
steps, passed on the way to the Customs House where the event was planned. So that NO may be about the place, not about
the telling. It is not relabelled and the mark stays missed. On the seen pages, one of the two false "told" is a partial
telling (card 120: a slumped, wheezing shape for "Silas stumbles onto the shingle").

**What an act's event could be instead, without a told check (not tested, no run proposed).** A place's event is given
once, to the page that the player's line leaves room for, and counts as happened from then on; it is never tried again.
Its lead then goes into the notebook as an earned truth (#507 carries it), so a party that got no name on that page can
still ask for it. The cost is an event that nobody saw: in the third probe one page told 25 of 30 events, with the next
place's name on the same page. With one thing on the page it may be fewer lost, but nobody has measured that. It needs
no question after the page, and nothing is ever told twice.
