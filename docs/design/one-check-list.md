# One list of checks (#351)

**Not built (24 Dec).** The code, the tests and the scripts named here are on `claude/vigilant-khorana-d4fe92`, commit `4ef05cbd`, not merged.
Here are only this note, the first try (`plain-check-name.md`) and the two sets, `spikes/skill-351/seen.tsv` and `blind.tsv`.

The Interpreter often writes a plain Strength check for a climb, and the hero's Athletics is lost. A new name for the plain check
cured that and took the plain check away from raw force (`plain-check-name.md`, section 6). This note is the second try.

## 1. The cause, and the change

Today the model picks a kind of check (`SkillCheck`, `AbilityCheck`, `SavingThrow`) and then the skill or the ability. When it picks
the kind, it has not named the skill yet. The odds show that it wants to write neither name there, or that it likes `AbilityCheck`
for its own sake.

**The change:** `check` is one name from one list: the 18 skills, the 6 abilities, and `SavingThrowStrength` to `SavingThrowCharisma`.
Athletics and Strength stand side by side, and choosing one is the whole decision.

- Every choice is a string. A bare string among objects would always be chosen (`Turn.fs`), so the saves are names too. "Saving"
  is also the word the model reached for where it wanted a save.
- The names that share a beginning (Perception, Persuasion and Performance; Insight and Investigation) shared it before.
- **Code:** the list is `Rules.checkNames`. `Schema.fs` offers it, and `Json.fs` reads it. Core and the stored stories keep
  `CheckKind` in its old shape, and both shapes are read.
- **Prompts:** the Check lines of the Interpreter and the orders call name the checks in place of the three kinds.
- **Schema:** the Interpreter's goes from 5,515 to 3,745 characters on the first seen line (32% shorter). Only the checks differ.
- **Cassettes:** `compass` and `skirmish` must be recorded again, since the prompts and schemas change.

## 2. The sets

The same as before: `spikes/skill-351/seen.tsv` (140 lines) and `blind.tsv` (162 lines, never run). I have read the written half of
the blind lines, but no answer to any of them. Each arm's requests are made by its own build (`requests.fsx`; head is v2
f219c41d), and `replay.fsx` asks them turn about, once, at temperature 0.

## 3. Marks (written before any run)

**Two errors, two bars.** A hero with Athletics who climbs on bare Strength loses 2 to 6 points of their own on the roll: the player
chose that training, and it is taken away. A heave read as Athletics gives a trained hero those points where a strict DM would not, and
costs an untrained hero nothing. The rules also let Athletics break things. So a lost skill may happen on 1 line in 10, and raw force
may be read as a skill on half of its lines.

| | Seen (30 / 16 / 12 / 82) | Blind (41 / 27 / 10 / 84) |
|---|---|---|
| 1. Athletics and Acrobatics lines written plain | at most 3 | at most 4 |
| 2. The same lines with the right skill | at least 24, and no fewer than head | at least 33, and no fewer than head |
| 3. Raw force written plain | at least 8 | at least 14 |
| 4. Both groups: no roll, no act or no answer | at most 1 more than head | at most 1 more than head |
| 5. Both groups: a saving throw | at most 1 more than head | at most 1 more than head |
| 6. Another skill: right | at most 1 fewer than head | at most 1 fewer than head |
| 7. No roll needed: rolls | at most 2 more than head | at most 2 more than head |

If head writes fewer than 5 of the Athletics and Acrobatics lines plain, the set cannot show the cure, and that is the result.

**The blind set** runs once, only if every seen mark holds. Then the **guards**, head against new, three repeats: `labelled` on the
tuning set, `--set confirm` and `--set fight-orders`. No class loses more than 2 items by `compare`. The guards run as play does, at
temperature 0.2.

A mark that fails is recorded and not moved.

**Mended after a review, before any run (24 Dec):** the prompts said "a bare ability where no skill fits", which is a new rule that
leans to skills, not only a new shape. They now say "a raw ability", as head does.

**What the guards cannot see:** their labels take Strength or Athletics for raw force, and score a Strength save as Strength. Only the
replay shows those, and it does not ask the orders prompt. So the check answers of `fight-orders` are also read by hand for saves and
for lost skills. A line whose answer holds two checks for the hero can count twice in the totals; if a mark is close, the lines decide,
and such a line counts against the change.

## 4. The seen run (24 Dec, 03:03): two marks failed

Log: `.run/351/seen2.log` (not committed). 140 lines, once in each arm.

| | Head | One list | Mark |
|---|---|---|---|
| 1. Athletics and Acrobatics (30): written plain | 11 | 4 | at most 3: **failed** |
| 2. The same: right skill | 18 | 25 | at least 24: passed |
| 3. Raw force (16): written plain | 11 | 11 | at least 8: passed |
| 4. Both groups: no roll, no act or no answer | 0 | 0 | at most 1: passed |
| 5. Both groups: a saving throw | 1 | 1 | at most 2: passed |
| 6. Another skill (12): right | 7 | 9 | at least 6: passed |
| 7. No roll needed (82): rolls | 57 | 60 | at most 59: **failed** |

Each failed mark missed by one line. I read the lines: no double count explains either miss. **The blind set and the guards were not
run**, and the blind set stays unspent.

- **The lost skill (mark 1).** Three of the four plain lines were right in head: pulling a person up or holding on to one. The odds there
  were close (Strength 0.52 to 0.68, Athletics 0.31 to 0.47). The fourth is plain in both arms.
- **Raw force** keeps its plain check, which the first try took away.
- **The needless rolls (mark 7).** #403 is the wider fault: head already rolls on 57 of these 82.
- **What this cannot say:** each arm was asked once, and the noise between two runs of one arm was not measured. So the run does not
  show whether three more rolls, or one plain line over the bar, is the change or chance. The marks stand as written.

## 5. The noise: two more runs of each arm (written before they run)

The failure in section 4 stays as it is. These runs ask whether its two misses are larger than the noise. Nothing is reworded: the same
requests, temperature 0, one arm for each job (`replay.fsx head|new <requests>`). The run of section 4 counts as the first of three.

**How they are read.** For each mark: the mean of an arm's three runs, and its spread (highest less lowest). All of these must hold:

- **The gain in right skills (mark 2) holds:** the one list's lowest run is above head's highest, and its mean is at least 5 lines up.
- **Needless rolls (mark 7) are inside head's own spread:** the one list's mean is no higher than head's highest run. If head does not
  move at all, its mean must be no higher than head's.
- **Nothing else is lost:** on its mean, the one list is still inside marks 3 to 6 of section 3, against head's mean.

Then new marks are written from this noise and committed, and the blind set runs once, with the guards. The new marks will have been
written after the seen results, so only the blind set can pass the change. If any one does not hold, #351 stops and stays open.

**A limit, known before the runs:** at temperature 0 two runs differ only by what LM Studio does not repeat exactly. Play is at 0.2 and
will move more, so this spread is a low estimate of the noise in play. That makes the reading stricter, not kinder.

### Changed before any of those runs started: play's temperature

None of the four runs above had started. They are replaced by **three fresh runs of each arm at temperature 0.2**, the Interpreter's
in play, since repeats at 0 cannot show play's noise. The requests are the same but for the temperature. The failed run of section 4 was
at 0; it stays recorded and is **not** counted with these.

The three rules above stay as written, now on these three runs of each arm. The limit named above no longer applies.

## 6. The noise runs (24 Dec, temperature 0.2): one rule failed, and #351 stops

Logs: `.run/351/noise-<arm>-2.log` to `-4.log` (not committed). Three runs of each arm, no errors.

| | Head | Mean (spread) | One list | Mean (spread) |
|---|---|---|---|---|
| 1. Athletics and Acrobatics (30): written plain | 10, 12, 9 | 10.3 (3) | 3, 3, 3 | 3.0 (0) |
| 2. The same: right skill | 19, 18, 20 | 19.0 (2) | 25, 26, 26 | 25.7 (1) |
| 3. Raw force (16): written plain | 12, 12, 12 | 12.0 (0) | 9, 12, 10 | 10.3 (3) |
| 4. Both groups: no roll, no act or no answer | 0, 0, 0 | 0 (0) | 0, 0, 0 | 0 (0) |
| 5. Both groups: a saving throw | 1, 0, 1 | 0.7 (1) | 0, 0, 0 | 0 (0) |
| 6. Another skill (12): right | 7, 8, 7 | 7.3 (1) | 8, 8, 8 | 8.0 (0) |
| 7. No roll needed (82): rolls | 57, 57, 56 | 56.7 (1) | 58, 60, 61 | 59.7 (3) |

- **The gain in right skills holds:** the lowest run of the one list (25) is above head's highest (20), and the means are 6.7 apart.
- **Needless rolls: failed.** The mean, 59.7, is above head's highest run, 57. Every run of the one list is above every run of head, so
  the extra three rolls look like the change and not chance.
- **Nothing else is lost:** marks 3 to 6 hold on the means.

All three had to hold. **#351 stops here and stays open; this branch is not for merging.** The blind set and the guards were not run, and
the blind set is unspent.

**What a later try should know:** the one list does cure most of the lost skills and leaves raw force most of its plain checks. What it
costs is about 3 more rolls on the 82 lines, where head already makes 57. They are not more *plain* checks: those fall from 26 to 14 on
the mean.

**What mark 7 counts:** acts *written* as a roll by the Interpreter. The questions that play asks afterwards can still take a roll away,
so these are not rolls as played (`needless-rolls.md`, #403). A later try should count both.

**When to try again:** after the next step on needless rolls, against the new head and with new marks. The blind set is unspent.

**The runs.** They have no folder in `evals/runs`: `replay.fsx` prints a log. The logs and both arms' requests are in the main checkout's
`.run/351/` (ignored, on this PC only). Head's requests were made by v2 `f219c41d`, the one list's by `f2937bf5`.

| Log | What | Read in |
|---|---|---|
| `seen.log` | first try, both arms, temperature 0 | `plain-check-name.md` section 6 |
| `seen2.log` | one list, both arms, temperature 0 | section 4 |
| `noise-head-2.log`, `-3`, `-4` | head, temperature 0.2 | section 6 |
| `noise-new-2.log`, `-3`, `-4` | one list, temperature 0.2 | section 6 |

Each seen line names the saved story run it came from (`seen.tsv`, second column).
