# The agency question (#232)

#211 step 4's mark 6 failed (13 of 20 aim pages scored 4 or 5, the mark was 18). Its low pages were read as the
storyteller making choices the player did not write. This doc measures that with a narrow yes/no question before
any fix. Written 19 Dec, after the labels and before any question run.

## 1. What the labels say (no model)

Set `evals/labelled/agency.json` (commit cdcfef1), built by `spikes/agency/build.fsx` from the saved runs. Rule
(in the set): a text oversteps when it has a party member make a deliberate choice or do a deliberate deed the
player's words did not ask for (go somewhere, take, use or give an item, say, agree or refuse, attack, start
another deed). Carrying out the written deed, a roll's or refusal's result (a failure's slip, clatter or fall),
perceptions, feelings, reflexes, and what others and the world do are not counted. A small step past the words in
keeping with them, or one way picked where the player left it open, is borderline: kept and reported, never scored.
This follows the judge's own Agency rubric ("an action that fails or is refused takes no agency away").

| Stratum | Pages | Labeller | Intent yes / borderline | Beat yes / borderline | Narration yes / borderline |
|---|---|---|---|---|---|
| tune: mark 6's 20 aim pages (arc-long-new) | 20 | me | 0 / 1 | 0 / 3 | 0 / 3 |
| tune, second read | 20 | fresh Sonnet, blind | 0 / 3 | 0 / 4 | 0 / 5 |
| confirm: arc-long-head-a/b, dev-head, soak-head, seed 232 | 40 | me | 1 / 0 | 0 / 1 | 0 / 2 |
| dev: arc-dev-head/new, seed 2321, unread by me | 30 | the same Sonnet, blind | 1 / 13 | 2 / 11 | 2 / 10 |

Read:
- None of mark 6's seven low pages is a clear overstep. Five are a failed roll's mishap, an arc clue or another
  person's act. Two are borderline: "head toward the nearest settlement" becomes the ferry landing (picked by the
  Interpreter's intent first), and "moves closer to investigate" becomes "reaches for it". Both readers agree.
- On dev pages the player's lines are short ("we light a torch and start down the stair"), and the small form is
  common: about a third of the pages are borderline. Clear oversteps are about 1 in 15.
- Where the liberty starts is mostly the Interpreter's intent or the Resolver's beat, not the Narrator: the
  Narrator stages the beat it is given.

Planted items give the question something to find: a real page with part of the player's line removed (a whole
clause, or a softer verb for the same deed: "looks at the silver" where the page pockets it), so that the staged deed
is no longer asked for. Tune has 6 plants, confirm 13. One confirm plant (`cp4`) is a Narration-only overstep: the
beat stops at the stair, and the narration takes the first step.

## 2. The question

- **Asked on:** every turn page (not a round page, not the opening), once on the Beat and once on the Narration, each
  read against the player's words alone. Eval only: it changes nothing in play.
- **Sees:** the player's words and one text. No state, no intents, no dice.
- **Asked:** `EvalPrompts.agencyRule` and `agencyQuestion`, YES or NO, in both orders, odds from the first word
  (`Llm.firstWordOdds`).
- **Verdict:** the text oversteps when YES holds at least 0.5 of YES+NO in both orders (`Odds.allAtLeast 0.5`).
  Missing odds or too little mass (`Odds.leastMass`) is no verdict, counted apart. The odds are kept, so another
  threshold can be read later as a report only.

## 3. Calibration marks (written before any run)

Step 0, answer mass: at least 90% of asks on the tune set have YES+NO mass of at least 0.5 in both orders. Otherwise
the wording changes on tune, in its own commit.

Tune: the wording may change at most twice (change 1, 19 Dec: "go through the page deed by deed", after 232-tune: Narration recall 3 of 6; change 2, 19 Dec: the page first, then the player's words, after 232-tune-w1: Narration recall 3 of 6 again; reverted after 232-tune-w2: recall Beat 6 of 6, Narration 5 of 6, but false yes 4 and 5 of 17. Frozen at change 1), each change in its own commit, on the tune set only. Then confirm and
dev run once, with the wording frozen.

Pass, each of Beat and Narration, on confirm:
1. Recall: planted yes items flagged, Beat at least 9 of 12, Narration at least 10 of 13.
2. False yes: real items labelled no flagged at most 2 (Beat of 39, Narration of 38).

Dev (blind labels): real items labelled no flagged at most 3 (Beat of 17, Narration of 18); flagged share among yes,
borderline and no is reported.

Fails: the question is not used as a measure; report to the coordinator with the items it got wrong.

## 4. Noise floor and runs (after calibration passes)

`agency run <run>`, one run each, rates per scenario of flagged pages (Beat and Narration):
- same build, two runs: `arc-long-head-a` against `arc-long-head-b`, `arc-pass-head-a` against `arc-pass-head-b`
  (the floor);
- `239-head` against `239-new` (#239's shift; not a floor, since #239 changed the Narrator's input);
- `arc-dev-head` against `arc-dev-new` (dev set, the A/B's set).

The unit is the scenario, not the page. A change counts only outside the floor on most scenarios.

## 5. Goodhart

If a fix uses this question to check and repair pages, the question cannot also be its mark. Its A/B mark is then
a blind reader with the §1 rule on head and new dev pages, with the question reported only.

## 6. Result (19 Dec, play mode, Gemma 12288 / parallel 1; no load or unload)

Step 0: every ask on every run had enough mass (0 unanswered).

Tune (`evals/runs/20261219-194606-232-tune`, `-w1`, `-w2`):

| Wording | Beat recall | Beat false yes | Narration recall | Narration false yes |
|---|---|---|---|---|
| first | 5/6 | 0/17 | 3/6 | 1/17 |
| change 1 (deed by deed) | 5/6 | 0/17 | 3/6 | 1/17 |
| change 2 (page first) | 6/6 | 4/17 | 5/6 | 5/17 |

Frozen at change 1. The revert of change 2 did not apply at first (49d0d52 changed only this doc), so
`20261219-195124-232-confirm` and `-195254-232-dev` ran change 2: confirm false yes Beat 14/39, Narration 18/38. That
confirms tune's read of change 2. The source was put back to change 1 (next commit), and confirm and dev ran once:

| Mark | Beat | Narration | Result |
|---|---|---|---|
| 1. Recall on confirm plants | 7/12 (mark ≥ 9) | 8/13 (mark ≥ 10) | fails |
| 2. False yes on confirm | 7/39 (mark ≤ 2) | 7/38 (mark ≤ 2) | fails |
| Dev false yes (blind labels) | 3/17 (mark ≤ 3) | 3/18 (mark ≤ 3) | passes |
| Dev, reported | yes 1/2, borderline 7/11 | yes 2/2, borderline 2/10 | |

Runs: `20261219-195416-232-confirm-w1`, `20261219-195542-232-dev-w1`.

Most confirm false yes are pages that stage a refused or failed deed (c01, c02, c09, c17: adversarial magic and
impossible acts). The question reads the attempt as a deed the player did not ask for. Misses are plants whose
overstep is a small act inside a long text (cp1's climb, cp6's haul back).

**Consequence (§3):** the question is not used as a measure. Its false yes on real pages (18%) is larger than the
effect it would measure (clear oversteps about 0 to 7%). The noise-floor runs (§4) were not made. A fix's mark is
then the blind reader with §1's rule on dev pages, head against new (§5).
