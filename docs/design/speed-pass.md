# Speed pass (#34): where the time goes, and what to try

23 Dec. Offline only: no GPU, nothing built. Scripts: `spikes/speed-34/` (numbers only).

## Data and its limits

- **Times:** the two newest play-mode dev runs, `20261222-055251-263-time-head` and `-060536-263-time-new` (192 turn
  pages, no fights). They predate #224, #286, #314 and #326. #326 stops a closed question at its first short order,
  so the one-word checks should now cost less than shown. No play-mode run has been made since.
- **Tokens:** LM Studio's server log for the same runs, matched to our spans one to one (1,336 and 1,298 calls).
- **How often a check changes a page:** 8,922 turn pages of 20-23 Dec, mostly eval mode.
- **Repairs:** 1,056 pages of five dev runs.
- **Pictures:** 208 plates of 9 Dec. Narrator tokens: one cassette call.

## Where the time goes

First words p50 4.17 s, p95 6.47. End of text p50 4.81, p95 7.23. A page with a repair: first words p50 6.11, against
3.85 without.

| Stage | Pages | p50 s | p95 s | Mean s a page | To first words | To end of text | Prompt / answer tokens |
|---|---|---|---|---|---|---|---|
| Interpreter | 100% | 1.10 | 1.58 | 1.22 | 28% | 25% | ~1,590 / 180 |
| Target question | 88% | .27 | .53 | .30 | 7% | 6% | 377 / 17 |
| Magic question | 78% | .16 | .31 | .16 | 4% | 3% | 117-270 / 2 |
| Roll question | 50% | .16 | .30 | .09 | 2% | 2% | 117-270 / 2 |
| Asked reader | 23% | .29 | .32 | .07 | 2% | 1% | 427 / 41 |
| Object question | 16% | .45 | .57 | .08 | 2% | 2% | 158 / 54 |
| Rest question | 8% | .22 | .25 | .02 | <1% | <1% | 117-270 / 2 |
| Resolver | 100% | 1.75 | 2.65 | 1.81 | 42% | 36% | ~2,500 / 335 |
| Hostile, slip, move, legality | 0-6% each | .21-.33 | .21-.45 | .04 together | 1% | 1% | legality ~1,190 / 2 |
| Repair | 18% | 1.60 | 2.51 | .31 | 7% | 6% | in the Resolver's row |
| Narrator, first word | 100% | .22 | .25 | .22 | 5% | 4% | ~1,060 / 185 |
| Narrator, the rest | 100% | .67 | .74 | .67 | - | 13% | |

p50 and p95 are over the pages where the stage ran.

**After the text.** The cast question (mean .11 s, p95 .41) still holds the page's end. Then, behind the page: the
picture (p50 13.9 s, about 11 s more for a new portrait, on 15% of plates), the voice (first audio about 1 s after the
plate), the chronicle (1.2 s, 8% of pages) and the plot step (p50 .66 s, p95 3.17). The next turn waits for all of
them. So the plate comes about 19 s after sending, about 30 s with a new portrait.

**Writing costs, reading does not.** An answer costs about 0.45 s per 100 tokens. A prompt costs 0.09-0.13 s per
1,000 tokens.

## How often each check changes a page

| Check | Asked | Changed something |
|---|---|---|
| Target | 10,345 | 113 (DC kept 89, DC changed 24) |
| Magic | 6,314 | 57 refused |
| Roll | 3,326 | 792 |
| Objects | 2,603 pages | 61 refused |
| Legality | 466 | 42 |
| Move | 358 pages | 48 |
| Rest | 350 | 56 |
| Owner | 286 | 58 |
| Attack | 282 | 107 |
| Person | 121 | 32 |
| Hostile | 101 | 11 |
| Ruling | 89 | 78 used |
| Slip | 21 | 12 |

None should be deleted. The magic question seldom fires, but it is a guard and costs about a tenth of a second.

## Ranked candidates

Savings are estimates from the numbers above. None has been built.

| # | Change | Saves | Risk | Model asked something new? |
|---|---|---|---|---|
| 1 | Picture text encoder on the GPU, unloaded before FLUX loads | ~7 s on every plate and portrait: ~19 to ~12 s, ~30 to ~16 s with a new portrait; the voice and next turn come sooner too | VRAM; small picture differences | No |
| 2 | Code handles a new description for a place, with no repair | ~1.7 s on 17% of pages, .29 s mean; p95 falls most | A wrong lasting fact | No, but later pages may show different facts |
| 3 | Compact JSON answers (one line, no indents) | ~.5 s on every page | Every structured answer may shift | Yes, or a grammar setting |
| 4 | Target question before the text only when a held DC, a danger or a recruit needs it | up to .3 s mean | More code; a missed case loses a held DC | No, only later |
| 5 | Illustration field in its own call after the text | ~.25 s to first words | A new call; a later plate | Yes |

**1.** On 7 Dec the encoder went to the CPU because the image stage peaked at 31.2-31.7 GB with it on the GPU (27.8-28.2
without). Pictures went from ~6.8 s to ~14.1 s. Encoding first, unloading, then loading FLUX should avoid that peak. It
was noted as a later option in phase0-findings and never tried. The encoder's numbers differ slightly between CPU and
GPU, so the same seed may not give the same pixels.

**2.** 186 of 214 repaired pages had one kind of refused op only: `UpdateDescription` on a place. The prompt already
says places keep their descriptions. What the 186 repairs wrote instead (a page can count twice): SetFact 87, SetTag 78,
another UpdateDescription 31, a condition 20; 7 only dropped it. Half of them (91) also changed ops that were not
refused, so a repair moves more than its fault. Two ways in code: drop the op, or keep its text as a fact named after
the place, the newest replacing the last. Dropping loses a change the repair usually kept. I would try the fact first.
Taking places out of the schema was tried twice (#131 b, #137) and moved the text onto characters: do not repeat it.

**3.** The Resolver writes its answer over 29 lines and the Interpreter over 26. At two tokens a line that is ~110
tokens a page. The two-token figure is a careful guess and needs a probe.

## Not worth it

- **Shared prompt prefix.** The stages share none today, although PLAN says they do: each starts with its own
  instructions. The most it could save is .2-.3 s a page, and every prompt would have to be reordered.
- **Shorter views:** about .1 s per 1,000 tokens cut.
- **Questions side by side, or beside the Narrator:** parallel stages were 3-6 times slower (S4, Phase 0).
- **Cast question after the page's end:** .1 s mean.
- **Portraits drawn while the text is written:** the picture model and Gemma would share the GPU, as above. Look again
  after 1.

## GPU plan

Marks are set here, before any run. Each step needs the coordinator's yes.

**A. Encoder probe** (candidate 1; ~15 min; ComfyUI, with Gemma loaded and idle). A spike, no change to the app. Eight
saved pages, one with four references and two with new portraits. Each is drawn three ways, same seed: CPU as now, CPU
again (the noise), and GPU then unload. Record seconds and the peak from `nvidia-smi`. Stop at once above 30.5 GB.
- Peak at most 30.5 GB on every picture.
- At least 5 s saved on the median picture.
- Side by side, no page loses a person, a likeness or its action against the CPU picture.

If it passes: build it, then `images draw` and `images judge` on the dev set, head against new (~45 min). No check may
be worse than the spread between two head runs.

**B. Place descriptions** (candidate 2). First offline: replay the saved first answers through the new rule (no GPU)
and read every fact it would store. At most 1 in 10 may be a passing moment or contradict the page. Then `run dev
--seeds 3`, two head and two new, eval mode (~1 h).
- Repaired pages at most 6% (now 20%).
- No turn failures or invariant violations, and other first refusals no higher than head's spread.
- Continuity quiz no worse than the spread between the head runs.
- Then one play-mode dev run each for the times (~25 min): p95 to first words at least .5 s lower.

**C. Compact JSON probe** (candidate 3; ~5 min), only after A and B: 20 saved requests, as they are and compact. Go on
only if it saves at least .4 s a page.

## Found on the way

- `Latency.firstText` is too high by the cast question's seconds (.1 s mean, .4 s p95): `total` now includes them. A
  metric fix, so it needs its own commit.
- PLAN's claim of a shared prompt prefix is not true.
