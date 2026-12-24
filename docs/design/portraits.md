# Portraits with weapons put away, grown small people, and changing places (#376, #377, #378)

24 Dec 2026. Taken out of the design of #371 (branch `claude/pictures-act-371-f1e670`, `picture-moment.md` there), so that it can land without the new shot line. The
faults and their numbers are in `picture-reading.md`.

## 1. What changes

- **Weapons (#376).** Every page copies its portraits, faults too. The portrait's prompt says that the hands are empty and open (not "both": a one-armed smith has one), and any weapon is whole, sheathed or hung at the
  belt or on the back. A wolf is told of neither.
- **A second portrait (#376).** Gemma looks at each new portrait and answers one closed question, in both orders: are both hands empty? If not, the portrait is drawn once more with
  another seed, from the words already read, and the second is kept. No answer, or a failed second drawing, keeps the first.
- **Grown small people (#377).** `lead` says "a grown woman, a halfling" for a halfling or gnome who is not a child (`Portraits.isChild`).
- **Changing places (#378).** On every odd page the portraits, and the people described with them, go in the opposite order. `Illustrate.cast` still picks who.

Portraits already drawn stay. No prompt or schema of the storyteller changes, so the cassettes replay as they are.

**The hands question passed its mark** (agree on 80%, find 2 in 3 of the full hands) before this split: two blind readers labelled 60 saved portraits and agree on 58; Gemma agrees with them on
50 of the 58 (86%) and finds all 42 full hands, but calls 8 of the 16 empty hands full. So some good portraits are drawn twice for nothing. `spikes/hands-371`; a look takes .72 s.

## 2. Marks, fixed before any drawing

**Arms.** Head is v2 1d8317b0. New is this branch. Same seeds, the shots of v2. All drawn by `images draw`, that is by `Illustrate.page`, as in play.

**Portraits.** The openings of `bell-canals`, `compass-shore` and `greyhollow-descent` (six heroes) with four seeds (`--reseed s1` to `s4`), in both arms. Mira with four more (`s5` to `s8`), new only.
`small.jsonl` with four seeds, new only, once.

**Pages.** Pages 1, 2, 5, 6, 9 and 10 of the 8 stories in `setting.jsonl`: 48 pairs. Half are odd.

Two blind Claude readers for each pack, with the sheet of #369 (`spikes/picture-reading/sheet.md`); the pictures of the two arms are mixed and carry no name of an arm.

| # | Mark | Needs |
|---|---|---|
| 1 | Portraits, 24 in each arm: `held` marked 1 or 2 by either reader | at most half of head's |
| 2 | The same portraits: things in the look that are not drawn, both readers added | at most 2 more than head |
| 3 | Mira, 8 seeds: both readers say a grown woman | at least 6 of 8 |
| 4 | The gnome woman and the halfling man, 4 seeds each: both readers say grown | at least 6 of 8 |
| 5 | Pages: `held` marked 2, both readers added | fewer than head |
| 6 | Odd pages where both arms show two heroes: the two stand the other way round from head | at least half |
| 7 | Every other fault class of the sheet, and `good`, page by page | not worse (one-sided sign test, 5%) |
| 8 | Memory while Gemma looks at a portrait and FLUX is loaded | aim 30.5 GB, never over 31.5 |

- **If 1 or 2 fails,** #376 stays out. **If 5 fails,** it is told to the coordinator: whole portraits that do not help the pages are not worth a second drawing.
- **If 3 fails,** two other wordings are drawn for Mira with the same 8 seeds, in this order, and the first that passes is kept: "an adult woman of about thirty, a halfling, with a grown
  woman's face and proportions"; the same with "short" for "a halfling". Mark 4 is then drawn with the one kept, so `small.jsonl` is drawn only once mark 3 is known.
- **If 6 fails,** #378 comes out.
- **On 7:** twelve classes at 5% give a false alarm often. A class that fails is drawn again in both arms with other seeds, and fails for good only if it is worse there too.
- Reported, not marked: how many portraits were drawn twice (`portrait-<id>-again` in the timings), and the seconds a new portrait takes.

## 2b. In the slot, 24 Dec: #376 fails, and what is drawn after it (written before those drawings)

- **Mark 1 fails.** `held` is marked on 24 of 24 new portraits and on 16 of 24 of head's; a 2 on 23 and 9. FLUX adds weapons nobody asked for. So #376 stays out: the prompt's words
  and the second drawing.
- **Mark 3 fails for the first wording:** 1 of 8 is grown to both readers.
- So nothing more is drawn with #376 in it. Mira's two other wordings, the small people and the new arm of the 48 pages are drawn with #377 and #378 alone. Head's arm stands. Seeds, pages and
  marks 3 to 7 are unchanged. If no wording passes mark 3, #377 stays out too, and the pages test #378 alone.

## 3. ComfyUI time

From #373's 180 pages (7.2 s a page, everything in; a portrait 2.3 s).

| Drawn | Pictures | Minutes |
|---|---|---|
| Openings with their portraits, 12 stories in each arm | 24 pages, 48 portraits | 6 |
| Mira's four more seeds, and the small people | 8 pages, 16 portraits | 2 |
| 48 pages in each arm, with their portraits | 96 pages, 32 portraits | 13 |
| Start, warm-up, stop | | 3 |
| **Booked** | | **25** |
| Held back: Mira's two other wordings (mark 3) | 16 pages, 32 portraits | 5 |
| Held back: one class of mark 7 on other seeds | 96 pages | 13 |
