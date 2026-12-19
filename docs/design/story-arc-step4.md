# Story arc, step 4: the A/B (#211, 18 Dec)

`story-arc.md` §11, marks as written there; nothing changed after the runs. The head build is `.run/eval-head-211`
(v2 98d0a5a) and the new build is `.run/eval-new-211` (441ff79). Eval mode (Gemma 24576 / parallel 2), with two runs
side by side.

LM Studio's engine crashed by itself at 11:18 ("Channel Error"; the log holds no request body, so the stage is
unknown). When it crashed, only `arc-soak-new` was running. Every arm that had not finished was lost; those folders
are renamed `*-crashed` and were rerun (`.run/ab211b.sh`), with 0 turn failures on every arm.

Runs (`evals/runs` in the main checkout):

| Arm | Head | New |
|---|---|---|
| long a | `20261218-094743-arc-long-head-a` | `20261218-094744-arc-long-new` |
| long b | `20261218-102022-arc-long-head-b` | |
| soak | `20261218-111932-arc-soak-head` | `20261218-111932-arc-soak-new` |
| passive a | `20261218-132649-arc-pass-head-a` | `20261218-132649-arc-pass-new` |
| passive b | `20261218-135759-arc-pass-head-b` | |
| dev | `20261218-144442-arc-dev-head` | `20261218-135759-arc-dev-new` |

Readers: Sonnet subagents, fresh, the §11 rules word for word. The pairs sheet (800 KB) went to three fresh readers
with 6 pairs each, all with the same rule. Answers and keys are in `spikes/phase7/ab_readers_20261218.txt`,
`ab_pairs_key_20261218.json` and `ab_agency_key_20261218.json`; the leak hits are in `ab_leaks_20261218.txt`.

## Marks

| Mark | Head-a | Head-b | Head spread | New | Read |
|---|---|---|---|---|---|
| 1 Act progress (reported as the page each act ends on) | n/a | n/a | | no act ended: long 0 of 6 within 24 turn pages, soak 0 of 9 within 41 to 60 pages, passive 0 of 9, dev 0 of 24 | reported; see below |
| 2 Threads closed / opened, long | 50/68 = 74% | 24/42 = 57% | 17 points | 43/64 = 67% | inside the head noise |
| 3 Callbacks, long | 6 (of 136) | 12 (of 124) | 6 | 14 (of 137) | inside the head noise |
| 4 Going somewhere, blind (new chosen; mark at least 10 of 12) | 3 of 6 vs new | 1 of 6 vs new | control: head-a 6 of 6 | 8 of 12 (5 of 6 vs head-b, 3 of 6 vs head-a) | fails |
| 5 Revisions, soak | n/a | n/a | | most mid-act revisions per 10 turn pages 1.00 (greyhollow-adversarial), mean edits 1.52, throughline mid-act 0, fit read 27 of 29 yes | passes |
| 6 Agency, 20 aim pages of long-new (mark at least 18 yes) | n/a | n/a | | 13 of 20 scored 4 or 5, mean 3.65 | fails |
| 7 Stuck outside safe places, passive | 10 stuck, run 4 | 16 stuck, run 4 | 6 | 11 stuck, run 4 | passes |
| 8 Leaks, read by hand (all new runs) | | | | 0 give-aways | passes |
| 9 Health | | | | turn failures 0 and invariants 0 on every run; dev GameWords 0%, LengthOk 99.3%, OpRejectionFirst 10.9%; quiz from page 8: 94% (44/47), head-a 88% (29/33) | passes |

**Mark 1.** No act ended in any step 4 story, the soak set included, whose stories run 41 to 60 turn pages. Beats
reached: long 7 in 6 stories, soak 8 in 9, passive 2 in 9. The 45-turn smoke run of 17 Dec ended act 1 at turn page 28;
step 4's stories reach beats more slowly than that.

**Mark 4.** The control went 6 to 0 for head-a, so the reader saw a large difference between the two head runs.
Head-b's reasons say "loops" and "stalls" (head-b also has 25 stuck pages to head-a's 9, and 33% repair pages to
18%). New beat head-b in 5 of 6 pairs but head-a in only 3 of 6.

**Mark 6.** The low scores are pages that make a choice the player did not write: item 14 walks the party to the pier
after the player said they would head to a settlement, item 18 has a clumsy clatter spoil the ambush, item 20 decides
Pip's discovery. Item 9 scored 3 for an arc clue (a silver glint), though the reader wrote "choices stay theirs". The
mark has no head comparison, so it does not say whether the arc lowers agency. These are the Storyteller's liberties,
which head pages also take.

**Mark 5.** The two NOs are one story (greyhollow-cooperative, pages 43 and 56): beat a1 still has a gate sealing the
way back after the page broke the seal open. No revision dropped or reworded that beat.

**Mark 8.** 5 hits in long-new, 21 in soak-new, 8 in pass-new and 14 in dev-new. They are:
- clue leads, which are meant to be shown (and the notebook secrets made from them);
- generic phrases ("thick with the scent of", "the heart of the hold");
- place names ("of the Fog-Wreathed Alley");
- beats happening on the page that reaches them (the metric reads the arc as it stood before the page).

Soak bell-adversarial p1 is the opening's own chase, a beat played out but not marked reached. Dev bell-night s3 p9
shares only "a piece of the stolen bell", the scenario's premise. The metric counting leads as hidden is a fault of
the metric (follow-up, own commit).

## Reported, not marks

Arc counts (new): long 6 arcs, 10 beats opened, 7 reached, 0 lost, cast 2 bound of 3 due, 2 pushes, revisions front
filled 5 / drift 2, places judged 24 (1 safe). Soak 14 opened, 8 reached, 3 bound of 6, 10 pushes, revisions front
filled 7 / drift 22, places judged 33 (8 safe), 113 pages in safe places. Passive 8 opened, 2 reached, 3 pushes.

Soak, head against new (one run each, no noise): stalls 20 (147 pages) against 18 (90 pages), stuck pages 224 against
160, longest stuck run 19 against 12, callbacks 65 of 519 against 72 of 493, threads closed 105/132 against 90/116.

Judge (Qwen `qwen3.8-27b` alone, one repeat, report only; Coherence and Responsiveness are marked NOT USABLE by their controls on most runs). Every turn page of the long runs:

| Quality | Head-a | Head-b | New |
|---|---|---|---|
| Coherence | 3.88 | 3.56 | 3.82 |
| Responsiveness | 4.63 | 4.59 | 4.80 |
| Agency | 4.18 | 3.90 | 4.34 |
| Prose | 4.25 | 4.25 | 4.29 |

On all pages, the judge puts new's Agency above both heads, which suggests mark 6's 13 of 20 is about the Storyteller's liberties and not the arc. Mark 6 has no head comparison, so this stays a reading.

## Rescored after the metric fixes (19 Dec; #233, #234, #235, #237)

`rescore` of the ten runs above, offline (no model), before the fixes (v2 e2f597c) and after them (branch
`claude/angry-edison-73af35`, after the coordinator's review fixes). The "before" column is e2f597c, not the 18 Dec
scorecards: later commits had already moved some counts (pass-new leaks 8 -> 6, dev-new 14 -> 11, before any fix
here).

**Mark 3 is not blind.** Its definition (`Callbacks`) changed on 19 Dec, after these runs had been read and the mark
called. The new verdict below is a reading under a definition chosen with the results in view, not a blind test.

| Mark | Before | After | Verdict |
|---|---|---|---|
| 2 Threads closed / opened, long | head-a 50/68, head-b 24/42, new 43/64 | same | unchanged (inside the head noise) |
| 3 Callbacks, long (#237: ordinary gear left out) | head-a 6, head-b 12 (gap 6), new 14 | head-a 2, head-b 5 (gap 3), new 9 | changes from fail to pass: new is 4 above the higher head, more than the gap of 3. Not blind (above) |
| 5 Revisions, soak (#234) | 29 revisions, most 1.00 per 10 turn pages, mean edits 1.52 | same, and all 29 inferred (these builds recorded no `ArcRevised`) | unverifiable on the rate: a revision with no kept edit left no trace, so 1.00 is a lower bound at the mark's limit; mean edits 1.52 is an upper bound (a 0-edit revision lowers it), so that part holds |
| 7 Stuck, passive (#235) | new 11 stuck, unlinked run 4 | same: pass-new judged no place safe | unchanged (passes against the offline-judged heads, 10 and 16) |
| 8 Leaks (#233: leads are shown) | long 5, soak 21, passive 6, dev 11 pages | 3, 11, 2, 5 | unchanged (read by hand: no give-away); the dropped hits are the lead hits the hand read already cleared |

**Mark 3, every changed callback read by hand** (old definition: every item's name; new: kit gear and arms, SRD-named
arms and SRD item names left out). On the long runs the change adds no callback and drops 16 pages (head-a 4, head-b
8 including one page that keeps another name, new 5). Each dropped one names the party's own kit: a mace, shield,
breastplate, longsword, shortsword, warhammer or torch held in hand ("Bram swung his longsword through the murk"), and
one is "shield" as a verb ("to shield his face"). None is a story thread coming back. On the other runs the change also
adds none; it drops SRD names only (shield 23, longsword 7, breastplate 6, warhammer 5, shortsword 5, mace 3,
halberd, torch, dagger, club, rope, light crossbow), and on 10 pages it keeps the page for another name ("Rusted
Shield", "Salt-crusted Rope", "The Broken Gate"). Callbacks after the fix: soak head 39, new 50; passive head-a 1,
head-b 2, new 2; dev head 4, new 7.

Reported, not marks: drift pushes long 2 -> 0, soak 10 -> 3, passive 3 -> 0, dev 3 -> 0 (the rest are `WaitPushes`:
2, 7, 3, 3; every push checked against drift recomputed on its page). Bind rate in cast entries: long 2/3, soak 3/8 ->
3/5, passive 1/1, dev 5/6 -> 5/5. Stuck pages on every turn page (#235): soak-new 160 -> 183, dev-new 10 -> 12 and
long-new 11 -> 13 (pages in safe places now count; 113, 37 and 11 safe pages); heads unchanged. UnknownNames:
long-head-a 0 -> 1 ("Each"), long-head-b 1 -> 2 ("Thud"): capitalised words, not names.

Mark 3 caveats beyond blindness: one run per arm and a gap from two head runs; marks 2 and 3 are partly met by
construction (the plotter is asked for a callback, and the arc sites clue things that count as names). Mark 4 (blind,
fails) and mark 6 (fails) are unchanged.
