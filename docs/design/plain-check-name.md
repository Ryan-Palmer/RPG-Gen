# A name for the plain ability check (#351)

The Interpreter writes "Athletics to climb the slick wall" as its reason, then a plain Strength check. The hero's training is
lost. `docs/design/forced-names.md` (#317) has the rule behind it: the grammar turns the start of one word into the only name
that begins the same way.

## 1. What the saved runs show

`dotnet fsi spikes/skill-351/look.fsx <runs folder> <out.tsv>`, all saved runs, each distinct intent and reason once, 23 Dec.

- About 640 of 7,400 checks are plain ability checks: 299 Strength, 238 Dexterity, 71 Constitution, 31 others.
- **Raw force** (heaving a stone, prying, holding a weight) is the only common use where plain is right. A sample of 110 of the
  Strength checks, read by eye, holds many climbs, swims and struggles to stand too, which are Athletics or Acrobatics.
- The Dexterity ones (90 read) are mostly footing on wet stone, scrambling and snatching: Acrobatics or SleightOfHand. No line
  needed a plain Dexterity check.
- So the loss is wider than the 49 reasons that name the skill. Those are the ones where the model's own words prove it.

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

`pick.fsx` drew saved story lines since 16 Dec at random, by the kind written then (160 a set, half of them once written as a
plain check). Two readers labelled them apart, seeing the line and the page before it but not the kind. A line stays only where
they agree. A drawn set holds few lines of raw force, so written lines on the fixtures were added: the seen ones by me, the
blind ones by a fresh writer who knew neither the fault nor the cure.

| Set | Athletics or Acrobatics | Raw force | Another skill | No roll needed |
|---|---|---|---|---|
| seen | 30 | 16 | 12 | 82 |
| blind | 44 | 27 | 10 | 86 |

The name was chosen and built before I saw the blind lines. I have read the written half of them since; the name does not change
because of them. `replay.fsx` asks each line as head and as this build, turn about, and reads the raw answer.

## 4. Marks (written before any run)

**Seen set**, once each: goes on to the blind set if plain checks on Athletics and Acrobatics lines are at most half of head's,
and plain checks on raw force are at least two thirds of head's. If not, the cure is thought over again, and the blind set waits.

**Blind set**, two repeats each, both repeats added up:

1. **Skill kept:** on the 88 Athletics and Acrobatics answers, plain checks are at most half of head's and at most 9. If head
   writes fewer than 10, the set cannot show the cure, and that is the result.
2. **Named and lost:** of the reasons that open with Athletics or Acrobatics, at most 1 is written plain.
3. **Plain still right:** on the 54 raw-force answers, plain checks are at most 5 fewer than head's.
4. **No more needless rolls:** on the 172 answers that need no roll, rolls are at most 5 more than head's, or the difference
   between head's own two repeats if that is larger.
5. **Still rolled:** Athletics, Acrobatics and raw-force answers with no roll are at most 3 more than head's.
6. **Other skills:** right on at most 2 fewer of the 20 answers than head.

**Guards**, head against new, three repeats: `labelled` on the tuning set, `--set confirm` and `--set fight-orders` (the orders
prompt has the same name). No class loses more than 2 items by `compare` (the rule in `docs/evals.md`).

A mark that fails is recorded and not moved.

## 5. Not proven yet

"Athletics" seems to start as the token "Ath", which the grammar bars for both names, and Arcana lost none of 6. So the shared
"A" may not be the whole cause. The replay prints the odds from before the grammar where each kind of check begins. They show
whether the model wanted a skill there, and whether "Balance" or "Bluff" now leads to `BareAbility`.
