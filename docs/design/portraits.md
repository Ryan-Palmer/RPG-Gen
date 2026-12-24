# Portraits with weapons put away, grown small people, and changing places (#376, #377, #378)

24 Dec 2026. **Nothing of this is built. #376 and #377 failed their marks (section 2c), and #378 its extra check (section 2d).** Taken out of the design of #371 (branch `claude/pictures-act-371-f1e670`, `picture-moment.md` there), so that it can land without the new shot line. The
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

## 2c. Results (24 Dec)

| # | Mark | Result |
|---|---|---|
| 1 | `held` on portraits, at most half of head's | 24 of 24, head 16 of 24: **fails** |
| 2 | Things in the look not drawn | 8, head 9: passes |
| 3 | Mira is grown, 6 of 8 | 1 of 8 with the first wording (drawn with #376's words), 1 and 5 of 8 with the others (without): **fails** |
| 4 | The gnome woman and the halfling man | not drawn, no wording to test; `small.jsonl` is unspent |
| 5 | `held` 2s on pages | not asked: #376 is out |
| 6 | The heroes stand the other way round | 10 of 13 pages: **passes** |
| 7 | No other class worse | none (lowest p .11): **passes** |
| 8 | Memory | 26,469 MiB at most, Gemma's looks included: passes |

**Only #378 went on, to one more check (section 2d), which it failed.** Its arm was drawn with head's portraits: all 22 portraits and all 24 even pages are the same to the pixel as head's, so the pairs judge #378 alone. 8 of the 24 odd pages
show one person and are the same too, so 16 pairs decide.

**What to watch in #378.** `moment` is worse on 5 pages and better on 1 (p .11), and `good` worse on 6 and better on 3. On two or three of these pages the other hero does the act: Pip takes
Hilde's shard, and Pip lifts Hilde's helm. 16 pairs cannot show a small harm, so this passes and does not prove that there is none.

**#376, weapon faults by kind** (24 portraits in each arm; one can have several; grouped by me from the readers' notes):

| Kind | Head | New |
|---|---|---|
| A weapon, hilt or haft that nobody asked for | 3 | 22 |
| Wrong shape: a mace like a rod or a sword, a forked bow, a hammer with two heads | 7 | 8 |
| Bare, floating, or hung from nothing | 4 | 7 |
| Gripped by the blade or the guard | 3 | 0 |
| Small: a loose strap, marks on the hammer, the mace in the hand and not at the hip | 4 | 0 |

The words did empty the hands, but "any weapon ... at the belt or on the back" was read as an order for more weapons. The second drawing was used on 13 of 32 portraits: Bram 8 of 8 and Hilde 4 of 4, who have a
shield in their look, and it did not empty Bram's hands. A look took under a second.

**Head's own rate is not worth more work.** 9 of 24 portraits have a fault a reader sees unasked, nearly all of them Pip (sword, bow and map case in one look) and Ysolde (a mace). But the readers like head's portraits
(4.15 of 5; new 3.54), and on the 24 odd pages only 4 of 48 marks for `held` are a 2. The model does not know a mace, and more words made it worse. If it is ever tried again, try
fewer things in a look, not more words about them.

**#377.** The third wording makes her a grown woman more often (5 of 8) by losing the halfling: both readers see one of a small people in 1 of 8, against 6 of 8 with the second.

## 2d. One more check of #378 (24 Dec, fixed before any drawing; the coordinator's mark)

`moment` leaned the wrong way, and on some pages the act went to the other hero. So pages 3, 7 and 11 of the 8 stories are drawn in both arms: 24 new pairs, the same seeds in both. New is this branch;
head is the v2 commit it stands on. Two blind readers with `sheet-check.md`, which has one key more: `actor`, the act is done by, or done to, the wrong one of the people.

- **The mark.** A page's value is `moment` plus `actor`, both readers added. Over the new pairs whose pictures differ: pages worse in new are at most pages better in new, plus 1.
- If fewer than 12 of the 24 pairs differ, the run says too little: that is the result, and not a pass (the coordinator, before any drawing).
- The first 16 pairs are reported beside it and not pooled. They were read without `actor`, so only their `moment` is.
- If it fails, #378 is not built, and the change of places goes to the shot line of #371, which knows who does what.
- `spikes/portraits-376/check.mjs` scores it.

**Result: it fails.** All 24 pairs differ. New is worse on 7 pages and better on 2; the mark allowed 3. The first 16 pairs, `moment` alone: worse on 5, better on 1.

| New pairs | Worse | Better |
|---|---|---|
| `moment` + `actor` (the mark) | 7 | 2 |
| `moment` alone | 6 | 2 |
| `actor` alone | 3 | 2 |

The worst pages swap the heroes: Hilde walks ahead and Pip stays behind with her hammer (`greyhollow-descent` 7), and Hilde reads the map that is Pip's work (`greyhollow-descent` 11). Head has the same fault, on fewer
pages: Hilde rides in Pip's cart (`greyhollow-trouble` 7), and there the new order put it right. Runs `20261224-084111-378-check-head` and `20261224-084403-378-check-new`; 5 min 53 s, 26,388 MiB at most.

**A hint, found after the marks were read, so not a result.** The order of the portraits seems to say who acts. In the pairs of both rounds where one arm is better, that arm is the one whose first portrait is the person the shot
line names first in 11 of 15 (6 of 9 new, 5 of 6 old; `first.cjs`). So the order should follow the shot line and not the page number. It needs its own mark and new pages.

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
