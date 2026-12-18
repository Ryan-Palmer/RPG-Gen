# Story arc, step 1: the arc writer before the opening (#211, 17 Dec)

Spike `spikes/phase7/arc_draft.fsx` (real prompts, schemas, checks and `Pipeline.openingWith`), Gemma in play mode,
bell, compass and greyhollow, 3 repeats each. Marks (story-arc.md §11): 8 of 9 pass code's checks; 7 of 9 pass a fresh
reader's read (each beat page-sized and a situation, not a deed; the opening a strong start that fits).

| Run | Code's checks | First try | Arc calls p50 / max | Change before the next run |
|---|---|---|---|---|
| a (`arc_draft_20261217.md`) | 0 of 9 | 0 | 9.9 / 10.9 s | a place in Present and a thing owning a front failed the spine: only people kept present, a non-person owner is nobody |
| b (`..b.md`) | 5 of 9 | 5 | 10.8 / 16.2 s | unused cast extras failed `problems`: the draft drops unused unbound entries (`StoryArc.unused`) |
| c (`..c.md`) | 7 of 9 | 4 | 10.9 / 15.8 s | names in Needs/Present/Owner not in the cast: dropped by code; one prompt line asks for them to be cast |
| d (`..d.md`) | **9 of 9** | 8 | 10.3 / 15.1 s | (none) |

**Checks mark: passes** (run d, 9 of 9).

**Read mark: fails.** A fresh reader (subagent, the rule above, run d only) passed 1 of 9 (compass 3). All 8 failures
are the same beat: act 3's turning point (c1), written as a party choice or deed ("the party must choose", "Hilde must
use her hammer"). The spine prompt asks that beat to answer the ending question, which invites a choice. Acts 1 and 2
and the openings drew no objection. Waiting on the coordinator and Ryan: iterate the spine prompt (the last turning
point as a situation that forces the answer), or redesign.

## Iteration 1 (coordinator's go, 17 Dec)

Change: the spine prompt says a turning point's What is what happens in the world, never what the party does, decides
or chooses, and the last act's turning point is the event that settles the ending question, never a choice or deed of
the party. Judged on fresh generations (run e, 9 new openings, `arc_draft_20261217e.md`) by a new fresh reader with
the same rule text, who has not seen run d or this reasoning. **Mark, written before the run: 7 of 9 pass the read**
(and the checks mark, 8 of 9, still holds). If it fails on a different pattern: stop and report, no third patch.

**Result, run e:** checks 9 of 9, all on the first try (arc calls p50 10.5 s, max 11.0 s). **Read: 5 of 9, mark 7
of 9: fails.** The party-choice turning points are gone but one (greyhollow 1: "the party discovers" in b1 and a2).
New patterns: two greyhollow openings with nothing already happening (scenery and sketching), and a bell act 3 turning
point spread over many places. By the coordinator's rule (a different pattern after one patch): stopped and reported;
no third patch. Cassettes compass and skirmish re-recorded on this build.

## Iteration 2, the last round (Ryan: "One more round", 17 Dec)

Change, for run e's patterns: the opening's situation is something already happening in front of the party (weather,
scenery and quiet study are not one), and the opening page's brief asks to show it under way; a turning point is one
thing in one place; a node beat says what happens or what is there, never what the party does, finds, discovers or
decides. Judged on fresh generations (run f, `arc_draft_20261217f.md`) by a new fresh reader with the same rule text
who has seen no earlier set or reasoning. **Mark, written before the run: 7 of 9 pass the read** (checks 8 of 9). A
miss stops here and goes back to Ryan.

**Result, run f:** checks 9 of 9 (8 on the first try; arc calls p50 10.3 s, max 14.7 s). **Read: 6 of 9, mark 7 of
9: misses by one.** Failures: bell 2 a3 (a beat spread from an alley to the Customs House), greyhollow 1 b1 ("the
party discovers" a workshop: the same wording as run e, still there), greyhollow 2 opening (wind and rattling bones:
scenery, no event under way). The three patterns shrank (run e: 4 failures of these kinds; run f: 3) but none is gone.
Last round: stopped, back to Ryan. Cassettes compass and skirmish re-recorded on this build; `scripts/test.ps1` all
steps pass.

| Read | Pass | Main failure |
|---|---|---|
| run d (no prompt change) | 1 of 9 | act 3 turning point as a party choice (8) |
| run e (iteration 1) | 5 of 9 | weak greyhollow openings (2), a spread turning point, "the party discovers" |
| run f (iteration 2) | 6 of 9 | one each: a spread beat, "the party discovers", a weak greyhollow opening |

## Beat checks (Ryan: "Add beat checks", 17 Dec)

The structural fix, choices not prose: three narrow yes/no questions on the draft (`ArcStep`, odds in both orders):
each beat "one thing in one place?" and "a situation, not something the party does, finds or decides?", the opening
"something already under way in front of the party?". A part that fails is redrafted once with the failed question
named; a redraft that fails too is kept and noted (no loop).

**Tune set** (`spikes/phase7/beat_checks.fsx`, `beat_checks_20261217.txt`): the beats and openings of runs d to f,
labelled by their readers' verdicts (parts of a passed arc YES; the part a reader failed NO for its fault's check;
other parts of a failed arc left out). It is thin on NO (2, 11 and 3).

| Check | YES kept at threshold | NO caught | Threshold |
|---|---|---|---|
| one place | 72 of 72 | 2 of 2 (at 0.8: 1 of 2) | 0.9 |
| situation | 67 of 72 | 10 of 11 (the miss: YES 1.0) | 0.8 |
| under way | 12 of 12 | 2 of 3 (the miss: YES 0.998) | 0.8 |

Judged on fresh generations (run g, `arc_draft_20261217g.md`) by a new fresh reader, same rule text, who has seen no
earlier set or reasoning. **Mark, written before the run: 7 of 9 pass the read** (checks 8 of 9). Reported: how often
each check fired and how often the redraft fixed it.

**Result, run g: passes.** Code's checks 8 of 9 (6 on the first try; one spine failed twice and that story opened with
no arc; arc calls p50 10.7 s, max 20.5 s). **Read: 7 of 9, mark 7 of 9.** Failures: bell 2 b1 (a raid and an escape,
two places), compass 3 (no arc; its opening scenery only). Draft checks on run g: one place fired 0; situation fired 2,
both fixed by the redraft; under way fired 0.
