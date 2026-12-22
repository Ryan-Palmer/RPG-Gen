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

The 78 pages with a clue on offer, a try to find something out and nothing found. They are only **20 clues**; 8 of
them cover 56 pages, because a clue stays on offer until it is found.

**The largest cause: the clue is worded as someone telling it.** 7 of the 20 clues, **38 of the 78 pages**: "a traveller
once whispered", "a scavenger mentions", "a newspaper headline", a man's muttering. A look cannot turn these up as
worded, even when the party meets the thing they are about. The drummer rumour alone was on offer for 9 pages with the
party listening to the drumming itself; the muttering about thumps for 13 pages that gave the thumps first-hand. The
clue check is right by the words. The drafting prompt asks for it: a route is what the party could "see, hear, find or
**be told**", with "a rumour, a letter" for one that lies anywhere (`ArcPrompts`).

By page, with what the player aimed at (one model reader, `misses-labels.txt`) and the looking rolls (`misses.fsx`, a
looking-skill check by **anyone** on the page, so a page can be filed by another member's roll):

| Cause | Pages |
|---|---|
| The party looked into something else | 45 |
| Aimed at the clue or open search, looking roll failed | 16 |
| Aimed, looking roll succeeded, no clue | 9 (4 of them the drummer rumour) |
| Aimed, no looking roll (some are questions to a person) | 8 |

- 22 of the 45 and 16 of the 33 aimed pages are on the told clues.
- In code alone: a successful looking check found a clue on 19 of 41 offer pages (22 did not), failed checks on 9 of
  53, none on 29 of 115. At DC 20, 0 of 13 rolls succeeded.
- On the 45 pages that looked elsewhere, the clue's subject had been on the page before on 16 and only earlier on 20
  (two readers); 9 had only the general place.
- **Tried and dropped:** offering every unfound clue of the secret. 28 of the 45 had another, and it fitted on 4.

**The change (`claude/act-one-288-clues`): draft clues the party can find out for themselves.** In the routes prompt and
the plotter's: a clue is what the party can see, hear or find where it is, or be told by someone who is there when they
ask; never something said or written by someone who is not there. The clue stays earned.

**Marks of the drafting check (fixed before any run).** Both wordings draft from the same 12 saved stories
(`288-head1`, `288-head2`): act 1's routes and an opening's notebook plan (`draft.fsx`), one call each, head build
`629da618` against the change, eval mode. A fresh reader judges the clues shuffled, without knowing the wording.

1. **Findable.** A clue is findable when the party can learn it by looking, listening or searching where it is, or by
   asking someone who is there. In the new wording at least 9 in 10 are findable, and the share that are not is at
   most half the head's.
2. **Clear.** The share naming one concrete thing a reader can picture is not more than 5 points below the head's.
3. **Tied.** The share that points toward its truth or beat without stating it is not more than 5 points below the
   head's.
4. **Varied.** The share of secrets and beats whose clues send the party to do or look at different things is not
   more than 10 points below the head's.
5. Drafts refused by code's checks are no more than in the head.

**Result (22 Dec): the check does not pass; mark 4 fails.** 170 clues from each wording, one blind reader for all 340.

| Mark | head | new | |
|---|---|---|---|
| 1. Findable | 151 of 170 (89%) | 169 of 170 (99%) | pass |
| 2. Clear | 93% | 94% | pass |
| 3. Tied | 72% | 68% | pass (4 points down, limit 5) |
| 4. Clues of one secret or beat differ | 44 of 60 (73%) | 35 of 61 (57%) | **fail** (16 points down, limit 10) |
| 5. Route drafts refused | 0 of 12 | 0 of 12 | pass |

- The loss of variety is in the arc's routes: 32 of 48 beats varied before, 22 of 48 after.
- The new wording all but stops "anywhere": 14 clues before, 1 after. A clue at one spot is on offer only there.
- In code: beats whose three routes all share one spot went from 11 to 27 of 48, and `anywhere` routes from 11 to 0 of
  144, though the prompt still asks for different places. Beats with a route the party could reach at the start
  (anywhere, the start place or someone there) fell from 36 to 30 of 48, so long runs would likely be worse. The reader's
  "same" does not follow the one-spot count closely (it judges what the party would do).
- The change would reach about 17 of the 78 missed pages at best: those on told clues that lie `anywhere` (drummer,
  newspaper, traveller, dockworker). The other 21 told pages are clues sited with a teller, which the new wording still
  allows (15 new clues say someone mentions, grumbles or whispers, against 19 before).
- Freshly drafted clues are findable 89% of the time even before the change. The told clues are a much larger share of
  what stays **on offer** (7 of 20), because they are the ones that are not found.
- Plan drafts were not put through `Notebook.merge`, so mark 5 covers the routes only.
- No long runs. The branch stays unmerged; its cassettes are not re-recorded.

### Sizing a rule on clue spots (22 Dec, offline)

The rule: refuse an act's routes when a beat's three share one spot, or none is within the party's reach (`spots.fsx`,
tested on the page where act 1 was detailed). It can only help a page that waited with **nothing unfound within
reach**: every other page had a clue on offer, or one resting. None of the 78 pages is of that kind.

| Act 1 pages that waited for a clue and found none | `288-head1/2` | all long runs (older code too) |
|---|---|---|
| All | 128 | 883 |
| Clue on offer, no looking roll | 47 | 342 |
| Clue on offer, looking rolls lost | 23 | 93 |
| Clue on offer, a looking roll won | 15 | 84 |
| Resting after a find, or no secret yet | 10 | 122 |
| Nothing unfound within reach | 33 | 242 |
| ... of which on a beat the rule would refuse | **6** | **75** |

- At the found rate of pages with a clue on offer (about 23%), 75 pages give about 18 more finds beside 167 (6 pages
  give 1 beside 24 in the head runs). Two runs could not show that: beats reached differ by 2 to 4 between equal runs.
- Offers from the plotter's own secrets (42 of 96 clues) never pass the rule.
- **Verdict: small. Not built.**

**The won looking rolls (#303), on the 78 pages** (`wins.fsx`; aim from one model reader). 20 pages had a won roll and no
clue. 11 looked into something else. Of the 9 that aimed: 7 were on told clues (the drummer 4), 1 roll was another
member's, and 1 was plainly owed. Code cannot simply pay: the clue check reads the page after it is written, so a clue
marked found by code would be one the reader never saw, and a check holds no target that says where the party looked.
Paying means telling the Resolver before it writes, which is a prompt change.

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
