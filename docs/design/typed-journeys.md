# Set out by typed words: the page offers the map's button (#453)

27 December, on paper. No model asked, nothing built. Counts: `spikes/typed-journeys-453/` (`named.fsx`, `rule.cjs`, `next.cjs`, `tally.cjs`).

**In short.** The offer can be made with no question to the model, and a wrong one costs nothing. But it would be right too seldom: about 28 offers in 100 stand under a line where the whole party sets out, and on a third or more of those the page already has them there. That leaves about one useful offer in 300 to 400 pages. **Advice: do not build it now.** If it is wanted, build the smallest form: a quiet line under the page, for places they have been to (section 4), with the marks of section 5.

## 1. The count

11,145 different typed turns outside a fight, 205 runs since 24 December. "Names" means the whole name, without "the".

| | Pages | |
|---|---|---|
| The map offers at least one place | 9,822 | pressed turns among them |
| The typed line names an offered place | 272 | 2.4 in 100 |
| It names a place that would be a journey (half an hour or more) | 7 | by any word of the name |
| The line names a known place that has no button | 72 | |

By one word of the name it would be 732 pages, mostly noise: "the cliff", "the stairs", "the canal".

**What the lines mean.** Two blind readers read 322 pairs of a line and a place (at most two pages of each line; all the naming words count here). They agree on the line on 306.

| The line | Pages read | The state took them there |
|---|---|---|
| The whole party goes ("We hire a gondola to the customs house.") | 132 | 56 |
| One hero goes, another stays | 53 | 11 |
| Nobody goes ("Ysolde preaches loudly about the sins of the customs house.") | 86 | 0 |
| The words mean a thing, or where they stand | 35 | 0 |
| The readers differ | 16 | 1 |

So the trouble is real: on 76 of 132 pages where the whole party sets out for a place the map knows, the state does not follow. It seldom mends itself: of 59 such pages with a page after them, 7 are there within two pages. (These are bots and scripts, which do not try again. It does not say that a player is stuck.)

## 2. Why not a question about the line

It failed three times for journeys (`travel.md` section 13) and three times for leaving (`where-the-line-goes.md` section 14). Nothing here asks one. `evals/roads/going-blind.json` stays unread.

## 3. Three shapes

| | What the player sees | A wrong guess costs | |
|---|---|---|---|
| A. While they write | a small "Go there" beside the quill | nothing | The line changes under it as they type. On a journey the button skips what else the words say ("pay him, then set out") |
| B. A card that stops the turn, as for the invitation | "Set out for the Old Mill?" | **one click** | wrong about 7 times in 10, so no |
| **C. Under the page** | a quiet line, when the page has ended and they are not there | nothing | the player has waited for one page that did not go |

C is the best of the three. The page is told first, so nothing in the player's words is lost, and the offer is silent when the page did go.

**What C would have shown,** over all 11,145 pages. The readers' answer about a line is carried to its other pages.

| Rule | Offers | In 100 pages | The whole party set out | Of those read, the page has them on the way or not gone |
|---|---|---|---|---|
| Whole name | 245 | 2.2 | 73 (30%) | 30 of 64 |
| and not where they stand or stood | 223 | 2.0 | 62 (28%) | 28 of 54 |
| **and only places they have been to** | 53 | 0.5 | 20 (38%) | 11 of 20 |

On the rest of the last column the readers differ, or the page tells of the party *at* the place and only the state is behind. There a press would buy a second arrival. That fault is `state-place.md`'s, and no offer mends it.

**Limits, and they are large.**

- **The case the ticket is about is hardly in the count:** 2 of the 223 offers are journeys. Most saved stories are towns and caves where all is next door.
- Ryan's own saved stories: 148 turns, none names an offered place by its whole name.
- Most departures go to a place that is not on the map (40 of 50 in #435's chance draw). No offer reaches those.
- The readers are two models, and the rules were chosen on these pages.

**So, not now.** The map's own button is a few clicks away, and it is sure. **What would open this again:** Ryan types a journey to a place he has been to and the page does not go; or stories with roads show it on 1 page in 100.

## 4. If it is wanted: the smallest form

```
  ...drawing the eye away from the lifeless fisherman.
  ─────────────────────────────────────────────────────
  On the map: Cliff Foot                  Go back there
                            8
```

A line of small text and a link, not a second red seal beside "Turn the page". Pictures on the real page, wide and phone, are in the notes folder (`453-offer-desktop.png`, `453-offer-phone.png`).

- **When:** the last page's typed line has the place's whole name; the party has been there; `Travel.maySetOut` allows it as the page ends. Never in a fight, never while "On the road to X" shows.
- **Not** the place where they stood as they wrote, nor the one they stand in, nor one that this is the inside or edge of (`Slug.samePlace`, `isInsideOf`, `isEdgeOf`).
- **Two places named:** no offer. It happens on 3 of the 53 pages.
- **A press** is the map's own press, with its "Before you leave" leaf where the place has one.
- **It goes** with the next page. No clock, no reminder, nothing stored.
- **Where:** one pure function in Core beside `maySetOut`, one field in `StoryView` beside `Going`, one line in `pages.ts` beside `goingOn`. No prompt changes, no cassette, no GPU, no switch.

## 5. Marks, fixed now, before any build

Replay by the built rule, no model, over runs saved after 27 December (this page's runs are spent): at least 3,000 typed pages. Two blind readers with the same `reader.md`.

| # | Mark | Needed |
|---|---|---|
| M1 | Offers | at most 1 in 100 typed pages |
| M2 | Offers under a line where both readers say the whole party goes | at least 35 in 100, on at least 20 offers |
| M3 | Of those, the page has them on the way or not gone | at least half |
| M4 | Offers for a place the map bars, the place they are in, in a fight, or on the road | 0 |
| M5 | Unit tests: each border of section 4, a far place among them | all pass |
| M6 | Browser tests: the line shows, a press goes there, the leaf comes first, it is gone after the next page, phone width | all pass |

If M2 or M3 fails, it comes out again. With fewer than 20 offers M2 and M3 are not decided, and that is said.
