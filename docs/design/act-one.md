# Act 1 rarely ends (#288)

All figures are offline counts over the saved eval stories (`spikes/act-one-288/`, no model).

## Step 1: what the "needs a place the party is not in" pages are

289 act 1 pages of the long stories (40 pages or more). Core does not insist on the place: a pushed beat's line is
offered wherever the party stands (`StoryArc.nextTurn`). The place is in the beat's words, which go verbatim into the
Resolver's note and the beat question, and the question asks for "the same thing, in the same place".

| Pages | Cause |
|---|---|
| 151 | The words name the old place |
| 107 | The words carry a key (`[k5]`, `[the-descent]`), mostly from the reviser |
| 20 | The party is in a part of the place (Fish Market Alley) |
| 8 | A needed place was never made |
| 3 | A second place of the same name |

**Fixed:** the keys. `StoryArc.unkey` names them as the arc's words are kept (drafts and edits). No prompt changed, and
nothing reads a key back out of those words, so it adds no new ready page and Core's rules count nothing they did not.

**Replay** (all 487 saved stories with an arc; no model): the line changes on 156 of 1,740 pages that had one (16
stories). A beat happened on 9 of the 156 as written (6%), against 123 of the other 1,584 (8%). With all it needs
present: 2 of 19 changed pages, 54 of 646 unchanged. So there is **no evidence that the keys caused the stall**; the
fix is hygiene, worth a few beats at most. A replay cannot show what the model would have written or judged with the
names. Stories already saved keep their keys.

**Old-place pages** (`claude/act-one-288-place`, not yet run): a brought beat's note, beat question and its system
prompt say it happens wherever the party is now. Code does not rewrite the model's words. Other beats' prompts are
byte-identical, and both cassettes replay unchanged. Judged by the marks below.

### Old place: result (22 Dec)

Runs `20261222-080325-288-head1`, `20261222-092249-288-head2`, `20261222-095902-288-place`; counts from
`marks.fsx`. **The arm does not pass: mark 3 fails.**

| Measure | head1 | head2 | place |
|---|---|---|---|
| Brought-line pages where the beat happened | 1 of 31 | 0 of 12 | 4 of 31 |
| Beats reached | 2 | 4 | 4 |
| Beats happened on other lines | 1 of 3 | 4 of 29 | 0 of 13 |
| Turn failures / invariants | 0 / 0 | 1 / 0 (player-bot wrote nothing) | 0 / 0 |
| Brought-line pages whose words name another known place | 27 | 12 | 9 |
| Beat happened on those | 1 | 0 | 1 |

1. Above both head shares, on 31 pages: **pass** (on small counts).
2. Beats not below the lower head run: **pass**.
3. A fresh reader, blind to the arm, says 2 of the 4 counted pages show the whole event: **fail** (8 in 10 needed). One
   lacks the people's words about the sound; one lacks the dye stain.
4. Failures 0, invariants 0: **pass**.

The rise in mark 1 is weak evidence for the change: 3 of the 4 hits were on beats that named the party's own place,
and the arm happened to draft far fewer beats naming another one. Where a beat named another place, 1 of 9 happened
against 1 of 39 in the heads.

**By beat.** A brought beat stays on the line until it happens, so 31 pages are only 6 beats: 4 of 6 happened in the
arm, 1 of 6 and 0 of 2 in the heads. Total beats did not move and no act ended. The 9 pages naming another place are 2
beats, so a story arm cannot judge what the change is aimed at.

**After the marks** (not a mark): a second blind reader judged all 10 counted events of the three runs, on the account
the beat check reads ("what happened") and on the page. Account: head1 2 of 2, head2 1 of 4, arm 3 of 4. Page: 2 of 2,
1 of 4, 2 of 4. So the check counts loosely with the old words too, and mark 3's failure is not evidence that the
change loosened it. One of its two misses is the Narrator's: the account had the dye stain and the page dropped it.
With 4 counted pages the mark needed all 4.

Builds: heads `2d60405f` (source as `ade5b4eb`), arm `4c28c889`; all three runs clean.

## Step 2 (design only): the clue comes to the party

Of 527 long-story act 1 pages that waited for a clue:

| Share | On the page |
|---|---|
| 65% | A clue was on offer. It was found on 79 of 347 (23%) |
| 22% | No unfound clue was within reach |
| 5% | Within reach, resting after a find |
| 5% | The secret was not in the notebook yet |

Placing clues nearer would not be enough: the model mostly does not give the clue it is offered.

**Rule.** Code counts turn pages outside safe places since the aim's last clue find (a side quest's pages do not
count, as for drift). At 2, the next page's note holds, for one unfound clue of the aim, wherever it is sited:
`THE PARTY COMES BY THIS ON THIS PAGE, however their action goes (a failed roll means at a cost): <clue>`.
Never on a page in a safe place (Ryan's rule). The clue check then marks it found as now, not code, so the story
never records a clue the reader did not get; after a "no" the line stays for the next page. The push, `stranded` and
the two-clue rule stay. The 5% with no secret in the notebook yet are not covered.

At 23% a page, a clue now takes about 4.4 offered pages. Capped at 3 it takes at most 3 and about 2.4, if the model
follows the line. That is the main unknown.

**Question for Ryan:** after two pages with no clue, may the story hand the next one to the party whatever they did?
Safe places stay untouched and there is no page limit.

## Marks (fixed on 22 Dec, before any run)

Long set, `run long --seeds 2` (6 stories, 150 pages), eval mode. Counts from `spikes/act-one-288/marks.fsx` and the
scorecard. Each change is its own arm against the same two head runs, so we know which one helped.

**Noise.** Two head runs of one frozen build of `ade5b4eb` (`288-head1`, `288-head2`). The **gap** of a count is the
difference between them; a rate is pooled over both. Nothing is judged from the heads alone. Only one saved long run
has the arc (7 beats; 2 pushes; 3 pages with a brought beat's line, none hit), so there was no floor before this.

**Old place** (a brought beat's note and question say "wherever the party is now"):

1. The share of brought-line pages where the beat happens is above both head runs' shares. With fewer than 20
   brought-line pages in the new arm, this mark is **not judged**, not passed.
2. Beats reached are not below the lower head run.
3. A fresh reader of every brought-line page counted as a happening (at most 20): at least 8 in 10 show the event.
4. Turn failures 0 and invariants 0.

**Clue rule** (only if Ryan says yes):

1. The forced clue is found on at least 70% of the arm's forced pages.
2. Beats reached exceed the better head run by more than the gap.
3. Turn failures 0 and invariants 0.
4. A fresh reader of 20 forced pages: at least 16 keep the player's action in the story.

"Most cooperative stories of 60 turns end act 1" (#288's done-when) needs a 60-turn run after that, about 2 hours.
