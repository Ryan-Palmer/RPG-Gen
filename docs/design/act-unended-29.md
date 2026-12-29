# Act 1 never ends: the valley story and the six of the third rehearsal (#288)

29 December. From the saved logs, no model, nothing built. `spikes/act-end-288/story.fsx`, `deep.fsx`, `spent.fsx`,
`held.fsx`. The valley: `20261229-184909-365-act-lands-on-2` (and `-175824-365-act-lands` for its holds and calls), a
build of `claude/act-land-365`, whose rule for telling a way differs from `v2`'s only for roads to another land. The six:
`20261229-*-play-29-*` (`v2` `14f4940e5`).

## Order of causes

One primary cause for each story: what kept its turning point untold at the end.

| Primary cause | of the six | the valley |
|---|---|---|
| The party went elsewhere after at most a short stay, and never came back | 4 | yes |
| At the place, and held | 1 | |
| The turning point's person died, and both heroes after them | 1 | |

In none is a needed place not made, or a way missing from the log. A person elsewhere (#572) held one page of one story.

In the five that went elsewhere the party went on into **places the play made** and stayed there: 111 of the last 111
pages in the valley; 29 of 31, 22 of 34, 20 of 24 and 27 of 27 in the four.

## The valley's two events

| Event | Waited at | Party there | Why it did not come |
|---|---|---|---|
| a smaller one | Rib Road | pages 2 to 4 | page 3: a look around was read as leaving (the "take them away" question); page 4: they did walk on. Way told page 1. Never back |
| the turning point, in reach from page 7 | The Finger Farms | page 7 only | page 7 told a smaller event (one a page), and they walked on. The way was told on page 11; the same page made a place "Finger Farms Movement", and they went there instead. Never back |

The turning point needs two people who were made at the inn on page 22. That did not stop it: they never came back to
ask. Its words were rewritten on pages 33, 41 and 49 to fit the stairs under the inn, with the same place; I found
none of the new words on a page up to 60.

**Under the inn from page 31 to 118.**

- The log has a way up at every level. **Typed climbs were dice checks:** 9 of 10 asks to climb or get out did not
  move. No way up was taken by the map's button, so this is in part the bot.
- **Nothing could point back.** A way to each of the two waiting places had been told (pages 1 and 11), and a told way
  is never told again while its event waits. 32 looks and questions were won from page 13 and told nothing.
- Both heroes died (pages 70 and 118), the first in a fight on those stairs.
- **Two places were made twice:** "Finger Farms Movement" (9 pages) beside The Finger Farms, and "The Left Eye Inn"
  (10 pages) beside The Left Eye, which is the inn. #365's mark "no place made twice" did not see them.

## The six

| Story | Still to come | What happened |
|---|---|---|
| event-bell-1 | turning point and 2 smaller, all at Saint Orla's Steps | back there on page 5 with the way just told, left on page 6, never back |
| event-compass-1 | turning point and 2 smaller, all at Old Ferry Landing | pages 1 and 2 there (one event a page), left, never back |
| unseen-bell-6 | turning point at Saint Orla's Steps | pages 8 and 9 held ("are the heroes there" not sure), left; back on page 12 and left at once |
| event-bell-3 | turning point at the Fish Market, 1 smaller at the Customs House | page 9 waited for the person it needs, then they left; the smaller one was offered on page 3 and the page did not tell it |
| unseen-compass-7 | turning point at Cliff Foot | **18 pages there with it in reach:** not sure they are there 11, not sure they stay 4, a danger 1 |
| unseen-compass-6 | its turning point (lost with a death), then another at Pine Woods | the party fought at Old Ferry Landing and died there |

The holds of `unseen-compass-7` are the rows that readers judged before (`act-holds.md`: "not sure" was right on 10,
wrong on 5 and told already on 3 of 25; on 8, 0 and 0 of 10 in #551's four). No change to that question from one story.

**Page by page** (`held.fsx`): of 204 pages of the six with an act open, 153 had the party away from every waiting
event's place (75%; in `act-holds.md`'s mended six, 113 of 184).

## Won looks that had nothing to tell

A look or question that is won can tell the way to one waiting event. Each waiting place's way is told once.

| Act 1, long stories | won looks that told no way | of them, every waiting place's way already told |
|---|---|---|
| third rehearsal, not ended (6) | 66 | 56 (85%) |
| third rehearsal, ended (6) | 28 | 5 (18%) |
| 90 of 27 and 28 December, not ended (65) | 766 | 319 (42%) |
| the same, ended (25) | 101 | 37 (37%) |

**This is not shown to be why acts stay open:** over the 90 the rate is the same in both groups. It is why, once a party
has gone past a place, nothing on a page can send it back. In 239 of the 319 they had been to a told place before.

## The smallest mend, not built

**When a look or question is won and no untold way is left, tell one of the spent ways again, once for each event.**
Code only, in `StoryArc.wayToTell`: no question, no prompt, no clock, and nothing on a page where the player did not
look. The sentences for a way back exist.

- **For it:** players took 15 of 19 told ways on the next page (`act-ways.md`), and parties that were pointed back to
  the turning point's place mostly went (`stuck.md`).
- **Against:** those were first tellings. It does nothing for a party held at the place, or one that does not look.
  Whether it ends acts is not known; it must be played.

**Apart, for #365:** the two places made twice. A rule by name alone is not safe: "Skull Hall Stairs" holds "Skull
Hall" and is rightly another place.
