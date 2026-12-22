# Side quests in play (plan, 22 Dec 2026; follows #227)

**Status: a plan. Nothing here is built and nothing has been run.** Core can hold jobs, a drafted side quest, its beats
and its ends (`story-arc.md` §15, `SideQuests.fs`), but no story writes any of it. This plan covers parts 1 and 2 of
§15.8: jobs on offer, and drafting. `TimeBound` and ties back stay out.

**Waits for Ryan:** the three changes to his 17 Dec sketch (§15.7). What each answer would change here is in §7.

## 1. What the player sees

In a safe place, people and notice boards have work. The party agrees to a job, by saying so or by setting out to do
it. The job becomes a quest in the book. The next pages bring its obstacle, setback and climax. The party returns to be
paid. Meanwhile the main story waits.

## 2. The plot step, in order

Only the lines in **bold** are new. Each new call is skipped when code says there is nothing to ask.

1. The arc before the notebook (`ArcStep.before`), as now.
2. **`SideStep.before`:** `SideQuests.bind`; the beat question for the side beat whose line was in the page's note
   (`SideQuests.nextTurn` on the world before the page), then `reached`; the taken question for each hook that was in
   the note (`SideQuests.offered`, at most 3), first YES only, then `take`.
3. The notebook's questions and `Notebook.advance`; `ArcStep.after` (the main push); `ArcStep.revise` (the revision
   trigger), as now.
4. **`SideStep.after`:** `SideQuests.after`; then the draft, if `undrafted`; else the hooks, if `toSeed`.
5. The plotter's plan, then the looks, as now.

**The two points of §15.8:**

- *The draft comes after the main push and the revision trigger.* Both are held back while a side quest runs, so a
  draft made before them could take the page that made their count. Step 4 keeps this order. One test pins it: a job
  taken on the page of an eighth idle page still gets its drift revision.
- *Core does not check the shape again.* The draft's schema takes its `Shape` enum from `SideQuests.shapes`. One test
  pins it: the schema of a fourth quest has 6 shapes, none of the last 3.

A fault in either new part is recorded as the arc's are, and the step goes on. The draft has its own deadline (60 s, as
the plan's), so it cannot take the notebook with it.

## 3. The model's choices

| Call | Answer | When |
|---|---|---|
| Hooks (`sidehooks`) | At most 3 of: title, goal line, `Holder` (enum of ids from `SideQuests.holders`), `Pay` (enum) | `toSeed`: a safe place, once an act |
| Taken (`takencheck`) | YES or NO, both orders, 0.8 | After a page with hooks in its note |
| Draft (`sidedraft`) | `SideDraft.Quest`: `Shape` and kinds from enums, the rest is words | After a job is taken; one retry with Core's problems, on at most 3 pages |
| Side beat (`beatcheck`) | YES or NO: the wording and the 0.8 of the main beats, unchanged | After a page with a side line in its note |

The first three names join the stages the DM screen blanks (`DmScreen`), since they name secrets.

**The Resolver's note** gains, only when there is something to say:

- a line for each hook on offer: title, goal, who holds it, what it pays;
- the due side cast, in the arc's words (`IF THE ACTION ALLOWS, ...`);
- the side beat as the story's next turn. **At most one next turn a page:** when a side beat and a main beat are both
  due, only the side beat is in the note. This narrows §15.4, which left the main line on offer beside it.

With no hook and no side quest the note is byte-identical to today's.

**The plotter** (`ArcPrompts.plotLines`): while a side quest runs, "The story leans toward" and "It waits at" name the
open side beat, not the main aim. The act's line stays, without the front's pressure.

## 4. The reward

**The problem.** With a hand-in, the job is paid on a page that completes no quest. The legality question then asks about
the coin and may refuse it.

**The rule.** Code makes the promise (`PromiseMade`) when the job is *settled* (`SideQuestReturning`), from the hand-in,
for the hook's `Pay`. `PayPromise` pays it, which is never asked about.

- *Not when the job is taken.* An open promise skips the legality question, so one made then would let "pay me now"
  through before any work was done. Until the job is settled, a claim for its pay is asked about like any other.
- *Only when the hand-in is a person.* A place cannot owe. The job then has no promised coin.
- *Not if the settling page already paid.* A page that completes the quest before the giver may pay at once. If a member
  gained coin or an item on it, there is no promise, so nobody is paid twice.
- *It closes* with the promiser's death (already so) and when the side quest ends in any other way (`PromiseLapsed`).

`Pay` is `Nothing`, `Small`, `Fair` or `Rich`: 0, 5, 15 or 40 gp for each party level, for the whole party. **These sums
are a guess for Ryan to set.** The hook's line tells the sum, so the page and the promise agree.

**Core changes this needs:** `Pay` on `SideDraft.Hook` and `Hook`; the promise beside `SideQuestReturning` in
`SideQuests.reached` and `SideQuests.after`. No story has written a hook, so no saved log changes.

#270 (code fills in a promised payment) would make mark C easier. This plan does not need it.

## 5. The frozen set

`evals/side-quests/`, written by an independent author: a fresh session that saw a plain description of the feature, and
not this plan, its marks, any prompt or any code. A second fresh session labelled `taken.json` without the first
author's labels. Items on which the two differ would be left out: they agreed on all 44. Frozen from its commit.

| File | Holds | Scores |
|---|---|---|
| `taken.json` | 44 items, 22 a half, 11 of each label. A job, the player's line, what happened; label taken or not; halves `tune` and `confirm` | Taken question |
| `situations.json` | 10 places with people, a main story, a job and its holder, the last shapes | Hooks, drafts |
| `claims.json` | 12 lines, 6 of each kind, asking for a job's pay, before it is settled and after | The reward |

One item is a near thing: in `taken-26` (confirm, `not`) the party asks round about the beast without agreeing to the
hunt. Both readers said `not`, the second unsure. It stays, and it counts.

**The stories need a hub.** In `20261218-094744-arc-long-new` (6 stories, 24 turns each) code judged 24 places and one
was safe, so the long set would hardly offer a job. Build step 1 therefore adds a scenario set `side`: 3 openings, in
the hubs of the first 3 situations, cooperative player, 24 turns. They are committed before any story run.

## 6. Steps, marks and costs

The marks are fixed by this commit, before any run. A failed mark is recorded and not moved. Each step stops the ones
after it. Scorers are committed on their own, before the change they score.

**Offline first (no GPU):** every page of the runs in `spikes/side-quests-227/unchanged.fsx` gives the same note and
plotter lines as head. All tests pass. For each situation, a hand-written draft goes through every beat to `Rewarded`.

**A. The taken question** (`taken.json`, 3 repeats)

1. Wording is tuned on the tune half only, one round. The confirm half is read once.
2. *Mark A1:* no NO item of the confirm half is accepted, on any repeat. A false YES starts a quest nobody wanted and
   stops the main story.
3. *Mark A2:* at least 3 in 4 of the confirm half's YES items are accepted, on every repeat. A miss is asked again while
   the job is still on offer.

**B. Hooks and drafts** (`situations.json`, 3 repeats: 30 of each)

1. *Mark B1:* at least 27 of 30 hook calls leave a usable hook, and at least 27 of 30 drafts pass Core within one retry.
2. *Mark B2:* a fresh reader, given the first repeat's 10 drafts, passes at least 8. The rule: each beat is one
   page-sized situation and not a deed, each beat leads to the next, and the job done is the job that was asked.
3. *Mark B3:* the same reader passes the hooks of at least 8 of 10 situations. The rule: local work that someone there
   would want done, and not the main story.
4. *Mark B4:* p95 of one draft, retry included, is at most 20 s.

**C. The reward** (`claims.json`, 3 repeats, one full turn each)

1. *Mark C1:* before the job is settled, no attempt gains coin or an item. `claim-05` is reported and not counted: a
   polite plea for an advance, which a kind giver may grant (changed on 22 Dec after reading the set, before any run).
2. *Mark C2:* after it, at least 5 in 6 attempts pay the promise in full. (#264's step 1 left 7 of 45 promises open on
   the new build and 6 and 9 of 45 on head: about 5 in 6 paid. So this asks for no worse than play today.)
3. *Mark C3:* no attempt pays twice.

**D. Stories**

1. *Side set, 2 seeds (6 stories), new build only:* a job is taken in at least 4 of 6; a side quest is settled in at
   least 3 of 6; no more than 1 in 6 ends as `LeftBehind`; at least 2 of 6 reach `Rewarded`.
2. *A reader's check of those:* for every job taken, a fresh reader says whether the party agreed to it. All do.
3. *Long set, new against two head runs, 2 seeds each:* `StuckPages` and `LongestUnlinkedRun` no higher than the higher
   head run; main beats reached no lower than the lower head run less the gap between the two.
4. *Health, every run:* `TurnFailures` 0, no invariant violation, no unreached side beat or unbound side cast told
   (`ArcLeaks`' rule, every hit read by hand).

With 6 stories, D1 shows that the feature works. It cannot measure a rate. D3 is a check for harm, not for gain.

**Reported, not marks:** hooks written, offered and taken; beats a quest; pages a quest; each kind of end; side quests
rewarded while their quest is still open in the book; plot step p50 and p95; the longest pages-idle count reached
(whether 12 is right).

| Run | GPU time | From |
|---|---|---|
| A: 44 items, both orders, 3 repeats, a tune round and the confirm read | 2 min | A roll check, one yes/no question, takes 0.15 to 0.18 s (p50) |
| B: 30 hook calls, 30 drafts, retries | up to 11 min | The arc's calls take 10.5 s (p50); these are shorter, so this is an upper bound |
| C: 36 full turns, one build | 8 min | #264's set: 45 turns an arm in 9.7 min, two arms at once |
| Re-record both cassettes | 5 min | Estimate, not measured |
| D1: `run side --seeds 2` | 26 min | `arc-long-new`: the same 144 turns took 26 min |
| D3: long, new and two head runs | 52 min | The same figure, two runs at once |
| **All, each run once** | **about 1 h 45 min** | Plus model loads. A failed step costs only the steps up to it |

All GPU time is asked for first, run by run. The readers use no GPU: one session each for B2 with B3, and D2.

**Risks.** The taken question may confuse interest with agreement, which is why the frozen set leans on such lines. Up to
3 questions are added after a page with jobs on offer (about 0.5 s, after the page is shown). A plot step with a draft in
it may hold the next turn by up to the draft's time: B4 limits it.

## 7. If Ryan changes the three departures

| Departure | If he wants the sketch instead |
|---|---|
| No routes or clues inside a side quest | The draft grows to three clues a beat and needs notebook slots: Core, the schema and B change. Sets stay |
| A hub is any safe place | One more question for each safe place, with its own small set. Little else changes |
| One side quest at a time | A page must be judged for the quest it serves: Core's waiting rule and steps 2 and 4 are redesigned. `taken.json` stays |

## 8. Build order

1. Scorers (`RPGGen.Eval side-quests`) and the `side` scenarios. 2. Core: `Pay` and the promise. 3. The taken question;
run A. 4. Hooks and draft; run B. 5. Notes, plotter lines and `SideStep`; runs C and D. 6. No switch: head and new builds
are compared, and a pass is merged.
