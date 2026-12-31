# How hard is it? The plan's pick of a difficulty

**Not taken (31 December): both wordings failed their marks. The plan's prompt is as it was.**

31 December. Of 70 sampled rolls above DC 10, two blind readers both called 23 Easy or no roll at all (`same-dc.md`, on `claude/same-dc`). The plan's prompt lists the
difficulties and says only "Most tasks are Easy to Hard".

## 1. The change

One sentence goes and one comes, by what each step means and with no example:

> VeryEasy 5, Easy 10 when nothing hides, bars or resists it, Medium 15 when something does, Hard 20 when it does so strongly, VeryHard 25, NearlyImpossible 30. More time or
> a better way never makes it harder.

Out, so that the prompt does not grow (cut before any run): "Most tasks are Easy to Hard.", "Otherwise Normal.", "Field order is your reasoning order" and the fields (the
schema has the order), "5e", "What each check covers (SRD)" (now "Checks"), and "does something" is "acts". Darkness, haste and injury already give
Disadvantage, so the new words do not name them.

## 2. The lines

180 acts of heroes that were rolled on pages saved since 20 December, each from another line, none shown to a reader before: 60 looks, 60 asked of people, 60 climbs and work
of the body; four in five were rolled above 10. They are dealt into set A and set B, 90 each. Two blind readers (Opus and Sonnet) set a difficulty for each
(`spikes/difficulty/sheet.md`), without the skill, the number or the result. Set B is for one rewording at most and is not run otherwise.

- **Easy:** both say 10 or no roll. **Hard:** both say 15 or more. **Needs a roll:** both say 10 or more. Other lines are left out.

## 3. Marks (written before anybody read, and before any run)

The whole reading of a turn (`Interpret.interpret`, with the question whether a roll is needed) by head's prompt and the new one, turn about, two
repeats each, the same build and everything else alike. A hero's roll is above 10 when one of their checks is, or when they are in a contest.

1. **Easy lines above 10 fall by at least a third** from head's count.
2. **Hard lines stay hard:** those above 10 fall by at most 1 in 10 of head's count.
3. **Nothing that needs a roll loses it:** of the lines that need one, those where the hero does not roll are no more than head's.

Counts are of both repeats together. Head against itself is shown beside, as the noise. If a mark fails, the words are changed once and run on set B; if a mark fails there,
the prompt stays as it is.

## 4. The first run, set A: marks 1 and 3 failed

14 minutes on a shared card gave 75 of the 90 lines, once each and not twice.

| | head | new | |
|---|---|---|---|
| easy lines above 10 (39) | 25 | 20 | **down 20%; a third was the mark** |
| hard lines above 10 (28) | 24 | 26 | holds |
| lines that need a roll, not rolled (54) | 0 | 2 | **fails** |

Rain, dark, mist and dread are on nearly every page, and "nothing hides, bars or resists it" lets them count. And NoRoll is for "easy or safe actions", so Easy with a
meaning of its own sends rolls there.

**The one rewording, on set B, written before its run:**

> VeryEasy 5, Easy 10 for most, Medium 15 only when someone works against it or it is well hidden or barred, Hard 20 when strongly so, VeryHard 25, NearlyImpossible 30.
> Dark, weather, danger near, more time or a better way never make it harder.

and NoRoll loses its word "easy". Out for it: "give the reason first, then" (the schema has the order) and "clearly" before "hinder". The marks are the same. The lines without any label are left out of the run to save time, and Disadvantage is counted beside (no mark), since a
difficulty that only moved there would be no gain.

## 5. The second run, set B: marks 2 and 3 failed, and play would be harder

14 minutes gave 77 of the 88 lines, once each.

| | head | new | |
|---|---|---|---|
| hard lines above 10 (24) | 23 | 16 | **down 30%; 1 in 10 was the mark** |
| lines that need a roll, not rolled (61) | 1 | 2 | **fails, by one line** |
| easy lines above 10 (40) | 20 | 10 | down by half; holds |
| *lines with Disadvantage (77), no mark* | *0* | *59* | |

The difficulty went down one step and Disadvantage came in its place. For a hero with +3, on the lines where both arms roll a check, the chance to succeed falls: easy lines from 58% to
**44%**, hard ones from 43% to 34%. So the mark that held means nothing by itself.

Two things could have brought Disadvantage in, and this run cannot tell them apart: "Otherwise Normal." went out, and dark, weather and danger were named beside it. Set A's run did
not write Disadvantage down, so whether its wording did the same is not known.

**Not measured:** two repeats of anything, head against itself, and whole pages.

## 6. For whoever tries again

- Leave "Otherwise Normal." where it is, and write Disadvantage down from the first run. The mark should be the chance to succeed, not the number alone.
- The page's rain, dark and dread are what the model answers to. A line in the prompt did not get past them in two tries. A question of its own, asked only of checks above 10 ("does
  somebody or something work against this?"), would leave the plan alone. It costs a call on more than half of the checks and needs its own lines and marks: both sets here are spent.

The answers of both runs, with the readers' picks and no story text: `spikes/difficulty/runs/`.
