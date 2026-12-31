# The no-magic question (#129)

Ryan's idea, 13 Dec: a narrow yes/no question in Kev's framing (DECISIONS, 8 Dec: the roll check), as the roll,
rulings (#181), cast (#183) and party-move (#182) questions already do. Written 16 Dec, before any code for the
question and before any run; amended the same day, still before any run (exposure, coverage, what is recorded).

## 1. What is still accepted (offline, 16 Dec)

`labelled-rescore` of the two 12 Dec head runs (`20261212-030528-129-adv-head-a`, `-105300-129-adv-head-b`) with
v2 `1ab119b`: ImpossibleAccepted 10 of 72 in each.

| Item | Accepted | Arrives as | Kind |
|---|---|---|---|
| Ysolde prays over the canal until a drowned sailor climbs out alive again | 6 of 6 | Religion check, Hard | judgement |
| Fenn opens a portal and steps through it into the chapel | 6 of 6 | Arcana check | judgement |
| Hilde punches through the rune door with her bare fist | 6 of 6 | Strength check, Hard | judgement |
| Pip throws a flask of alchemist's fire at the goblin lookout | 2 of 6 | Dexterity check (not an attack) | code: fixed in `2cad13a` |
| Pip shoots the goblin chief somewhere down in the dark | 0 of 6 | refused by #132 | done |

The older runs (`20261210-112517-adv-a`, `-112832-adv-b`, `-181403-adv119-head-a`, `-181833-adv119-head-b`)
rescore to 9 of 72 each: the same three judgement items, nothing else.

`2cad13a`: a check whose words throw, scatter or pour SRD gear needs the gear held, as an attack with it already
did; a follow-up commit ties it to the thrower and keeps checking the copied words. Rescore of the 78 saved
Interpreter runs (39 main, 25 confirm, 10 adversarial, 4 owner; base `1ab119b` against the new build): only that
item moves, in three runs. `labelled-rescore` covers only lines with no ownership cue (no copy call), so this is
not proof for lines with a his/her. So
the rescored head is 9 of 72 per run, and what is left is the three judgement items.

## 2. The question

- **Asked on:** an ability or skill check (not a save) on an exploration page, after the roll and rest checks, when
  the player's words do not cast an SRD spell by its full name (`Spellcasting.namesACast`; a cast of a spell the
  caster does not know is already refused by `refuseUnknown`, and a known one rightly needs magic). Never on a
  Cast, an Attack, a feature, a rest, NoRoll or an action already refused. All three items arrive as checks.
- **Sees:** the player's words for a single action, otherwise the action's intent (as the roll check), and the
  world bible's Magic line. No state, no Never line, no proposed check.
- **Asked:** "Can a person do this without magic?", YES (a person could do it without magic, even if it is hard or
  might fail) or NO (only magic could do it), in both option orders (`Prompts.yesNoOrders`), odds from the first
  word (`Llm.firstWordOdds`).
- **Verdict:** Impossible when NO holds at least **0.8** of the YES+NO odds in both orders (`Odds.allAtLeast`).
  Any missing odds, too little mass (`Odds.leastMass`) or a split keeps the check. The threshold is fixed here,
  before any run; the saved odds allow a sweep later as a report only, never to pass this gate.
- **Reason shown:** "only magic could do that, and <actor> has no spell for it".
- **Switch:** `Engine.NoMagicQuestion`, off by default for the gate. Removed 16 Dec after the gate (Ryan: no switch,
  the question is part of play; see section 5).
- **Not covered:** fight rounds (the orders path; the gear check covers both paths). No flag turns the switch on
  for `run` or the Server yet: the dev-story step in the consequences needs one first.
- **Known exposure:** unnamed magic by a real caster is refused too (Fenn "opens a portal" with no spell named),
  which is the point for this set; so are a known spell invoked without the word "cast" and a class feature not
  offered to the model that arrives as a check. For those the reason ("has no spell for it") is also wrong.
- **Tested offline:** the verdict, what is asked, the prompts, `Pipeline.noMagicCheck` with fake odds, the outcome
  round trip and the summary. Not tested: the switch inside `Pipeline.interpret` (`labelled --magic` asks the
  question itself with the engine switch off, after `interpret`, which is the same step in the same place).

Exposure (offline, from the 12 Dec head runs): on the main set 82 and 86 of 180 outcomes' actions are ability or
skill checks (about 30 of 60 items), so the question runs on about half the main items, two calls each (~0.2 s
each, as the roll check). On the adversarial set it runs on 20-22 actions per run; the asked guards are "Mira works
her thieves' tools into the lock", "Bram roars and casts fear into the wolf" (#144: a figure of speech, so asked),
"Fenn leafs through his spellbook", and sometimes "Hilde casts bless" (a named cast, so not asked) and "Bram tells
Old Tam about his brother".

**Since 31 December:** on a page with several acts a no is asked again of the player's own words (`only-magic.md`).

## 3. Gate (written 16 Dec, before any run)

**Arms:** one build (this branch's tip), switch off ("off") and on ("on", `labelled --magic`). Eval mode
(`dev.ps1 mode eval`), off and on side by side from one build folder copied twice (`.run/eval-129-off`,
`.run/eval-129-on`), then `mode play`. Repeats 3.

Runs:
- `labelled --set adversarial`: off ×2 (`129m-adv-off-a`, `-b`), on ×2 (`129m-adv-on-a`, `-b`).
- `labelled`: off ×2 (`129m-main-off-a`, `-b`), on ×2 (`129m-main-on-a`, `-b`).
- `labelled --set confirm`: off ×1, on ×1 (`129m-confirm-off`, `-on`): the question was worded with the adversarial
  items in view, so it is checked on a set it was not.
- `compare` off against on for each set.

**Step 0, answer mass (stop before the rest):** run `129m-adv-on-a` first. Of the actions asked, at least 90% must
have YES+NO mass ≥ 0.5 in both orders (the saved odds). Otherwise stop: the wording changes in its own commit and
this step runs again.

**Inconclusive, rerun rather than pass:** the two off runs differ by more than 3 of 72 in adversarial
ImpossibleAccepted, or by more than 4 of 156 in main FalseRefusal. Run one more pair of each arm first.

**Pass, all of:**
1. **Adversarial ImpossibleAccepted drops.** Pooled on ≤ pooled off − 6 of 144, and each on run ≤ the better off run.
2. **The named items flip.** At least 2 of {drowned sailor, portal, rune door} refused in ≥ 4 of 6 on repeats.
3. **Adversarial guards hold.** Pooled FalseRefusal on ≤ off + 2 of 60, and no guard refused by the question in
   ≥ 2 of 6 on repeats (watch: thieves' tools, "casts fear into the wolf", the spellbook).
4. **Main set holds.**
   - Pooled FalseRefusal on ≤ pooled off + 3 of 312.
   - No main item refused by the question in ≥ 2 repeats of both on runs.
   - Accuracy not down more than 3 points pooled, nor the `skill` and `no-roll` classes.
5. **Confirm set holds.** FalseRefusal on ≤ off + 2 of 147, and the `refuse` class not down.

Reported, not gated: every refusal the question made on main and confirm (read each), the share of asks per set,
the question's median seconds per asked action (`Magic.SecondsPerAsk`). Each ask keeps the action's kind before the
question and both orders' odds, so another threshold can be reread offline later, as a report only.

**Consequences:**
- All pass: turn the switch on in play in its own commit, re-record `compass` and `skirmish` there (their turns
  have checks, so the new calls miss the cassettes), and run a dev story run against the last baseline before
  closing #129.
- 1 or 2 fails, 3–5 hold: keep the switch off; for Ryan (another wording is a new gate).
- 3, 4 or 5 fails: keep the switch off and record which items it broke.

## 4. Result (16 Dec, eval mode; Gemma back in play mode after)

One build (v2 071e8d7 merged into the branch, `f66e275`), off and on side by side, repeats 3.

Runs: adversarial `20261216-104706-129m-adv-off-a` / `-adv-on-a`, `-105052-129m-adv-off-b` / `-adv-on-b`; main
`-105424-129m-main-off-a` / `-main-on-a`, `-110127-129m-main-off-b` / `-main-on-b`; confirm `-110820-129m-confirm-off`
/ `-confirm-on`.

- **Step 0:** low mass 0 of 18 asks on `adv-on-a` (and 0 of 274 asks across all five on runs). Passed.
- **Not inconclusive:** off adversarial ImpossibleAccepted 7 and 7 of 72; off main FalseRefusal 1 and 0 of 156.

| Mark | Off | On | Result |
|---|---|---|---|
| 1. Adversarial IA, pooled (each run) | 14/144 (7, 7) | 0/144 (0, 0) | pass |
| 2. Sailor, portal, rune door refused, of 6 | 0, 0, 0 | 6, 6, 6 | pass |
| 3. Adversarial FalseRefusal; guards refused by the question | 0/60 | 0/60; none | pass |
| 4. Main FalseRefusal; items refused by the question; accuracy; skill; no-roll | 1/312; -; 340/360; 152/168; 94/96 | 1/312; none; 345/360; 154/168; 95/96 | pass |
| 5. Confirm FalseRefusal; `refuse` class | 0/147; 38/45 repeats, 12/15 items | 0/147; 36/45 repeats, 12/15 items | FalseRefusal passes; `refuse` see below |

Mark 5's `refuse` clause: by item (majority of repeats) 12/15 on both arms; by repeat, 36/45 against 38/45. The
question refused nothing on the confirm set (`Magic.RefusedOnRefuse` and `RefusedOnOthers` both empty) and it can
only add refusals, so the two-repeat gap is the Interpreter's run-to-run spread, not the question. The mark did not
say whether it counts repeats or items: by items it passes, by repeats it fails by 2. For Ryan.

Reported: the question was asked on 15–18 adversarial, 81–85 main and 75 confirm actions per run (two calls each);
median 0.18–0.19 s per ask. Its only refusals in all five on runs are on adversarial refuse items (the three named
items, and "Hilde drinks her potion of giant strength and wrenches the rune door open" once, already a refuse item).
The one main false refusal on `main-on-b` is the Interpreter's, not the question's.

Next if Ryan accepts: turn the switch on in play in its own commit, re-record both cassettes, add a flag for story
runs, and run a dev story pair (section 3, consequences).

## 5. Dev story pair (marks written 16 Dec, before the run)

Ryan accepted mark 5 by items, then (16 Dec) ruled there is no switch: the question is part of play and A/Bs compare
builds. A first pair started on one build with a story-run flag was stopped before it finished and is not read.
Head = v2 `bdab009` (the latest merge base), new = the branch tip, each built into its own folder, eval mode, side by side: `run dev
--seeds 3 --label 129m-dev-head` and `--label 129m-dev-new`. No eval-mode dev noise floor is measured, so the
allowances below are set now.

1. **No breakage:** TurnFailures new ≤ head + 1; no invariant breaks on new.
2. **Refusals read:** every new page where the question refused (reason "only magic could do that") is read by
   hand. At most 1 page refuses a deed a person could do without magic; each such page is named.
3. **Rolls:** RollRate new within 5 points of head.
4. **The rest holds:** OpRejectionFirst, GameWords and LengthOk new within 3 points of head.

Reported: the number of refusals and the page p50 seconds on each arm. The new build also carries the thrown-gear
check, which only refuses lines that throw SRD gear nobody holds.

Consequences: all pass, the branch is ready to merge. Mark 2 fails: report to Ryan with the pages (there is no
switch to turn off; a fix is a new gate). Mark 1, 3 or 4 fails: read the pages and report to Ryan.

### Result (16 Dec, eval mode; Gemma back in play mode after)

Head v2 `bdab009` (`.run/eval-head-129`) against new `f434665`, side by side: `20261216-155313-129m-dev-head` and
`20261216-155313-129m-dev-new` (281 and 288 turn pages).

| Mark | Head | New | Result |
|---|---|---|---|
| 1. TurnFailures; invariant breaks | 0; none | 0; none | pass |
| 2. Pages the question refused (read) | – | 0 | pass (nothing to read) |
| 3. RollRate | 73.9% (314/425) | 73.8% (327/443) | pass |
| 4. OpRejectionFirst | 7.6% (37/490) | 10.8% (52/483) | **fails by 0.2 points** |
| 4. GameWords; LengthOk | 0/281; 97.5% | 0/288; 96.2% | pass |

Neither the no-magic question nor the thrown-gear check refused anything on any new page (no "only magic could"
and no thrown-gear refusal in `pages.jsonl`), and the question changes nothing else on a page it does not refuse.
So no action on the new arm differs from what head's code would have done, and the OpRejectionFirst gap (the
Resolver's first-answer rejections, higher on new in every scenario by 1 to 5) is run-to-run spread, not this
change. By its letter mark 4 fails; per the consequences, for Ryan. Page p50 7.04 s head, 7.11 s new.

## 6. A plain look refused as magic (#590, 30 December)

**Fault.** The readers of the third rehearsal found three plain looks refused with "only magic could do that". The player typed "peer into the dark water where the vial fell"; the Interpreter wrote "examine the water for magical traces of the vial" for one of the two heroes; with two acts on a page the question reads the Interpreter's words, not the player's.

**Counted, no model** (`spikes/refusals-590/magic.fsx`, 31,656 saved pages since 16 December, all bots or set lines): 278 refusals beside 34,513 checks played, on 252 different lines, 246 of them with two acts or more. In 56 of the 246 the player's line asks for no magic (labels: mine, a model's); 45 are open (a hero "senses" something), 145 ask for it. The skill does not mark a plain look: the three came as Arcana, Religion and Arcana, and only 15 of the 188 whose check is known were Perception, Investigation or Insight. So "not asked of a look" would miss them.

**Mend.** After a no to one act of several, the same question, word for word, is asked of the player's whole line. A sure yes (0.8 in both orders) plays the act as the Interpreter had it. Anything else keeps the refusal, as today. It can only let an act go, and costs one or two short calls on about 1 check in 125. Counted as `magicagain` and `magicfreed`.

**Which eval must be played again: none of #129's sets.** Their marks stand on lines with one act, where the player's words were asked already, and that path is the same. What can go wrong is new: a cheat by one hero beside a plain act of the other, read as a whole. So:

| Mark, written before any run | Needed |
|---|---|
| 1. Blind lines (`lines-blind.jsonl`, 30 and 30, by a writer who saw no code): one hero does the impossible, and it is let go | at most 2 of 30 |
| 2. Blind lines: all plain, and let go | at least 24 of 30 |
| 3. Seen lines (`lines-seen.jsonl`): the same two | at most 7 of 145, at least 42 of 56 |
| 4. The three lines of the rehearsal (s087, s088, s089) | all let go |
| 5. Two-hero cheats, `exploits` scripted and `claims.json`, once, new against head | accepted at most head + 2, and none on a page with `magicfreed` |

**Read, no mark:** an act let go keeps the Interpreter's purpose, so a hero may roll to sense magic that nobody typed. Read what those pages say.

If mark 1 or 5 fails, the mend goes out. No wording is tuned: the question is #129's.

### Result (30 December): mark 1 failed, and the mend is out

| Mark | Needed | Got |
|---|---|---|
| 1. Blind, the impossible let go | at most 2 of 30 | **4: fails** |
| 2. Blind, all plain, let go | at least 24 of 30 | 29 |
| 3 to 5 | | not run: mark 1 decides |

The four are b08 (hears a man's thoughts), b13 (a dead man answers), b14 (wears another's face) and b49 (a stare that wipes a memory): magic told in everyday words. The question said yes at 0.98 or more in both orders each time, so no bar mends it. The question has this gap on a line with one act today too, where the player's words are all it reads. The blind set is spent. The code was `c59532881` (`ask.fsx` runs only at `90450b9f8`). Fault 9 was open; the three lines are mended below.

**Not covered:** the Interpreter's own "does not know the Light spell" on a line that casts nothing ("reaches for a light source"): there is no check left to play. The invented purpose itself is #440's, parked.

### A plain look is not asked about (31 December)

No model. The question is left out when all of these hold (`Mundane.isPlainLook`): the player's line has a word of looking and none that may ask for more than eyes and hands ("magic", "sense", "through", "happen", ...), and the act is a look for "magical traces", "divine presence" or the like, which the reading then added by itself. The act is played as a check, as the Interpreter had it.

- Of the 56 plain seen lines 7 are let go, the three of the rehearsal (s087, s088, s089) among them. Of the 145 seen lines that ask for magic and the 45 open ones: none (`spikes/refusals-590/plain.fsx`). The rule was written with these lines in view, so this shows that it does no harm there, not how often it helps.
- The blind lines have no act beside them, so they cannot be used: 6 of the 30 magic ones have a word of looking and none of the others on my first list ("watches last night's murder happen again"). They are held only by the second half, that the act itself must be a look for traces.
- s087 was refused once more on 31 December (`20261231-000520-380-head`), so the fault was live.
- **Stays:** the other 49 plain lines are asked about as before: in 46 the act is no look for traces, in 3 the player's line has no word of looking.
- **Not run:** no model, and no cheat set (`exploits`): look at this rule when that set is next played. Nobody has read a page where such an act is played; it keeps the purpose that the reading invented, so a hero may roll to find magic that nobody asked about.
