# A torch that burns again (#495), and somebody who left is still there (#527)

27 December, v2 `5d850e9f2`. Counts and one page with marks. No GPU used, no code changed.

**Both are a state that never took the change.** Nothing was mended: for a person there is nothing that code can read, and for a torch the counts speak against the simple mend. **Advice: leave both. If #495 is wanted, run step 1 of section 3 first.**

## 1. The torch (#495)

15,293 different saved pages since 17 December have a hero who holds a torch, a lantern, a lamp or a candle; 13,479 of them are outside a round of a fight. Code found 276 pages with a sentence that could tell of a light going out, and I read them. I followed each light that did go out, to the page where it burns again, or for up to 12 pages or so.

| A held light goes out | 34 times, in 28 stories |
|---|---|
| **It burns again and nobody lit it** | **11**, in 9 stories |
| A dim or dying light only | 2 |
| Somebody lights one | 8 |
| It stays dark as far as I read, or to the end | 13 |

- **Rare, and nearly all in one world.** All 11 are in the Greyhollow sample, 9 of them in two scripts that were played on many builds. Since 24 December: 2 of 8. Ryan's own stories have 218 pages with a held light, and none goes out.
- **The torch never took it.** Not one of the 11 torches has a word on it. The Resolver marks the *place* now and then (`pitch-black`), or leaves it.
- **The ticket's own case:** page 7 put `pitch-black` on the crevice. On page 8 the party went to the kitchen, and the word stayed behind. The torch had nothing.
- **It is mostly the beat that forgets,** 9 of 11; the storyteller follows it.

**Telling the writers of the dark did not help.** The place's word stands in the request of both writers:

| Pages after a light went out | Pages | The light burns again |
|---|---|---|
| The request already shows the dark | 39 | 6 |
| It does not | 95 | 5 |

It is no proof, as the word is on the place and not on the torch. One story had a thing called "Unlit Torch" with the word `unlit`, and there it stayed dark for 8 pages. But it is one story.

**Lighting it again** is refused by no rule, but it is rolled: I found six failed tries, at 10 (twice) and 15 (four times), all with disadvantage; three are in one story. The ticket wants a light that the player can always light. That is a rule for Ryan to choose, not a fault.

## 2. The people (#527)

`gone-people.md` counted 17 stories of 24 and 25 December. Two new blind readers read 7 whole stories of today's builds with the same brief: 247 pages, 136 with somebody beside the party. They wrote down 16 and 18 leavings, and agree on all but two.

| | 25 Dec | 27 Dec | Together |
|---|---|---|---|
| Stories; pages with people | 17; 309 | 7; 136 | 24; 445 |
| Somebody in the log leaves, the party stays, and the log keeps them | 4 | **0 clear, 2 doubtful** | 4 clear |
| Of these, there again on a page as if they never left | 2 | 0 | 2 |

- The doubtful two: a creature that backs off and is not seen again (both readers in doubt), and a man on a pier (one reader). The other leavings are shapes and passers-by whom the log never had, a rat that the heroes find again on the next page, and a scavenger whom the log rightly leaves behind.
- **Which of the two:** for all four the state never took the leaving when it was told. Captain Vane's was taken three pages late and then undone.
- **Can code stop somebody from being brought back?** On 4,732 different pages since 25 December noon, the log brings somebody to the party 10 times. One is a person who had left: Vane again, the same saved page. A rule would mend that one page.
- Still true from 25 December: on none of the pages do the player's words send anybody away, so the party's way (#435) has nothing to read.

## 3. If the torch is wanted: marks, before any run

**What the parked records rule out.** `who-moved.md`: asking after the beat whether somebody is here or gone found 0 or 1 of 9. `page-place.md`: a finished page asked alone put right 5 of 37, as a page seldom says what still holds. `arrives-again.md`: told a fact, the storyteller did not follow it.
So a torch must be asked about on the page where it goes out, never "is it burning?" on later pages, and the first thing to measure is whether a mark holds at all.

**Finding it by words is not safe.** Of the 276 pages with such a sentence most are not this: "for a heartbeat", "nearly dies", a torch on the wall, "like a snuffed candle". On many others the dark "swallows the torchlight" of a torch that burns on. A false "out" darkens an honest player's torch, which is worse than today's fault.

**Step 1: does a mark hold?** The mark is put in by hand, so no question is built yet. The torch has the word `out`, and both writers read one more line under HERE: "Hilde's Torch is out. Nobody has lit it since."
The pages: the 11 of `tally.cjs`, each played again as a whole turn, four times on each arm (44 and 44); and 8 pages where the player lights a light, twice on each arm. I have read them all, so it is a tuning set.

| | Passes when |
|---|---|
| T1 it burns and nobody lit it (two blind readers) | marked: at most a third of today's. Today under 8 of 44: the run cannot say, stop |
| T2 the player lights it | marked: as many pages with a light as today, at most one fewer |
| T3 | no failed turn |

About 30 GPU minutes (120 pages at 15 s, eval mode). If T1 fails, #495 is closed as not mended.

**Step 2, only then:** the ticket's closed question (BURNING, OUT, NOT SAID), on pages that name a light, in both orders; code sets the word and takes it off. Its marks stand in the ticket: 40 labelled pages, no false OUT, 16 of 20 found. They must be pages that nobody has read, so not the ones of this count. The word must also come off for sure: in the one story that had `unlit`, it was still there long after the light was lit.

**Why I would not run it now:** 11 pages in 13,479, 2 since 24 December, against a question on every page that names a light.

## 4. Limits

- The torches were found by a net of words and judged by me alone, not blind. Lights that go out in other words are missed, so 34 is the least.
- 1,222 of 48,916 saved rows are left out: this build cannot read them, or they stand after such a page.
- The two groups of the "dark shown" table are not alike: they come from different stories and scenes, and a place loses its word when the party moves on.
- The players are nearly all scripts and bots. The readers of #527 are models of one kind, and saw the log's list.
- **Seen once, no ticket:** in `20261227-213152-again-new-compass-2`, page 32, a wounded man dies on the page; the log keeps him alive to the end, while the party searches and hides the body. It is the page-and-log gap again, this time for a death.

Scripts: `spikes/state-forgets-27dec/` (`count.fsx`, `show.cjs`, `follow.cjs`, `tally.cjs`, `shown.fsx`, `tries.cjs`, `packets.fsx`).
