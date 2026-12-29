# An event due to a party that is at its place (#288)

29 December. A design and a replay over saved stories. No model, nothing built. `spikes/act-end-288/replay.fsx`,
`typed.fsx`.

## What held the four of `act-unended-29.md`

| Story | What held it | Would the design below reach it |
|---|---|---|
| compass-7, 17 pages | "are the heroes there" not sure (11), "do they leave" not sure (4), a danger, one a page. The first is asked in the plot step, not in `Arrival.waits` | yes, on its page 13 |
| bell-6, page 12 | no rule: the page was offered the event and left it out. The party left with the next page | no |
| bell-1, page 5 | `Arrival.waits`: the party moved on this page. The move was typed; only the map's button gives an event on arriving. Left next page | no |
| bell-3, page 8 | the person it needs is elsewhere (`awaited`) | no |

## Why each hold is there, and which last

| Hold | Put in because | Can last |
|---|---|---|
| the party leaves | the event was told to a party walking away | one page |
| a fight, a danger, a hero down | events on stand-offs (`act-holds.md`) | a danger: many pages |
| one event a page | events piled up (#551, #560) | one page |
| a truth just earned, a complication | the page has its own thing | one page |
| a person elsewhere | an event without the person reads as nonsense (readers, 5 of 5 in #551's) | **no limit** |
| "are they there" not sure | a page may have the party somewhere else than the log | **can repeat** |
| "do they leave" not sure | doubt waits; other wordings were tried and failed (`event-waits.md`) | **can repeat** |

## The design: after one page, a doubt no longer holds

1. The first chance stays as today.
2. From the second page after they came, the two questions hold only when **sure**: sure the party is not there, or sure
   it leaves. An event that a page was given and left out stays due.
3. Every hold that code knows stays: a fight, a danger, a hero down, rest or attack, one a page, a person elsewhere.

Code only, on answers that are asked already.

## Replayed (long stories of 27 to 29 December)

A stay is a run of pages with the party at one place where an event waited.

- 395 stays; 233 told no event. **The design tells one in 26 of them** (24 of 114 stories). A ceiling: a changed page
  would change what came after.
- Why the other 207 stay untold: 63 were one page long and the party left; 81 are held by sure answers or by code, the
  largest of those a person elsewhere (24) and "do they leave" (18); 45 have a page on which nothing was asked, so
  nothing is known; 9 held for a person throughout; the rest are one page.
- **Readers' marks on pages it would free** (`marks/held-mend`, `held-551`; both readers): of all freed pages, 9 right
  to hold, 6 wrong, 1 told already, 4 split. Of the first freed page of each stay, the one that would be told: 3 right to
  hold, 3 wrong, 1 split; six of those seven stays got an event anyway, later.

**So I would not build it.** It reaches 1 untold stay in 9, and on the pages where readers can be asked, it is as often
wrong as right.

## A person elsewhere (#572, #573)

- **Without them:** tried and not built (`docs/design/event-without.md` on `claude/away-572`): two blind marks missed.
- **Already done:** #573 moves a person in the log when the pages have them with the party.
- **They come:** not tried. It puts a person somewhere no page had them; readers judged 10 of 13 such holds right and 2
  wrong. It needs a played test, and no saved page can judge it. I propose nothing yet.

## A told way followed by typed words (`typed.fsx`)

After a way was told, the first turn that names the place and says they go:

| | turns | moved there | moved elsewhere | **did not move** |
|---|---|---|---|---|
| the map's button | 436 | 417 | 13 | 6 (1%) |
| typed words | 85 | 23 | 7 | **55 (65%)** |

Found by the place's name and a going word. In 14 of the unmoved read by hand, 11 plainly said they went and 3 only
looked that way, so the true rate is somewhat lower. This is the larger fault by far, and `compass-1` is one of it.
