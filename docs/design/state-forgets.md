# A torch that burns again (#495), and somebody who left is still there (#527)

27 December, v2 `5d850e9f2`. Counts and one page with marks. No GPU used, no code changed.

**#527 is a state that never took the change. So is #495 on today's build; before 23 December the state often had it, and pages forgot it all the same.** Nothing was mended: nothing the code has tells it that somebody left, and for a torch the simple mend rests on a mark that nobody has shown to hold.
**Advice: leave both. If #495 is wanted, run step 1 of section 3 first.**

## 1. The torch (#495)

15,293 different saved pages since 17 December have a hero who holds a torch, a lantern, a lamp or a candle; 13,479 of them are outside a round of a fight. Code found 276 pages with a sentence that could tell of a light going out, and I read those sentences. A held light really goes out 35 times, in 31 stories; 4 of these are on a story's last page. I followed the other 31:

| | All | Since 24 Dec |
|---|---|---|
| **It burns again and nobody lit it** | **7** | **1**, the ticket's own case |
| A dim or dying light only | 2 | 0 |
| Somebody lights one | 8 | 1 |
| Neither, as far as I followed (1 to 11 pages) | 14 | 5 |

On 4 of the 31 a later page also snuffs the same torch a second time (1 since 24 December).

- **Rare, and in one world.** All 7 are in the Greyhollow sample. One of them, "the dying torch" on the next page, is a close call. Ryan's own stories have 218 pages with a held light, and none goes out.
- **It is mostly the beat that forgets,** 6 of 7; the storyteller follows it.

**What the state had of it, on the page where the light goes out** (a page can have two):

| | 27 times to 23 Dec | 8 times since |
|---|---|---|
| A hero is Blinded | 17 | 0 |
| A word on the place (`pitch-black`) | 12 | 2 |
| A word on a light | 1 | 0 |
| Nothing | 6 | 6 |

Since #281 (23 December) a hero's condition comes only from what code plays, so the snuffed torch blinds nobody any more. That was right: it also gave Disadvantage. But it took away most of what the state knew of the dark.
**The ticket's own case:** page 7 put `pitch-black` on the crevice. On page 8 the party went to the kitchen, and the word stayed behind. The torch had nothing.

**The dark in the state did not keep the torch out.** All three kinds stand in the request of both writers:

| Pages after a light went out | Pages | It burns again | It is snuffed a second time |
|---|---|---|---|
| The request has the dark in it | 61 | 4 | 4 |
| It has not | 76 | 3 | 0 |

It is no proof against a word on the *torch*: these say that it is dark, not that the torch is out. Only one story had such a word (a thing called "Unlit Torch", `unlit`), and there it stayed dark until somebody lit a light. One story says little.

**Lighting it again** is refused by no rule, but it is rolled: I found six failed tries, at 10 (twice) and 15 (four times), all with Disadvantage and all from before 23 December. Four had it from Frightened, which would not be there today. The ticket wants a light that the player can always light. That is a rule for Ryan to choose.

## 2. The people (#527)

`gone-people.md` counted 17 stories of 24 and 25 December. Two new blind readers read 7 whole stories of today's runs with the same brief (`hunt-bot`, `campaign-made-2`, `again-new-bell-1` to `-3`, `again-new-compass-1` and `-2`; some are builds of a branch, and four are the Drowned Bell): 247 pages, 136 with somebody beside the party. They wrote down 16 and 18 leavings, and agree on all but two.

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

**Why the mend was not simply built** ("the state says out, and the writer is told"). The telling is one line. The setting is not: only a question to the model or a net of words can say that a torch went out, and the net is not safe (below). A new line for the writers is also a prompt change, which needs a run.

**What the parked records rule out.** `who-moved.md`: asking after the beat whether somebody is here or gone found 0 or 1 of 9. `page-place.md`: a finished page asked alone put right 5 of 37, as a page seldom says what still holds. `arrives-again.md` and #499: a fact added to the request changed little.
So a torch must be asked about on the page where it goes out, never "is it burning?" on later pages, and the first thing to measure is whether a mark holds at all.

**Finding it by words is not safe.** Of the 276 pages with such a sentence most are not this: "for a heartbeat", "nearly dies", a torch on the wall, "like a snuffed candle". On many others the dark "swallows the torchlight" of a torch that burns on. A false "out" darkens an honest player's torch, which is worse than today's fault.

**Step 1: does a mark hold?** The mark is put in by hand, so no question is built yet. The torch has the word `out`, and both writers read one more line under HERE: "Hilde's Torch is out. Nobody has lit it since."
The pages: the 11 of `tally.cjs` where it burns again or is snuffed twice, each played again as a whole turn, four times on each arm (44 and 44); and 8 pages where the player lights a light, twice on each arm. I have read them all, so it is a tuning set.

| | Passes when |
|---|---|
| T1 it burns and nobody lit it, or it is snuffed again (two blind readers) | marked: at most a third of today's. Today under 8 of 44: the run cannot say, stop. That may well happen: most of these pages are from builds before #281 and #393 |
| T2 the player lights it | marked: as many pages with a light as today, at most one fewer |
| T3 | no failed turn |

About 30 GPU minutes (120 pages at 15 s, eval mode). If T1 fails, #495 is closed as not mended.

**Step 2, only then:** the ticket's closed question (BURNING, OUT, NOT SAID), on pages that name a light, in both orders; code sets the word and takes it off. Its marks stand in the ticket: 40 labelled pages, no false OUT, 16 of 20 found. I have read every such page that is saved, so this set must be played fresh. The word must also come off for sure: in the one story that had `unlit`, it was still there 19 pages after a light was lit.

**Why I would not run it now:** 7 pages in 13,479, 1 since 24 December, against a question on every page that names a light.

## 4. Limits

- The torches were found by a net of words and judged by me alone, not blind. Lights that go out in other words are missed, so 35 is the least.
- 1,222 of 48,916 saved rows are left out: this build cannot read them, or they stand after such a page.
- The two groups of the last table are not alike: they come from different stories and scenes, and a place's word stays behind when the party moves on.
- The players are nearly all scripts and bots. The readers of #527 are models of one kind, and saw the log's list.
- **Seen once, no ticket:** in `20261227-213152-again-new-compass-2`, page 32, a wounded man dies on the page; the log keeps him alive to the end, while the party searches and hides the body. It is the page-and-log gap again, this time for a death.

Scripts: `spikes/state-forgets-27dec/` (`count.fsx`, `show.cjs`, `follow.cjs`, `tally.cjs`, `shown.fsx`, `blinded.fsx`, `tries.cjs`, `packets.fsx`).
