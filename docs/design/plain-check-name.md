# A name for the plain ability check (#351)

**Not built (24 Dec).** The code, the tests and the scripts named here are on `claude/vigilant-khorana-d4fe92`, commit `4ef05cbd`, not merged.
Here are only this note, the second try (`one-check-list.md`) and the two sets, `spikes/skill-351/seen.tsv` and `blind.tsv`.

The Interpreter writes "Athletics to climb the slick wall" as its reason, then a plain Strength check. The hero's training is
lost. `docs/design/forced-names.md` (#317, on branch `claude/ready-322-ed89d8`) has the rule behind it: the grammar turns the start of one word into the only name
that begins the same way.

## 1. What the saved runs show

`dotnet fsi spikes/skill-351/look.fsx <runs folder> <out.tsv>`: the runs that keep the Interpreter's raw answer (21 to 23 Dec), each
distinct intent and reason once.

- 639 of 7,528 checks are plain ability checks: 299 Strength, 238 Dexterity, 71 Constitution, 31 others.
- 26 reasons open with Athletics or Acrobatics, and 14 of them are plain. #317's count over all runs since 7 Dec, which also reads
  the stored checks, is 49 of 99.
- **What the plain checks should have been:** two readers, who did not see the kind, agreed on 108 of 160 lines once written as a
  plain check. **68 need no roll at all**, 26 are Athletics or Acrobatics, 7 are raw force and 7 are another skill.

So a lost skill is the second fault here, not the first: most plain checks in this sample are needless rolls. A new name does not
aim at those. It must not make them worse (mark 4), and they are a ticket of their own (#403).

The rules (SRD 5.2.1) allow both for force: Strength covers lifting and breaking, and Athletics covers breaking something. Our
prompt gives force to the plain check, and that stays.

## 2. The cures compared

| Cure | Code | For the model | Verdict |
|---|---|---|---|
| **A name that begins like no skill** (`BareAbility`) | One attribute on the case, one helper in `Schema.fs`, three prompt words | Same choices | **Chosen** |
| One closed choice of skill, with "none" | A second shape for every check, a reader for both, prompts rewritten | One level fewer | Not now: "Strength" is then refused and may become "Stealth", the same fault again. The next step if the name fails |
| Code reads the skill from the reason | A search for skill names in the model's prose | Same choices | No: a decision is a closed choice |
| No plain check at all | Less code | One choice fewer | No: raw force would always get training, and the issue keeps it |

No skill, save or other kind of check begins with B. `Raw...` would share its R with Religion, `NoSkill` its N with Nature.

The F# case and the stored JSON stay `AbilityCheck`; both names are read. `[<JsonName("AbilityCheck", "BareAbility")>]` writes
the first, and `Schema.fs` offers the last. #317 can rename `Attack` the same way. The attribute needs the FSharp.SystemTextJson
package, which the Engine already uses, in Core.

## 3. The sets

`pick.fsx` drew saved story lines (21 to 23 Dec) at random, by the kind written then (160 a set, half of them once written as a
plain check). Two readers labelled them apart, seeing the line and the page before it but not the kind. A line stays only where
they agree. A drawn set holds few lines of raw force, so written lines on the fixtures were added: the seen ones by me, the
blind ones by a fresh writer who knew neither the fault nor the cure.

| Set | Athletics or Acrobatics | Raw force | Another skill | No roll needed |
|---|---|---|---|---|
| seen | 30 | 16 | 12 | 82 |
| blind | 41 | 27 | 10 | 84 |

The name was chosen and built before I saw the blind lines. I have read the written half of them since; the name does not change
because of them. `replay.fsx` asks each line as head and as this build, turn about, and reads the raw answer.

## 4. Marks (written before any run)

**Changed on 23 Dec after a review, still before any run.** The first marks (e01531d1) let a climb that became a Strength save pass,
dropped lines with no answer from the totals, and counted two repeats at temperature 0, which are the same answer twice, as twice the
evidence. Now: the right skill must rise, every line counts, and each set runs once. The limits are the old ones halved, rounded down.
Five blind lines went: three on pages that the seen set also uses, and two about holding a crate, which may be force.

The replay asks at temperature 0; play uses 0.2. The guards run as play does.

**Seen set**, once: goes on to the blind set if, on Athletics and Acrobatics lines, head writes at least 5 plain checks and this build
at most half as many, the right skill rises by at least half of that fall, and plain checks on raw force are at least two thirds of
head's. If not, the cure is thought over again, and the blind set waits.

**Blind set**, once:

1. **Skill kept:** on the 41 Athletics and Acrobatics lines, plain checks are at most half of head's and at most 4, and the right skill
   rises by at least half of that fall. If head writes fewer than 5 plain, the set cannot show the cure, and that is the result.
2. **Named and lost:** no reason that opens with Athletics or Acrobatics is written plain. It says nothing if head writes fewer than 3.
3. **Plain still right:** on the 27 raw-force lines, plain checks are at most 2 fewer than head's.
4. **No more needless rolls:** on the 84 lines that need no roll, rolls are at most 2 more than head's.
5. **Still rolled:** Athletics, Acrobatics and raw-force lines with no roll, no act or no answer are at most 1 more than head's.
6. **Other skills:** right on at most 1 fewer of the 10 lines than head.

**Guards**, head against new, three repeats: `labelled` on the tuning set, `--set confirm` and `--set fight-orders` (the orders
prompt has the same name). No class loses more than 2 items by `compare` (the rule in `docs/evals.md`).

A mark that fails is recorded and not moved.

## 5. Not proven yet

(Answered in section 6: the shared "A" is not the main cause.) "Athletics" seems to start as the token "Ath", which the grammar bars for both names, and Arcana lost none of 6. So the shared
"A" may not be the whole cause. The replay prints the odds from before the grammar where each kind of check begins. They show
whether the model wanted a skill there, and whether "Balance" or "Bluff" now leads to `BareAbility`.

## 6. The seen run (24 Dec, 00:50): one mark failed

Log: `.run/351/seen.log` (not committed). One run each, 140 lines.

| | Head | `BareAbility` | Mark |
|---|---|---|---|
| Athletics or Acrobatics (30): written plain | 11 | 2 | at most 5: **passed** |
| the same: right skill | 19 | 27 | up by at least 5: **passed** |
| Raw force (16): written plain | 12 | 2 | at least 8: **failed** |
| the same: written Athletics | 3 | 13 | |
| No roll needed (82): rolls | 55 | 56 | none on this set |
| Other skills (12): right | 8 | 8 | none on this set |

So the name mends the lost skill and takes the plain check away from raw force. **The blind set was not run**, and stays unspent.

**What the odds show** (they are from before the grammar; an answer can hold several checks):

| | Head | `BareAbility` |
|---|---|---|
| First check of an answer, written plain | 16 of 134 | **0 of 134** |
| Later checks, written plain | 47 of 83 | 12 of 85 |

- **The new name cannot be reached first.** There the model wants a small-letter key: `skill` (median 0.78 on raw force, 0.91 on a
  climb), then `ability` (0.07 on raw force, 0.01 on a climb). The grammar bars both. What is left goes to our names, and
  `AbilityCheck` seems to take it from `ability`; `BareAbility` takes it from nothing. So the model does read force differently, and
  the new name hides that.
- **#351 is mostly not a swallowed word.** On 43 of head's 47 later plain checks, `Ability` itself was the likeliest, and on one it
  was "Ath". The model chose that name; the grammar did not force it.

Another name has the same trouble. What is left of section 2 is the shape: one closed choice that offers the skills and raw strength
side by side. It needs a note, marks and a seen run of its own.

#317's probe (23 Dec, 12 saved pages that had lost the skill) agrees: 6 wrote a plain check again, and on 5 of those "Ability" was the
likeliest token (0.68 to 0.94), against at most 0.03 for "Ath". On the sixth it was `skill` in small letters. Neither of #317's cures
goes on, so nothing there will remove #351.
