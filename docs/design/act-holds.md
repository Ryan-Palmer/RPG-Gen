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

## Built (28 December)

The strict form, and two sure answers hold as well. With them the replay still ends 5 of 13.

- A page that began at the event's place and did not tell it has **held** it. On the next page a doubt no longer holds
  it. A fight, a danger, a hero down, a rest, leaving, a person the event needs who is elsewhere, a sure "they are not
  there" and a sure "these words take them away" still do. Leaving begins the count again.
- A press to a near place tells the event that waits there, on that page. A fight, a danger, a hero down, somebody in
  the way or an absent person holds it.
- A page records which path gave its event: `eventdue` (as before), `eventlimit` or `eventpress`.

## Marks, set before any page was read

Run: `v2` at `06c241353` (head) against this build (new), 6 stories each (Bell and Compass, seeds 1 to 3), 36 turns,
follower, difficulty Normal, eval mode. Also: saved pages where the new rule gives an event, played once from their page
and line by the new build (the run alone gives too few pages from the limit).

Two blind readers read every page that was given an event, of both arms and the saved pages, without knowing which is
which.

**Harm: each must be zero on the new rule's pages (`eventlimit`, `eventpress`).** A reader's mark counts when both say it.

| | Mark | Checked by |
|---|---|---|
| H1 | the event is told to a party that is walking away | readers |
| H2 | the event is put on top of a stand-off or a fight | code and readers |
| H3 | the event reads as dropped in from nowhere | readers |
| H4 | a turning point is told while the party's page ends away from its place | code |

| | Mark | Passes |
|---|---|---|
| P1 | the new rule's page tells the event | at least 9 in 10 |
| P2 | no page tells two events | code |
| P3 | the page drops what the player's line did | at most 1 in 5 |

The same marks are reported for `eventdue` pages of both arms, so that a harm can be set beside today's rate. Act ends
are reported with no bar: six stories cannot tell 1 from 3.

## Result (28 December): the limit fails H2; the press passes

12 stories (6 head, 6 new; no failed turns) and the saved pages: 60 pages with an event, read by two blind readers (`spikes/act-end-288/reader-brief.md`; marks count when both say it).

The path of each run page is from that story's calls (`after-run.fsx`): the key's `eventlimit` was inferred and held pages that today's rule gives too. "Limit only" below is a page that today's two questions did not pass, so only the limit gave it. A page that passed both is not proof of today's rule: the calls do not show what else holds a page (`Arrival.waits`). Of those 5, the key shows 2 were not held, so today's rule gave them (the two act-1 turning points, `holds-new-compass-1` p10 and `holds-new-bell-2` p9); the other 3 were held and are unknown.

| | press (run 18 + saved 12) | limit only, run (5) | limit, saved (11) | passed today's questions, new arm (5) | head (9) |
|---|---|---|---|---|---|
| H1 party walking away | 0 | 0 | 0 (1 by one reader) | 0 | 0 |
| H2 on a stand-off or fight | **0** | **3** | 0 | 2 | 1 |
| H3 from nowhere | 0 (1 by one reader) | 0 | 0 | 0 | 0 |
| H4 turning point told away | 0 | 0 | 0 | 0 | 0 |
| P3 player's act dropped | 0 | 0 | 0 | 0 | 0 |
| told (readers) | 30 of 30 | 4 of 5 | 10 of 11 | 5 of 5 | 9 of 9 |

- **P1 press:** 32 pressed arrivals had an event (20 in the run, 12 saved); 30 pages were given it and told it.
- **P1 limit:** saved pages 10 of 11. In the run, one given page tells no event (both readers): that event is lost.
- **P2:** no page was given two events. One new-arm story had events on two pages running by the limit (`holds-new-bell-2` p16, p17), and one more (`holds-new-bell-3` p10).
- **H2 by code was wrong:** it counted 0, because it knows only the notebook's danger. The stand-offs are foes on the page that no record names a danger.
- So 3 to 5 of the 5 stand-off pages of the run are the limit's own (compass-1 p15 and compass-2 p10 were held and pass the questions).
- **The press build does not make H2 zero everywhere:** today's rule has it too (head 1 of 9), since `busy` and today's rule see only a notebook danger. A follow-up, not mended here.
- 2 of 20 pressed arrivals in the run got no event; that build recorded no offer, so the cause is unknown.

### Act ends (no bar)

Act 1 ended in 3 of 6 head stories (p8, p11, p34) and 4 of 6 new (p4, p7, p9, p10). One new story ended all three acts and closed the book on p29. In the new arm, pressed events came before all four act-1 ends; the turning point itself was pressed once (p4), given by today's rule twice (p9, p10), and once not given by code at all. No limit-only page came before an act-1 end in a story where act 1 ended; the act-2 end of `holds-new-bell-2` and the book that closed have such pages in them. 4 against 3 is inside noise. Act 1 ending on p4 is very early: a pace question.

### To know

- The stories ran on the build at `fa8fa46a4` (before pages recorded their path). The saved pages were played three times and the third set was read.
- #551 (events placed where they wait) is not in either arm.
- Nothing from this build lands as it is. A press-only build is proposed on its own branch; its page marks are the ones above, and no act-end run was made of it.

`claude/act-press-288` is the press alone: the limit and its `SureNot` question are out, the rest is as run. The spikes `played.fsx` and `items.fsx` call the limit's code and build only on `claude/act-holds-288`.

## The two pressed arrivals that got no event

Both in `holds-new-compass-2` (p5, p12), both the same event: a way up the rock ("the Glistening Crevice provides a narrow, slippery alternative route"). The place matched, nobody was in the way and no fight started, so the Resolver had the note and `StoryArc.takenUp` refused the page, and the event went on waiting. p5 tells nothing of the crevice; p12 tells the party squeezing through it, which a reader could count. Not mended: the word rule is not changed on one page.

## Do acts end now? (frozen on 28 December, before any story)

- **Stories:** `event-469-bell` and `event-469-compass`, seeds 1 to 3, 36 turns, the player who follows leads, Normal, eval mode: the six long stories of the rehearsal of `a90a31aad` (`play-28-event-*`), on the press build.
- **Count** (`spikes/act-end-288/ends.fsx`): stories that ended an act, of 6; each act ended, its page, and how its turning point came (pressed, found due, by the party's own act, or none: ended by code). For each open act, what holds it.
- **Events on a stand-off:** every page given an event, in these stories and in both sets beside them, read by two blind readers with `spikes/act-end-288/reader-brief.md`; FIGHT counts where both say it.
- **Beside it, as they are:** `a90a31aad` ended an act in **0 of 6**. `v2` at `06c241353`, the same six played tonight as the head arm, ended act 1 in **3 of 6** (p8, p11, p34), without the press. So 0 of 6 is not what the press is to be judged against: much landed between the two, and the press build also has what landed after `06c241353`. Six stories cannot tell 3 from 4 or 5.
- **Read as:** "acts end now" if 3 or more of 6 end an act (more than luck beside 0 of the 24 and 36 page stories of the rehearsal); it says nothing of which change did it. No bar.

## A finished danger held every later event (28 December)

The notebook keeps a danger whose stage is `Over`. `ArcStep.arrival`, `Arrival.waits` and `Arrival.busy` asked only whether one was recorded, so after a story's first danger no event was told again (since #469 put the three checks in). `Night.fs` and `Dangers.current` did ask for the stage. Found while counting what held events in #551's stories.

The three now ask `Dangers.live`: the danger can still go on. It is `live` and not `current` because the notebook's stage does not move on round pages, so a danger that a fight ended still reads as warned until the next plot step. A side job that ends is cleared by `Evolve`, a scene's question is cleared when answered and the notebook's notes are replaced each plot step: no other finished thing was read this way.

The count "Do acts end now?" is kept as frozen, on the mended build. **Added before any story of it**, to see whether events now come too thick: the pages from one told event to the next in a story, and the events told one or two pages after a fight's last round or after a danger turns `Over` or stops being recorded.

**Mark for landing the mend, frozen before any of its stories was read.** Of the events told in the six replays on pages that the faulty rule would have held (a danger recorded in the notebook before the page), count those on a stand-off or menace, both blind readers, the same FIGHT question. **Passes at 1 in 9 or fewer** (with fewer than 9 such pages, at most 1). Not zero, as for the hold limit: today's rule without the fault put 1 of its 9 pages on one (`v2`'s arm), so a bar of zero would turn down the mend for a rate the rule has anyway. The hold limit was a new path and had to add no harm; this one gives a rule back its own behaviour.

### The 16 pages that a finished danger held and both readers called right to hold

From #551's four stories (`held.fsx`, two blind readers with `held-brief.md`, `sixteen.fsx`). On none of the 16 did the state have a hostile creature where the party was.

| Story | Pages | What ended the danger | Readers |
|---|---|---|---|
| compass-a | 11 (p22 to p32) | a fight that was played; the foe is gone | 9 threat, 2 fight: the pages go on with cultists and shadows that the state does not have |
| bell-a | 5 (p28 to p33) | on p14, "warned: a won roll answered it" | 5 busy: the players' own act fills the page |

So on these the rule did not end a danger too early where it hurts: the 11 menaces are in the text only.

**Across 22 stories** (`over.fsx`: these four, the rehearsal's six long ones, and the twelve of the hold run), 16 dangers were ended. In **13** the foe was still alive, hostile and where the party was: the answer was not a sure no (7), the fight was not fair (4), a won roll answered (2). That is the rehearsal's first fault, a danger that never comes, and it is the other side of the mend: after it, an event can be told beside such a foe.

## The six on the mended build (28 December)

Runs `mend-bell-1` to `-3` and `mend-compass-1` to `-3`, build `5df92508` (gate good, run 52216418840). No failed turn.

**The press misses its H3 on these pages:** both readers call 2 of 17 pressed pages dropped in from nowhere (bar: none; before, 0 of 30). One is `mend-compass-2` p34, the turning point that ended act 1, on a page the old rule would have held; the other `mend-compass-1` p6. On both the text had left the thing or person elsewhere (a bag left in the woods, a dying man in the pines). The state does not say so: the man is at Cliff Foot in the state, and nothing tracks the bag, so the press could not have known.

**The landing mark passes:** 0 of the 4 events told on pages the faulty rule would have held are on a stand-off by both readers (at most 1 allowed). Only 4 such pages: the fault mattered little in these six.

| Pages given an event | pages | told | on a stand-off | party leaving | from nowhere |
|---|---|---|---|---|---|
| mended build | 22 (17 pressed) | 22 | 1 | 0 | 3 |
| `v2` at `06c241353` | 9 | 9 | 1 | 0 | 0 |
| `a90a31aad` | 4 | 4 | 0 | 0 | 0 |

**Acts.** Act 1 ended in **4 of 6** (p8, p24, p27, p34); one of those also ended act 2 (p16). By the frozen reading, acts end now. Beside it `v2` ended 3 of 6 the same night, so what the press or the mend added is not shown; `a90a31aad` ended 0. The turning points: pressed twice, found due once, and twice (both in `mend-bell-3`, p8 and p16) by the question after the page that asks whether the stay has told the event; on p8 the word check had just refused the page. Two blind readers of those stays say yes to both (`marks/stays-reader-*.tsv`, `checks.fsx`).

| Story | open at the end | what holds it |
|---|---|---|
| bell-1 | act 1 | turning point in reach at Saint Orla's Steps; party there on p0, p1, p7 only |
| compass-3 | act 1 | turning point in reach at the Old Ferry Landing; party there p2 to p7, gone before it could come |
| bell-2 | act 2 | turning point at the Fish Market, waits for the Fishmonger |
| bell-3 | act 3 | turning point not in reach (1 smaller event); its places not visited since p16 |
| compass-1 | act 2 | 1 smaller event; turning point not in reach |
| compass-2 | act 2 | began p34, two pages before the end |

**How thick.** 22 events in 216 pages (`v2`: 9). From one to the next in a story: 2 to 30 pages, never 1. None was told one or two pages after a fight or a danger's end, of 5 fights (10 round pages) and 5 ended dangers in the six (`over.fsx`, `checks.fsx`); in 4 of those 5 the foe was still there. 9 offers were not taken up by the page's words.

### What held the event, page by page

Pages that ended with an event waiting in the act, and what kept it from the next page (`held.fsx`). R: both readers say right to hold; W: it could have been told; T: the page tells it already; N: it makes no sense there now.

| held by | mended six: pages | R | W | T | N | split | #551's four: pages | R | W | N | split |
|---|---|---|---|---|---|---|---|---|---|---|---|
| the party is not at a waiting event's place | 113 | | | | | | 34 | | | | |
| "are the heroes there" not sure | 25 | 10 | 5 | 3 | 0 | 7 | 10 | 8 | 0 | 2 | 0 |
| waits for a person | 15 | 10 | 2 | 1 | 0 | 2 | 5 | 0 | 0 | 5 | 0 |
| one event a page | 9 | 2 | 5 | 2 | 0 | 0 | 4 | 2 | 1 | 1 | 0 |
| only the turning point here, not yet in reach | 8 | not judged | | | | | 0 | | | | |
| the Resolver had it, the page did not tell it | 4 | 1 | 1 | 1 | 0 | 1 | 1 | 1 | 0 | 0 | 0 |
| a fight | 3 | 1 | 2 | 0 | 0 | 0 | 7 | 1 | 1 | 4 | 1 |
| told already, by the question | 3 | 2 | 1 | 0 | 0 | 0 | 0 | | | | |
| "do the words take them away" not a sure no | 3 | 2 | 1 | 0 | 0 | 0 | 9 | 5 | 2 | 0 | 2 |
| the notebook's danger | 1 | 1 | 0 | 0 | 0 | 0 | 19 (finished: the fault) | 16 | 2 | 0 | 1 |
| other business of the page | 0 | | | | | | 3 | 2 | 0 | 0 | 1 |

The other rows of the mended six: told on the next page 21, the party left 5. The 8 "not judged" items had no event in the readers' file.

**One proposal: change no holding rule yet.** In the mended six the readers judged 63 held pages: 29 right to hold, 17 wrong, 7 where the page had told the event already, 10 split. The exception is "one event a page": 2 right, 5 wrong, 2 told already of 9, a small count and the one rule to watch. Beside it, the word check misses: 7 held pages had told their event, and 9 offers were refused. The largest row by far is the party being elsewhere: next, without GPU, for the open acts, did a page tell the party the way to the waiting place, and did the player take it?

The keys and both readers' marks are in `spikes/act-end-288/marks`; `tally.fsx` prints the tables from them.
