# Why the open acts stayed open, and the events from nowhere (#288)

28 December, no GPU. The six mended stories of `act-holds.md`. Counts: `ways.fsx`, `ways2.fsx`, `dropped.fsx` in
`spikes/act-end-288/`. The player is a bot.

## Was the party told the way to the turning point?

| Story | open act | turning point in reach | way told to its place | what happened |
|---|---|---|---|---|
| bell-1 | 1 | from p7 (the party left on p8) | p6, for a smaller event | never told again |
| compass-3 | 1 | from p8 (the party had left) | p1, for a smaller event | never told again |
| bell-2 | 2 | p35 | p32 | followed on p33; the story ended |
| bell-3 | 3 | not yet | p18, for a smaller event | not followed |
| compass-1 | 2 | not yet | p29 | followed on p30 |
| compass-2 | 2 | not yet (act began p34) | no | |

**One cause for both act-1 stories.** A place is told once in an act (`toldOf` in `StoryArc.wayToTell`), also after
the event it was told for has been reached. The turning point at the same place is then never told. Later pages of
bell-1 name the place, but give no way to it.

**No written clue could have done it.** In bell-1 two of the three clues of the turning point are at its own place,
and the third leads into the Fish Market. In compass-3 all three are at its own place. The notebook marked the lead
as earned (bell-1 p28, compass-3 p13); that tells the player nothing by itself.

**Told ways are mostly taken:** 19 told in the six, the party went on the next page for 15, later for 1, never for 3
(compass-1 p8; bell-3 p17 and p18).

**Proposal:** a telling stops counting once its own event is reached (in `toldOf`, only beats that still wait). With
the rule's own conditions otherwise, the turning point's way would be told once more at the next won look or
question: p9 in bell-1 (27 pages left), p11 in compass-3 (25 left, in place of the sentence for the Pine Woods). No hint, nothing on a quiet page. In bell-1 an
older telling of another place was still not followed, so that story also shows that a way can be ignored. Not built,
and whether the party then goes is not measured.

## The three events read as dropped in from nowhere

| Page | what the text had done | can code see it? |
|---|---|---|
| compass-2 p34 (turning point) | the man was carried into the pines; the event's words name him | partly |
| compass-1 p6 | a bag had been examined in the woods; the event puts it at the Landing | no: the bag is not in the state |
| bell-3 p12 | a stakeout under way; an unrelated candleholder breaks it | no: nothing names it |

**The man is two characters.** The cast person the event needs (Kaelen) stayed at Cliff Foot in the state. On p12 the
text made a second character, "Wounded Traveler", who went to the pines. The event's words speak of the second one.
So "is the needed person here?" passes, and a search for the cast name finds nothing.

**Check tried:** hold an event whose words name a person who is elsewhere or dead. Of 35 event pages it flags 5: 1 of
the 3 dropped in, and 4 that both readers took as fine. **Do not hold on it.**

**Proposal:** no code rule. The fault behind the worst case is the second character for one man; count how often a
story makes one before anything is built.

## The build, and its marks (frozen on 28 December, before any count)

The coordinator said yes to the first proposal. **The rule:** a telling counts against a place only while the event it
was told for still waits (`toldOf` in `StoryArc.wayToTell`).

**Over the saved stories** (`ways-count.fsx`: every won look or question of every saved story that has an arc, the
ways told carried forward page by page, today's build beside the new one):

- M1: no sentence names the place where the party stands: 0.
- M2: no event's way is told twice: 0.
- M3: no place is told more than twice in one act: 0. If it breaks, the rule gets a cap of two for each place and act,
  and the count runs again.
- Reported: how many pages tell that did not before, and in how many stories.

**Play test** (Gemma, the follower bot, up to 15 GPU minutes), with the change and without it, the same dice:
`mend-bell-1` from page 8 and `mend-compass-3` from page 10 (5 turns each), and four more (4 turns each): of the saved
36-page `event-469` stories with an act open and a page that tells only with the change, the first four by run name,
from the page before the first such page.

- P1: with the change, the way is told again in both stuck stories.
- Reported, too few for a mark: does the party go there within two pages; does the act end.

## The results (28 December)

**Saved stories** (2,950, 44,891 pages): M1 0, M2 0, M3 holds (a place is told twice in an act in 76 cases, never
more). 72 pages in 71 stories tell that did not before; tellings per 36 pages 2.74 to 2.80. The rule is rare.

**Play test** (runs `way-again-off` and `way-again-on`, no failed turn; `ways-play.fsx`):

| Story | turning point's way told: without / with | party went (with) | act ended: without / with |
|---|---|---|---|
| stuck bell-1 | no / p10 | p11 | no / p11 |
| stuck compass-3 | no / p13 | p14 | p15 / p14 |
| other 1 (bell) | no / no | | no / no |
| other 2 (compass) | p9 / p9 | p10 | p11 / p12 |
| other 3 (bell) | no / no (a smaller event's way, p10; followed) | p11 | no / no |
| other 4 (compass) | no / p14 | no | no / no |

**P1 passes:** the way is told again in both stuck stories, and the party went on the next page both times. Acts ended
in 2 of 6 without the change and 3 of 6 with it: too few to say the change ends more acts.

Built on `claude/act-ways-288`; the full gate passed at `8462aaed` (run 52229201869).
