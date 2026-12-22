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

**Not fixed:** the 151 pages whose words name the old place. That needs either code rewriting the words or a change to
a pushed beat's note and question (a prompt change).

## Step 2 (an idea, not adopted): the clue comes to the party

**Ryan, 22 Dec (relayed by the coordinating session):** "Let's go with C for now (must be earnt) and tune through play
testing as the ai players might just be bad." The rule is not built into v2 and not run. The code is parked on
`claude/act-one-288-clue`.

**Do the bots look?** The two head runs (cooperative player-bot, `looks.fsx`): a clue was on offer on 209 of 265 turn
pages. A model reader, blind to the outcome, labelled each input.

| On a page with a clue on offer, the input | Pages | A clue was found |
|---|---|---|
| Tried to find something out (search, examine, listen, ask) | 113 | 35 (31%) |
| Did not | 96 | 22 (23%) |

So the bot does not rarely look: it looked on 54% of these pages (45 of 104 and 68 of 105). Looking found a clue less
than one time in three. It helps little over not looking, and 22 clues came on pages with no try to find anything out.
The label says only that the input tried to learn something, not that it aimed at the clue on offer, so it cannot say
what a real player would do.

### Why looking found nothing (22 Dec, the same two head runs)

The 78 pages with a clue on offer, a try to find something out and nothing found. Rolls are counted in code
(`misses.fsx`); what the player aimed at is one model reader's label (`misses-labels.txt`).

| Cause | Pages | A fault? |
|---|---|---|
| The party looked into something else | 45 | No |
| Aimed at the clue (or an open search), the looking roll failed | 16 | No |
| Aimed, the looking roll succeeded, no clue | 9 | Yes: a fair success unpaid |
| Aimed, no looking roll set (some are questions to a person) | 8 | Unclear |

- Only a looking check's own roll counts. Over all 209 offer pages a clue was found on 19 of 41 with a successful
  looking check, 9 of 53 where every looking check failed, and 29 of 115 with none. At DC 20: 0 of 13 rolls succeeded.
- The clue check is not the cause: of the pages a reader thought gave the clue, one is close on reading it.
  Readers disagreed widely on "part of the clue", so it is not used.
- The 78 pages are only 20 clues; 8 of them cover 56 pages. The same clue stays on offer until it is found.
- 41 pages had the clue's subject on the page before, and the party aimed at it on 25 (61%). On the other 37 it
  aimed on 8 (22%). One reader judged both, on misses only.
- 6 of the 20 clues are worded as hearsay ("a traveller once whispered"), 25 pages: often nothing to look at.
- **Tried and dropped:** offering every unfound clue of the secret, not only the first. On the 45 pages that looked
  elsewhere, 28 had another to offer, and it fitted what the player typed on 4.

**Proposed change (design only): keep the clue's subject in view.** The note's clue lines add: put what each clue
hangs on (the person, thing, sound or spot, or whoever could tell it) into this page's events, without telling what the
clue says. The clue is still earned. It is a prompt change. Marks, to fix before any run, on new head runs (v2 has
moved) and one new arm, about 40 minutes of GPU:

1. A blind reader finds that the next input aims at the offered clue on a higher share of pages than in both heads.
2. A reader of 20 pages: on at least 18 the page does not give the clue away before anyone looks.
3. Turn failures 0 and invariants 0.

Clues found per offer page is reported, not judged: the heads already differ by 14 points (21 of 104, 36 of 105).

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

**Clue rule** (not adopted; kept with the idea):

1. The forced clue is found on at least 70% of the arm's forced pages.
2. Beats reached exceed the better head run by more than the gap.
3. Turn failures 0 and invariants 0.
4. A fresh reader of 20 forced pages: at least 16 keep the player's action in the story.

**Noise floor, measured on 22 Dec** (`20261222-080325-288-head1`, `20261222-092249-288-head2`, built at `2d60405f`,
source as `ade5b4eb`):

| Count | head1 | head2 |
|---|---|---|
| Beats reached / acts ended | 2 / 0 | 4 / 0 |
| Brought-line pages where the beat happened | 1 of 31 | 0 of 12 |
| Beat happened on other lines | 1 of 3 | 4 of 29 |
| Turn failures / invariants | 0 / 0 | 1 / 0 (player-bot wrote nothing) |

So clue mark 2 means **more than 6 beats** (the better head's 4 plus the gap of 2).

"Most cooperative stories of 60 turns end act 1" (#288's done-when) needs a 60-turn run after that, about 2 hours.
