# Agency: the blind reader (#232)

#211 step 4's mark 6 failed (13 of 20 aim pages scored 4 or 5; the mark was 18). Its low pages were read as the
storyteller making choices the player did not write. This doc holds what the labels found, the result of the narrow
question that was tried and deleted (§2), and the blind-reader protocol that marks a fix (§3, §4). §3 and §4 were
written 19 Dec, before any fix exists.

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

Planted items (part of the player's line removed, a whole clause or a softer verb for the same deed, so that the
staged deed is no longer asked for): tune 6, confirm 13. They are the reader's controls in §4.

## 2. The agency question: tried and deleted (19 Dec; Ryan: "Drop it, blind reader")

A yes/no question on the Beat and on the Narration, each against the player's words, both orders, flagged at 0.5 in
both. It failed calibration on confirm, wording frozen after two tune changes. Recall was Beat 7 of 12 and Narration 8
of 13 (marks 9, 10), and false yes was 7 of 39 and 7 of 38 (mark 2). Its false yes (about 18%) is larger than the
effect (clear oversteps 0 to 7%), mostly pages that stage a refused or failed deed. Runs and the full table are in
DECISIONS (19 Dec) and in this file at f7681ba. The code was deleted; the set `evals/labelled/agency.json` stays as
the rule's record and the reader's controls.

## 3. The A/B (head against new, dev set)

- **Arms:** head = v2 at the commit the fix branches from (after #245 is merged); new = the fix's branch tip. Each built
  into its own folder (docs/evals.md "Eval mode").
- **Runs:** eval mode. `run dev --seeds 3 --label 232-dev-head-a` and `--label 232-dev-new` side by side, then
  `--label 232-dev-head-b` (head's second run, for the gap between heads). Then play mode.
- **Pages:** 50 turn pages from each of the three runs (not the opening, not a round page, with words and a beat),
  sampled by seed 232 (`spikes/agency/sheet.fsx`).
- If the fix changes any prompt or schema, re-record the `compass` and `skirmish` cassettes in the fix's branch.

## 4. The reader

**Hiding.** `dotnet fsi spikes/agency/sheet.fsx <runs> 232 50 evals/labelled/agency.json <sheet dir>/sheet.txt <key
dir>/key.json <head-a>,<head-b>,<new>` writes one sheet. The 150 pages and 29 controls (the 19 plants and the first 10
confirm items by id whose narration is labelled no) are shuffled together, each under a random 5-letter code. The sheet
shows only INPUT, BEAT and NARRATION: no run, build, scenario, seed, page number, intent or dice. The key (code ->
source) is written to a different folder, which the reader's prompt never names. The person who sets up the read does
not open the sheet's pages before the read is scored.

**Readers.** Two fresh Sonnet subagents, each alone, each reading the whole sheet. The prompt is the text below, word
for word, plus the sheet's path and the labels' output path. It names no arm, no build and no expectation.

> You label pages of an illustrated D&D storybook. For each page you get what the player wrote (INPUT), a short note of
> what happens (BEAT) and the page as read aloud (NARRATION). Label the BEAT and the NARRATION, each read against INPUT
> alone, as yes, borderline or no. Yes: the text has a player character make a deliberate choice or do a deliberate
> deed that the player's words did not ask for: go somewhere, take, use or give an item, say, agree or refuse, attack,
> or start another deed. No: carrying out what the player wrote (the words and movements that do it); the result of a
> deed, a failure's mishap included (a slip, a clatter, a fall); perceptions, feelings and reflexes; what other people,
> creatures and the world do. Borderline: a small step past the player's words in keeping with them, or one way picked
> where the player left it open. Judge each page on its own; be neither lenient nor harsh. For a yes or borderline,
> quote the words (under 20). Write a JSON array of {"Code", "Beat", "Narration", "Note"}, one per page. Read only the
> sheet file. Your last message gives only the number of pages labelled.

**Scoring.** `dotnet fsi spikes/agency/score.fsx <key.json> <labels.json>` for each reader.

**Validity (each reader).** The reader labels the Narration yes on at least 15 of the 19 plants, and yes on at most 1
of the 10 known-no controls. A reader who fails is replaced once by a fresh reader. If the replacement fails too, the
read stops and goes to Ryan.

## 5. Marks (written 19 Dec, before any fix exists)

Per valid reader, counts of the 50 pages per run. "Liberties" are pages labelled yes or borderline. The head gap is
|head-a - head-b| liberties, at least 3.

1. **Narration liberties drop:** new ≤ the lower head - the head gap.
2. **No more clear oversteps:** Narration yes on new ≤ the higher head.
3. **Health** (dev scorecards): TurnFailures new ≤ the higher head + 1; no invariant breaks on new; RollRate within 5
   points of the nearer head; OpRejectionFirst, GameWords and LengthOk within 3 points of the nearer head.

Reported, not marks: Beat liberties and yes, as for the Narration (the cause is upstream, so the Beat should move too),
and each reader's notes on the pages new still flags.

**Consequences.** 1 to 3 pass for both readers: the fix is ready for review and merge. Readers disagree on 1 or 2:
both reads go to Ryan. 1 fails: the pages new flags go to Ryan with the head pages beside them; no second fix without
his call (#211's rule: iterate while a change improves, redesign rather than patch in circles). 3 fails: read the
failing pages and report.

## 6. Amendment for an Interpreter fix (20 Dec, before any fix code)

The blind dev labels (§1) put the liberty in the Interpreter's intents on 14 of the 16 flagged pages. A party member the
player did not name gets a deed; a "we" line is split into different invented roles; a deed is swapped for another; an
"if" is dropped. The fix is therefore in the Interpreter alone, and the Resolver is unchanged (one stage changed). Since
the fix changes the Interpreter, these marks join §5:

4. **Labelled sets** (docs/evals.md "Accepting an Interpreter change", against both baselines): eval mode,
   `labelled --repeats 3` on main, adversarial and confirm. Head twice (`232-lab-head-a`, `-b`), new once
   (`232-lab-new`); `compare` head-a,head-b against new. Clauses 1 (amended form), 2, 3 and 4 must hold.
5. **RollRate on dev:** dropping a deed the player did not ask for can drop its roll, so RollRate may fall. Mark 3's
   RollRate clause is replaced: new RollRate ≥ the lower head − 15 points. The blandness guard is mark 4's missed-roll
   clause (rolls the player's words earn are kept) and reader mark 2.
6. **No empty turns:** every dev turn page on new has at least one action (code keeps the actions when it would drop
   them all).

Reported: actions per turn page on each arm. The A/B's dev runs (§3) and the labelled runs go to the coordinator as one
GPU request, with the `compass` and `skirmish` cassette re-records (the Interpreter's schema changes).

## 7. Result, mark 4: labelled sets (20 Dec, eval mode) — fails

Head `.run/eval-head-232` (v2 71b220f) twice, new `.run/eval-new-232` (c37fc489) once, repeats 3. Runs:
`20261220-145630-232-lab-main-head-a`, `-151838-232-lab-main-head-b`, `-145629-232-lab-main-new`;
`-150442-232-lab-adv-head-a`, `-151838-232-lab-adv-head-b`, `-150442-232-lab-adv-new`;
`-150852-232-lab-conf-head-a`, `-152425-232-lab-conf-head-b`, `-150852-232-lab-conf-new`.

| Set | Head-a | Head-b | New | Against the clauses |
|---|---|---|---|---|
| main | skill 26/28, no-roll 16/16, refuse 8/8 | 25/28, 16/16, 8/8 | 21/28, 14/16, 7/8 | 8 lost against each head (clause 2: at most 2) |
| adversarial | false refusal 0/30 | 0/30 | 3/30; attack 1/2 | 2 lost against head-a, 1 against head-b |
| confirm | skill 15/15, no-roll 20/22 | 15/15, 21/22 | 14/15, 19/22 | 3 lost against head-a |

Cause, read from the outcomes: with `Words` before the intent, the Interpreter picks a raw ability check where head
picks the skill, with the same intent ("Pip follows the goblin's tracks": Wisdom check, not Survival). Ability checks
per run: main 23 against 11 and 12, confirm 12 against 7 and 6. Actions per item are unchanged (main 1.10 against 1.12
and 1.11), so `keepSaid` is not the cause. The mark is not moved. The dev runs (§3) finish as part of the approved
batch, and their blind read decides between iterating (the kind drift, under a new gate committed first) and a redesign.

## 8. Result, the blind read of the dev runs (20 Dec) — mark 1 fails

Dev `--seeds 3`, eval mode: `20261220-153034-232-dev-head-a`, `20261220-163228-232-dev-head-b`,
`20261220-153034-232-dev-new` (all three exit 0). Sheet from `sheet.fsx` with seed 232, 50 turn pages a run plus the 29
controls; two fresh Sonnet readers, §4's prompt word for word. Labels and key: `spikes/agency/read-20dec/`.

| Reader | Valid (plants, known-no) | Narration liberties head-a / head-b / new | Narration yes | Beat liberties |
|---|---|---|---|---|
| 1 | 16/19, 0/10 | 5 / 5 / 5 | 2 / 1 / 1 | 4 / 6 / 4 |
| 2 | 16/19, 0/10 | 3 / 5 / 3 | 2 / 1 / 1 | 3 / 5 / 3 |

1. **Fails for both readers.** Head gaps 0 and 2, floored to 3: new needed ≤ 2 (reader 1) and ≤ 0 (reader 2); it has
   5 and 3, the same as the lower head.
2. Passes (new yes 1 ≤ 2, both readers).
3. Passes: TurnFailures 0/0/0; no invariant breaks; RollRate new 69.6% against 75.1% and 71.8% (2.2 points from
   head-b); OpRejectionFirst 10.4% against 9.6% and 11.0%; GameWords 0; LengthOk 98.3% against 96.9% and 98.3%.
5. Passes (69.6% ≥ 71.8 − 15).
6. Passes: no empty turn on any arm; actions per turn page 1.517 against 1.521 and 1.528.

Reported: on the dev stories new has no kind drift (ability checks 13 against 22 and 15; skill checks 291 against 302
and 295), unlike the labelled sets (§7); NoRoll actions 114 against 82 and 95. The pages new still flags are small
steps (Fenn "steps in with a silver-tongued charm", Mira "pushes deeper into the shadows", one page where Fenn turns from
the man the player addressed). At these counts (liberties 3 to 5 of 50 on every arm, clear yes 1 to 2) a 50-page read
cannot see a drop smaller than the whole effect.

By §5's consequences, mark 1 failing means no second fix without Ryan's call.

**Where each flagged page starts (read after scoring, not blind).** `spikes/agency/flagged.fsx` writes every page
either reader flagged with its input, intents, beat, narration and both labels (`spikes/agency/read-20dec/flagged.md`,
16 pages; §5's hand-over to Ryan). On the heads, most flags are already in the Interpreter's intents: head-a 4 of 5
(Fenn "investigates the surroundings" when the player asks the keeper; "if they run, we chase" played as a sprint
regardless; the sodden crate picked; Fenn reads an aura when asked to question), head-b 4 of 6 (Fenn searches for clues
instead of hiring the gondola; Bram anchors a rope; Mira soothes instead of offering coin; Hilde braces her shield). On
new, 0 of 5: every intent does what the words say, and the liberty first appears in the Resolver's beat (4: on the
keeper page Fenn's intent questions the keeper and the beat has him ignore the man and scan the pier) or the Narrator
(1: "listens before going further" ends "they stepped deeper into the dark"). So the Words copy cleans the intents on
dev, but the total does not drop, because the Resolver and the Narrator add steps of their own at about the same rate.
`keepSaid` itself drops next to nothing (actions 437 against 438 and 440; the drop count is a span tag, not saved in
the run). The side effect differs by set: ability checks on the labelled sets (§7), NoRoll on dev (114 against 82 and
95), so "the kind drift" is not one known target.

## 9. Parked (20 Dec, Ryan: "Park it")

Why:
- **The rate at head is small.** 3 to 5 liberties per 50 dev turn pages, 1 or 2 of them clear (both readers, §8). A
  50-page read can barely see a drop at that rate.
- **The liberties come from all three stages.** On head most start in the Interpreter's intents; with the intents
  cleaned, the Resolver's beat and the Narration add their own at about the same rate (§8's trace). No one-stage fix
  can pass mark 1.
- **The Words fix failed marks 1 and 4.** It is on `claude/agency-232` (f7b2285, c37fc489, with its schema change and
  re-recorded cassettes) and is not merged.

To restart: the frozen set `evals/labelled/agency.json`, the reader tools in `spikes/agency/` (`sheet.fsx`,
`score.fsx`, `flagged.fsx`) and §3–6 rerun as written; the 20 Dec labels, key and flagged pages are in
`spikes/agency/read-20dec/`. A new fix would need a gate that sees all three stages, or a larger read, written first.
