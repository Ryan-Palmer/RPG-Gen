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

**Fixed:** the keys. `StoryArc.unkey` names them as the arc's words are kept (drafts and edits). No prompt changed.
Replayed on all 487 saved stories with an arc: it changes the line on 156 of 1,740 pages that had one (16 stories).
A beat happened on 9 of those 156 as written (6%); with an unchanged line and all it needs present, on 54 of 646 (8%).
So 156 is the most that could now count, and the likely gain is a handful. A replay cannot show what the model would
have written, or judged, with the names. It adds no new ready page, so Core's rules count nothing they did not.
Stories already saved keep their keys.

**Not fixed:** the 151 pages whose words name the old place. That needs either code rewriting the words or a change to
a pushed beat's note and question (a prompt change).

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
The clue check then marks it found as now; if it answers no, the line stays. It replaces nothing else: the push,
`stranded` and the two-clue rule stay.

At 23% a page, a clue now takes about 4.4 offered pages. Capped at 3 it takes at most 3 and about 2.4, if the model
follows the line. That is the main unknown.

**Question for Ryan:** after two pages with no clue, may the story hand the next one to the party whatever they did?
Safe places stay untouched and there is no page limit.

**Marks, to be fixed before any run.** Long set, head against new, `run long --seeds 2`, about 35 minutes of GPU in
eval mode (step 4 of #211 took 33 minutes for such a pair):

1. The forced line's clue is found on at least 7 of 10 of its pages.
2. Beats reached, summed over the arm, is higher in new than in head.
3. Turn failures 0 and invariants 0.
4. A fresh reader of 20 forced pages: at least 16 keep the player's action in the story.

"Most cooperative stories of 60 turns end act 1" (#288's done-when) needs a 60-turn run after that, about 2 hours.
