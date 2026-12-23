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

**A. Encoder probe** (candidate 1; ~15 min; ComfyUI, with Gemma loaded and idle and the voice parked). A spike, no change to the app. Eight
saved pages, one with four references and two with new portraits. Each is drawn three ways, same seed: CPU as now, CPU
again (the noise), and GPU then unload. Record seconds and the peak from `nvidia-smi`. Stop at once above 30.5 GB.
- Peak at most 30.5 GB on every picture.
- At least 5 s saved on the median picture.
- Side by side, no page loses a person, a likeness or its action against the CPU picture.

If it passes: build it, then `images draw` and `images judge` on the dev set, head against new (~45 min). No check may
be worse than the spread between two head runs.

**B. Place descriptions** (candidate 2): built by #325, see below. Nothing more to run here.

**C. Barred line breaks** (candidate 3; ~5 min), only on a new yes: see below.

## After the coordinator's answer (23 Dec)

**A is ready:** `spikes/speed-34/encoder.fsx`. Rehearsed against a pretend ComfyUI (`--rehearse`), also with a reading over
the limit (`--rehearse --spike`): it stops, interrupts and frees. `--go` needs ComfyUI up, Gemma loaded alone and the
voice up and parked, as in play, and refuses otherwise. ComfyUI 0.47.0 keeps an encoding after `unload_models`; only
`free_memory` clears it (read in its code). The probe checks for each picture that the encoding was reused. This ComfyUI
also moves models by itself when memory is short (dynamic VRAM), so the peak of 7 Dec may no longer hold.

**B is covered by #325** (branch `claude/place-look-325-8d8920`): a place's new look is dropped, with no repair. Its replay of
7,269 pages takes repairs from 1,610 to 224. What that saves, from the 192 play-mode pages (`without.fsx`: the
seconds of the 33 repairs that ran for a place alone taken off):

| First words | Mean | p50 | p95 |
|---|---|---|---|
| As saved | 4.30 | 4.17 | 6.46 |
| Without those repairs | 4.02 | 3.95 | 5.35 |

What it gives up: those repairs also stored facts. On 1,056 pages they wrote 90. I read each one: about 45 say something
that lasts (a rune broken, a crate lost, a clue) and about 45 a passing moment or a failed try. One reader, no second
opinion, and not checked against the page's beat. So up to 4 pages in 100 lose a lasting fact the beat may still tell.
#325's mark 4 (no-news pages) is the one that would show harm.

**C, JSON on one line: possible without a prompt change, not run.** Read from LM Studio's files (runtime 2.89.0):
- The engine makes the grammar from our schema with a fixed rule for space: nothing, one space, or one or two line breaks
  with up to 20 spaces or tabs. So one line is already allowed; the model chooses to indent. No setting changes the rule.
- The engine can take a grammar of our own, but the chat endpoint accepts only `text` or `json_schema`. Its own SDK can send
  a grammar over another connection: too big a change for this.
- The endpoint does take `logit_bias` and hands it to the engine. In this model's vocabulary the line breaks are tokens 107
  to 137 (`newlines.fsx`). Inside a JSON string a line break is written `\n`, so these tokens are layout only. A bias of
  -100 on them would bar the indents, with no word of the prompt changed.
- Not known until it runs: whether the bias takes effect together with a schema, and whether answers stay the same.
  Barring the model's usual layout can still shift them, so the labelled and Resolver sets would have to pass.

## Probe A, run on 23 Dec: fast enough, but it failed its memory mark

Run `20261223-184141-34-encoder` (Gemma in play mode, voice parked, 21.6 GB in use before). Other sessions kept the
processor 55-85% busy, so the CPU times are too long and the saving is too large. Phase 0 measured about 7 s on a quiet
machine.

| Page | References | Encoder on the CPU, s | On the GPU, s (of which encoding) | Highest MiB, CPU / GPU |
|---|---|---|---|---|
| bell-canals p4 | 2 | 15.9 | 5.7 (1.2) | 28,845 / 28,723 |
| bell-canals p6 | 2 | 15.4 | 5.6 (1.3) | 28,828 / 28,686 |
| bell-canals p11 | 3 | 15.8 | 7.2 (1.7) | 29,108 / 29,120 |
| bell-canals p9, new portrait | 2 | 14.4 + 11.6 | stopped | 28,981 / **30,703** |

- **Memory: failed.** The probe stopped itself on the fourth of eight pages; the card was back at 22.0 GB in 30 s. The four
  other pages, with the only page of four references, were not drawn on the GPU.
- **Why:** ComfyUI's log shows the encoder loaded again in the picture's own run, beside FLUX. The `/free` of the page before
  also clears ComfyUI's cache, and it was carried out late, after the new encoding, which was lost. `/free` gives no
  sign of when it is done. The probe judged by memory readings that could be a moment old; that is the likely reason
  it did not wait long enough, not a proven one.
- **Repaired in the script, rehearsed only:** `/free` now unloads and keeps the cache, so a late one does no harm, and each
  reading is new. To look at in the next run: ComfyUI then keeps more in system memory.
- **Speed: passed on three pages** (mark 5 s). **Pictures: passed on three pages**, by my eye alone: same people, likeness and
  action. The two CPU arms are identical to the byte on all eight pages, so every difference comes from the encoder: a turned head, a coat's
  patches, a hood on a figure in the background.
- **Four references on the CPU, as today, reach 29,441 MiB,** about 1 GB under the target.
- **Before that,** a first try of the GPU arm stopped on a fault of the script (an encoding makes no picture).

## Probe A, second and last try (23 Dec): every mark passes

Same run folder, the GPU arm only, all eight pages, 18:53:16 to 18:54:29. The first try above stays recorded as failed.

| Page | References | CPU, s | GPU, s (of which encoding) | Highest MiB, CPU / GPU |
|---|---|---|---|---|
| bell-canals p4 | 2 | 15.9 | 6.0 (1.1) | 28,845 / 29,147 |
| bell-canals p6 | 2 | 15.4 | 5.2 (.7) | 28,828 / 29,235 |
| bell-canals p11 | 3 | 15.8 | 6.2 (.8) | 29,108 / 29,520 |
| bell-canals p9 + new portrait | 2 | 14.4 + 11.6 | 5.3 + 3.2 | 28,981 / 28,836 |
| compass-woods p1 | 2 | 17.2 | 5.0 (.8) | 29,023 / 28,929 |
| compass-woods p6 | 3 | 16.4 | 6.2 (.8) | 29,034 / 29,110 |
| compass-woods p12 | 4 | 16.7 | 6.9 (.7) | 29,223 / 29,406 |
| compass-woods p10 + new portrait | 3 | 15.0 + 11.3 | 5.8 + 3.5 | 28,936 / 29,121 |

The CPU column is the second CPU arm.

- **Memory: passes.** Highest reading 29,520 MiB (mark 30,500), from 22,103 before the start, read about every .1 s. ComfyUI's log
  shows the encoder loaded once for each picture, never in the picture's own run.
- **Speed: passes.** 9.8 s saved on the median picture (mark 5). **This is too large:** the processor was about 73% busy
  during the CPU arm and 38% during the GPU arm. Phase 0's 7 s on a quiet machine is the figure to plan with.
- **Pictures: pass,** by my eye alone, on all eight pages and both new portraits: the same people, likeness and action.
  Differences: a hand on a shield, a dagger's hilt, clouds, the folds of a cloak. Pages 4, 6 and 11 came out the same to
  the byte as in the first try.
- **System memory:** at least 57 GB stayed free.

## In play: if `/free` came late there too

Today a late `/free` does no harm to the next picture: words and picture are one request, and the encoder is on the CPU. With this change it
would do what the first try showed: the encoding is lost, ComfyUI makes it again beside FLUX, and the card goes over 30.5 GB. The
app has no watch to stop it. So the app needs all of these:

1. **The same order.** Encode, unload, wait for the memory, then draw. A portrait just drawn is unloaded first.
2. **Unload only, never clear.** `Comfy.free` sends `unload_models` alone, for every caller (pages, covers, the music and
   faults commands). A late one then costs a reload and loses nothing.
3. **A check that falls back to the CPU.** Before encoding there must be room for the encoder, and after the unload a new
   reading must be back within 1.5 GB of the start. If either fails, or a reading fails, the picture is drawn as today, with the
   encoder on the CPU: ~7 s slower, never over.
4. **What this does not cover:** an encoding dropped for another reason (ComfyUI started again in between, or system memory
   nearly full). ComfyUI cannot be asked beforehand whether it still holds one. After each picture its history does say whether
   the encoding was reused: if not, the app goes back to the CPU encoder until it is started again. One picture could still
   go over.

This was the plan. What was built closes the gap in point 4 another way; see below.

## Built (23 Dec; the coordinator's yes)

ComfyUI's own `SaveConditioning` and `ConditioningLoader` keep the encoded words in a file. So a page is now:

1. **Check.** Read the card's memory. The encoder needs 6,144 MiB of room (`Illustrate.encoderRoom`) under the target of
   30,500 (`Gpu.targetMiB`, the one place in the F# code; `scripts/dev.ps1` has its own copy for its report).
2. **Encode on the GPU,** the page's words and those of its new portraits in one request, each into its own file.
3. **`/free`, and wait** until a new reading is within 1.5 GB of the start. `/free` is sent again each second, at most 30 s:
   ComfyUI wakes for it only while it waits, so one that comes while it tidies up after a request lies there until the next
   request (read in its `main.py`; found by the review). That fits the late `/free` of the first try. The app's last `/free`
   after each page had the same fault before this change, and is sent again too.
4. **Draw.** The request loads the words from their file and **names no text encoder**.

**A late `/free` or a restart of ComfyUI between the steps cannot bring the encoder back beside FLUX:** the words are on disk
and the drawing request holds no encoder. So `/free` may still clear the cache, and nobody has to ask ComfyUI whether it still
holds an encoding or was started again. This was checked on a real ComfyUI without the GPU (`--cpu`, port 8190): words saved,
cache cleared, loaded again: the same to the byte; a missing file is refused at once.

**Any doubt means the CPU encoder, never a failed picture.** Each has a test with a pretend ComfyUI: no room for the encoder; no memory reading
(which failed the picture before); the encoding refused; the encoder failed or did not finish in two minutes; `/free` refused; memory not back; the words' file
not found; the drawing from the file failed. After one file that does not do, the rest of the page's pictures
go straight to the CPU. The server's log says why (`WordsOnCpu`), and so does each line of `images draw`. A ComfyUI started without
`comfy/words.yaml` (dev.ps1 passes it) draws this way too, a few seconds slower than before.

**The hard ceiling comes before a picture** (coordinator, 23 Dec). With the encoder still on the card, FLUX takes the two to
11.2-11.9 GB above idle (Phase 0, "the chosen layout"), so 33-34 GB from today's idle. (A first version of this note said 31,390 MiB.
That was wrong: it counted from the wrong start, and from the reading at which the first try was stopped.) So before the first
drawing of a page the app reads the card again and draws only if FLUX, 7,500 MiB (7,417 was the highest seen), fits under
31,500 (`Gpu.ceilingMiB`), that is from 24,000 or less. It waits up to 5 s for that. This holds for every drawing, on
either encoder, because the CPU encoder does not make FLUX smaller. If FLUX does not fit, the page has no picture, the log says why, and the
picture is tried **once more at the start of the next turn** (`Pictures.finishLastPage`). A server started again in between
forgets that, and the page stays without.

**What is left:** a program that takes memory while FLUX draws, as before; and a card that cannot be read at all, where the picture is
drawn with the CPU encoder.

The files are about 80 KB a token (tens of MB a page). dev.ps1 empties their folder each time it starts ComfyUI.

The `picture` timing now counts reading the words, so it compares with older runs; `picture-words` is that part alone.

## Marks for the picture evals (written before the run)

Head (`v2` 04d83b8e) against new, one slot, stopped at 60 minutes (`spikes/speed-34/pictures.fsx`). Half the frozen set, 52 pages:
`bell-canals`, `bell-night`, `compass-trouble`, `compass-woods`. The drawing's noise comes from the two head draws of 9 Dec
(`20261209-161932-img-base-a`, `-173908-img-base-b`), whose saved pictures are judged again with today's questions; Greyhollow is left out
because its descriptions have changed since.

| Step | Minutes |
|---|---|
| `images draw` new, memory read every .1 s | ~10 |
| `images draw` head | ~16 |
| `images judge`: head three times; new, base-a and base-b once | ~18 |

1. **Memory:** no reading in the new arm above 30,500 MiB. The run stops at the first one above.
2. **No doubts:** all 52 pages drawn, none with its words read on the CPU (`WordsOnCpu` in `drawn.jsonl`), and the memory back
   after each. The 30 s wait for the memory runs out **never**; once is a finding.
3. **Speed:** the median page (words included) at least 5 s faster than head's.
   *Changed during the run (20:25, 7 head pages drawn):* other work filled the CPU from about 20:05 to 20:21. So the mark is taken from the
   same pages clean in both arms: drawn by new before 20:05 and by head after 20:21, words included. The two head runs of 9 Dec are the
   cross-check, because the CPU was not wholly quiet after 20:21 either.
4. **Quality:** new against head, no class of `images compare` loses more than the bar: the net between base-a and base-b plus
   the judge's flips over head's three judgings.
   *Changed before new was judged (21:00):* the hour ended with head judged once and 230 of 611 questions twice. Every run is scored on
   one judging, and the flips are those among the 230, so they are undercounted and the bar is stricter for new.
5. **By eye:** every page that loses an answer against head, and ten more picked by a fixed seed: no person, likeness or
   action lost.

A mark that fails means it does not merge.

### Result (23 Dec: marks 1, 2, 3 and 5 pass; mark 4 fails on one page, which Ryan accepted)

Mark 4 goes back to its original rule (coordinator): head is judged twice more in full, and these two take the place of the part of a second judging.

Runs `20261223-200006-34-new` and `20261223-201206-34-head`, judged as `slot34` (one judging of each run: `slot34once`).

1. **Memory: pass.** Highest reading 27,798 MiB, from starts of 20,391-20,803. Head: 28,335, with other settings of Gemma at its end.
2. **No doubts: pass.** 52 of 52 pages, none read on the CPU, no 30 s wait ran out.
3. **Speed: pass, 9.9 s a page** in the quiet test (23:38; `20261223-233848-34-quiet-1` to `-234236-34-quiet-4`): median 4.9 s for new (4.8-5.2), 14.8 for head
   (14.4-15.4), 8 pages each, words included; a page with two new portraits saved 22 and 26 s (one page each). Other programs used 4.3-8.1% of the CPU in every block; over the
   whole record 6.9% on average and 12.8% at most, so the noise rule (15%) holds.

   *What the time covers.* New: the encoder comes to the card, reads the words into a file and leaves again (.8-1.0 s); a look whether FLUX.3
   fits; FLUX.3 loads, draws 16 steps, and the picture is saved. Head: the same with the words read by the CPU inside the drawing. Not in it: the
   first look at the card, sending the portraits to ComfyUI, and freeing the card, .3 s together (one saved page to the next took 5.1-5.5 s, head
   14.5-15.6).

   *What the reader feels.* The text comes no sooner. After it, the picture comes about 10 s sooner, and so do the reading aloud (it waits for the picture)
   and the moment the next turn may begin. A page with new people gains more, because each new portrait has words to read. In play the voice must also
   leave the card first, which this test does not hold; that is the same for both. The first picture after ComfyUI starts is slower (not measured alone).

   *Before that, in the evening:* on the 22 clean pages new takes 10.3 s and head 18.7 (paired median 8.5 s, 5 needed). *Corrected at 23:35:* this note
   first said 13.0 and 5.7 s. That was wrong: `Timings.page` already holds the seconds of reading the words, and they were added again.
   The cross-check cannot be made, because the 9 Dec runs kept no times, and the machine was not quiet for either arm. A quiet test decides.
   *The quiet test (written before it runs):* `pictures.fsx --quiet`, eight pages of the two bell stories in the order new, head, head, new, by
   `Timings.page`. The first page of each block also draws the portraits and is not counted. New's median must be at least 5 s below head's.
   Gemma stays loaded in eval mode for both. The run is noisy, and does not count, if programs other than ComfyUI and the test itself use more than 15%
   of the CPU on average in any block.
4. **Quality: fails, on one page.** `FiguresEnough` loses 1 of 52 and its bar is 0 (`slot34three`: head judged three times, the others once).
   Ryan accepted it as a judge's mistake (DECISIONS, 23 Dec); the mark does not move.

   | Class | New against head | Between the 9 Dec draws | Head's flips | Bar | |
   |---|---|---|---|---|---|
   | PagePresent | +2 -1 of 111 | +1 -4 | 1 | 4 | pass |
   | PageShown | +7 -5 of 326 | +15 -20 | 4 | 9 | pass |
   | PortraitShown | +1 -0 of 55 | +4 -5 | 1 | 2 | pass |
   | FiguresEnough | +0 -1 of 52 | +0 -0 | 0 | 0 | **fail** |
   | Recognisable | +3 -1 of 111 | +1 -4 | 1 | 4 | pass |
   | CastAccurate | +3 -2 of 52 | +1 -4 | 1 | 4 | pass |

   The page is `compass-woods` 2, a cast of two people and a wolf. All three are in both pictures, in the same places. The judge counted 3 in
   head's all three times, and 2 in new's, which was judged once. For noise: its count changed between judgings on 4 other head pages,
   among them page 1 of this story (2, 3, 2). Against it: it never changed on this page.
5. **By eye: pass.** Eight pages lost an answer; ten more by seed 34. The two pictures of a page are nearly the same: no person, likeness or action is lost.
   Small details differ both ways (the books in the satchel are harder to see on `bell-canals` 6).

## For work that builds on this (#371, #373)

- All prompts of a page (its own and those of new portraits) must be known before the first drawing: `paint` reads them in one request, by their exact text.
  `draw` looks its file up by `Picture.Prompt`, so never change a prompt between `readWords` and `draw`.
- The page's prompt is made in `compose` inside `illustrate`, from the people as drawn. Nothing starts before the page is stored.
- A call to Gemma between the text and the picture is safe for memory (Gemma stays loaded), but its time is added to the wait.
- `Timings.page` already holds `Timings.words`: do not add them.
- For an A/B, both builds need #34, and ComfyUI must be started by this version's `dev.ps1` (`comfy/words.yaml`). A line "words read on the CPU" in the
  draw's output, or `WordsOnCpu` in `drawn.jsonl`, means that the fast way was not used.
- Pictures from the GPU's encoder differ in small details from the CPU's with the same seed, so compare only runs drawn after #34 (or draw head again).

## Found on the way

- `Latency.firstText` was too high by the cast question's seconds (.1 s mean, .4 s p95). Fixed in fdf37bd9.
- PLAN's claim of a shared prompt prefix is not true.
