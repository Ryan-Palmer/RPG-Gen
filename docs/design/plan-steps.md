# Plans without steps and pace (#561)

27 and 28 December. Two halves, run together, decided apart by the coordinator on 28 December.

- **The plotter's half goes on:** `claude/plotter-aims-561`. It needs no recording: the
  cassettes hold no plotter request. See "The plotter's half alone".
- **The story plan's half is parked:** `claude/plan-steps-561` (`249868b54`). It passed its four frozen marks, but it saves
  about 2 seconds once a story, and the counts lean one way: plans good in both readings 20 against 22 and 24, fronts
  with an owner 67 against 71 and 70, secrets earned 16 against 19, scenes answered 14 against 18. Each is inside the
  noise. Together they are no price for 2 seconds. **What reopens it:** a set large enough to tell a small harm.

## Why

No clock moves by itself any more (#339), but the model still writes for one, and Ryan does not want clocks.

- **The story's plan** writes, for each act's front, three to five steps and a pace. No later call reads them. In 367
  plans saved since 25 December they are 719 characters a plan (430 to 1,105). In the three recorded plans they are 147
  to 212 thousandths of the reply: **200 to 290 of about 1,385 tokens**.
- **The plotter** is told that a clock "moves on by itself", reads every step as "(to come)" on each page, and is told
  that the front is "far from its end", which is always so. It writes a clock itself only when none runs: in 0 of 43
  fresh stories, and in 142 of the 800 with an arc saved since 25 December (many of the 800 replay the same stories).

## What changes

- **Parked:** the plan's front is a name, an owner and what they want. Steps and pace are out of the prompt, the schema and the check.
- **Goes on:** the plotter's "clock" is an **aim**: what someone is after, or a danger that hangs over this place. Name, owner, wants.
  Its notebook lists aims by name, with no steps, and the line about the front's distance is gone.
- An aim with no steps stands until it is stopped. Stopping it, and "what they want" in play, are as they were.
- Old stories load as they were: the steps stay in the world's types, and the DM screen shows them where a story has them.

## What to expect

| | Fewer |
|---|---|
| Output, each plan (at a story's start) | about 240 tokens of 1,385, 17%; about 2 s of 13 (an estimate from the tokens) |
| Output, a plotter call that writes an aim | about 80 to 100 tokens (an estimate) |
| Input, each plotter call | about 145 tokens |

**The risk.** The steps are written just before the act's turning point. They may help the model to think of a good one.
Fields put into this request have broken plans twice (#469); taking fields out is untested.

## The run

`spikes/plan-steps/plans.fsx`: 29 worlds (the 15 reserve worlds of act-journey, and both sets of #469). Other plans have
been written for them, but nothing here was tuned on them. Three arms, a plan for each world: **T1** and **T2**, today's
build twice (the noise), and **N**, this build. `sheets.fsx` makes three mixed, unmarked sheets, each with every world
once. Two blind readers for each sheet, a new one each time, with `reader.md` (the brief of #469).

| | Mark | Bar |
|---|---|---|
| P1 | **Harm.** Plans that hang together, of 29, for each of the two readings | N at most 2 below the lower of T1 and T2, in both |
| P2 | **Shorter.** Mean output tokens of the plan's first call | N at least 150 below the mean of T1 and T2 |
| P3 | **Sound for code.** Plans written again, or failed | N at most 2 above the higher of T1 and T2; no more failed than the higher |
| P4 | **Who wants what.** Fronts with an owner and a want, of 87 | N at most 5 below the lower of T1 and T2 |

29 plans can show only a large harm. No second try: if P1 or P4 fails, the story plan keeps its steps, and the plotter's
half (its own commit) may still land.

**The plotter's half** has no reader's mark, as it changes what the plotter is told and not what it is asked for. In the
round that records, `run dev --seeds 3` on both builds: failed or refused plot steps no more than today's, and the open
secrets, scenes and agendas are reported.

**GPU:** 87 plans at about 25 s, some 35 minutes at one a time. Then both cassettes are recorded again.

## Results (27 December, frozen marks)

| | T1 | T2 | N | Bar | |
|---|---|---|---|---|---|
| P1, first reading | 23 | 24 | 23 | 21 | pass |
| P1, second reading | 23 | 24 | **21** | 21 | pass, on the bar |
| P2, tokens | 1,340 | 1,350 | **1,133** | 1,195 | pass: 212 fewer, 16% |
| P3, written again / failed | 17 / 0 | 14 / 0 | 14 / 0 | 19 / 0 | pass |
| P4, owner and want, of 87 | 71 | 70 | 67 | 65 | pass |

- **P1 is not proof of no harm.** Both readers say yes to 20 of N's plans, 22 of T1's and 24 of T2's: a little lower, inside
  what 29 plans can tell. The readers' reasons are the usual ones (an ending that settles nothing, a thread dropped).
- **Seconds** of the first call: 9.9, 12.5 and 8.1, but the arms did not share the GPU alike. By the tokens it is about 2 s.
- About half of all plans, in every arm, are refused by code once and written again. So the saving counts one and a half
  times: about 315 tokens a start.

**The plotter's half, `run dev`** (`20261227-232241-561-head`, `20261227-233445-561-new`): both runs were stopped by hand at
the hour that was allowed. Compared: the 12 stories that both had finished, not the 24 planned (`plays.fsx`).

| 12 stories, 156 pages each | Today | New |
|---|---|---|
| Plot steps missing or with a problem | 0 | 0 |
| Clues found / secrets earned / scenes answered | 29 / 19 / 18 | 30 / 16 / 14 |
| Pages that leak a secret / echo the note | 2 / 0 | 1 / 1 |
| Aims standing, with an owner, at the end | 12, 5 | 12, 3 |

- The echo page is harmless: it repeats a thing that the party could see.
- **Not shown:** the plotter wrote no aim of its own in either run, as the front fills the need. So the new words for an aim
  are only tested by the schema and the unit tests. A story whose front's owner dies would be the first to use them.

## The plotter's half alone

`claude/plotter-aims-561` has the plotter's prompt, schema and notebook text, and the rule that a clock with no steps runs
until it is stopped. The story plan's prompt and schema are v2's: their snapshots are unchanged, and fronts keep their
steps and pace.

**The requests are otherwise the same** (`spikes/plan-steps/requests.fsx`, no model, 28 December). For each saved story,
after its middle page and its last, three requests: with and without a new aim, and the scene alone. The words that change
are put in their new form first, and then the two builds are compared.

| | |
|---|---|
| Saved stories that compare the same | 4,975 of 4,987 |
| Not the same | 12, all from `561-new`: played on the new build, so their fronts have no steps, and v2 does not count those as running |
| The Resolver's note | the same in all 4,987 |
| The plotter's rules, but for the one line | the same |
| Runs that neither build reads | 53 |
| Shorter by | 211 characters in the rules, and 289 in the request (median): about 145 tokens a call |

**Not measured:** this half played alone. The 12 pairs above had both halves, and in them the plotter wrote no aim of its
own.

**No recording is needed.** The recorded play has no plot step, so neither cassette holds a plotter request, and both still
replay. All four test projects pass. The 19 tests that failed on `claude/plan-steps-561` were the story plan's half.
