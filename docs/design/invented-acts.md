# Acts in the plan that nobody wrote (#440)

**The new sentence failed mark 4 (24 Dec) and does not land. The set is spent. Section 8 is the next candidate, not built.** The one roll for
a shared act (`one-roll.md`) came out of it and stands alone. Base: v2 fd4e5a87.

## 1. The question

On 11 of 48 saved evenings the plan has a hero keep a watch nobody wrote (`lost-acts.md`, section 4). Is the cause the
Interpreter's sentence "Write one action per party member who does something (usually just one)"? What is the smallest cure?

## 2. How it was counted

`spikes/invented-acts-440/draw.fsx` drew 278 saved plans by a fixed seed, as the Interpreter wrote them, before any code check:
all 48 evenings of #338, up to three different plans for each of 51 "we" lines, 40 lines that name one hero and 40 that name two.
Story runs since 18 December, no fights, no play stories, parties of two. Two readers who saw no code, ticket or source
(`questions.md`) marked each of the 610 actions as asked, invented or against the line. They agree on 603; an act counts as invented
only when both say so. Their answers are in `reading.jsonl`.

**Limits.** The "we" lines are the scripted ones of the dev runs, 51 in all. Only different plans were drawn, so a line whose plan
always comes out the same counts for less than it does in play. These are shares of plans, not of pages.

## 3. The sentence fits what is seen

**The number of actions follows the heroes, not the acts.** On nearly every "we" line a party of two gets exactly two actions:
"We hire a gondola" on 50 of 50 pages, "We light a torch and start down the stair" on 44 of 44. Rests are the exception, with 2 to 4.

**Acts are invented when there are fewer acts than heroes, or when a longer line is squeezed:**

| Line | Plans | With an invented act | With an act missing |
|---|---|---|---|
| "We", one act | 126 | **41 (33%)** | 13 (10%) |
| "We", two acts: as many as heroes | 24 | 1 (4%) | 11 (46%) |
| Evenings, three or four acts | 48 | 11 (23%) | 24 (50%) |
| Two heroes named | 40 | 1 (3%) | 3 (8%) |
| One hero named | 40 | 4 (10%) | 2 (5%) |

- The spare hero gets something to do: "We hire a gondola" gives Fenn "observe the customs house for any suspicious activity". The
  one-act lines with an invention are 21 of 43, so it is not a few odd lines.
- On 8 of the 11 evenings with an invented act, another act of the line is missing from the same plan. The hero's place went to the
  watch and not to the food.
- **Plans that are long enough do neither.** Six evenings got five to seven actions: none has an invented or a missing act. Of the 32
  with four actions, 9 have an invented one and 16 a missing one. Six is few.
- Of the 66 invented acts on these lines, 56 are checks. The player sees dice for something they never wrote.

**This is strong evidence, not proof:** every saved plan was made with the same sentence. Only a run with another one can show the cause.

**#262 does not speak against it.** Its sentence, "one action per step", was added further down, and the old sentence stayed. The prompt
then said both.

## 4. Cures weighed

| Cure | Result or reach | Verdict |
|---|---|---|
| **Another sentence in place of the old one** | reaches invented and missing acts; no new call | **try first** |
| Code: drop an act that shares no word with the line | catches 36 of 66, drops 172 honest ones | no |
| Code: drop a second hero's check that only watches, when the line has no such word | catches 31 of 66, drops 30 honest ones on 16 lines | no |
| A closed question for each action of a "we" line: asked, or added? | not measured; about 0.3 s an action, on 132 of 288 turns of a dev run; does nothing for missing acts | only if the sentence fails |

Word rules fail because an honest act has other words than the line: "We take anything valuable" is "scans the piles for anything
shiny". And 31 of the 66 are only a part of an action ("tends to the fire and keeps watch"), so dropping the action would lose the fire.

**One action for the whole party is not proposed.** Of 74 one-act "we" plans with nothing invented, 62 have both heroes roll the same
act. With one action the party would lose half of these rolls, which changes how hard the game is. That is another decision.

## 5. The proposal

Replace the one sentence. The prompt stays about as long, and nothing else changes. Two wordings, no more:

- **A.** "Write an action for each thing the player writes, by the hero who does it. When the whole party does it, each hero gets that
  same act. Never give a hero an act the player did not write; a hero with nothing to do gets no action."
- **B.** "Write what the player writes and nothing more: one action for each act of each hero named, and for "we" the same act for
  each of the party."

`dropUnasked` stays. If a wording passes, the `compass` cassette is recorded again, and any other whose requests change.

**Risks.** A change here touches every turn outside a fight. "Never" may make the model drop an honest share, so mark 2 is the
strict one. An evening's plan gets longer, six actions for four: about half a second, not measured.

## 6. Marks (frozen 24 Dec, before the first run)

**Tuning, seen lines only:** `tuning.json`, 68 lines (44 "we", 12 evenings, 12 with heroes named), once each on head, A and B. One
blind reader marks all the plans, mixed. **How the wording is chosen,** set before the run: A or B is out if more of its plans miss an
act than head's, or if it has more than half of head's plans with an invented act. Of those left, the one with fewer invented wins; on
a tie, the one with fewer missing, then A. If both are out, the sentence has failed and nothing else is run.

**The unseen set:** `unseen.json`, 75 lines by two fresh authors who saw no wording and no sample (`brief.md`), at 15 places from other
saved runs (`places.fsx`), 2 repeats, head and new side by side:

- 25 "we" lines with one act that one hero could do alone (ask, hire, knock, pay);
- 25 where each hero must do it (climb, sneak, swim, search, run), as a guard for honest acts;
- 25 with two to four acts, evenings and others.

Two fresh blind readers mark each action as in `questions.md`, not knowing the arm; where they differ, a third decides.

| # | Mark |
|---|---|
| 0 | Valid only if head invents in at least 15 of the 150 plans |
| 1 | Plans with an invented act: at most half of head's |
| 2 | **Honest acts.** The 25 "each must" lines: no plan leaves a hero without the act where head gave it on both repeats. All lines: plans with a missing act no more than head's |
| 3 | Actions against the line: no more than head's, plus 1 |
| 4 | Labelled `interpreter`, `confirm` and `adversarial`, 3 repeats, both arms: `compare` shows no item right on every repeat of head and wrong on every repeat of new. The gate marks of docs/evals.md hold wherever head holds them |
| 5 | Dev stories, one seed, both arms: no failed turn, no broken rule. Rolls on a page are reported, and expected to fall by the invented checks only |
| 6 | Play mode, main set: the Interpreter takes at most 0.2 s longer at the median |

How marks 0 to 3 are counted: `tally.fsx`. A plan is what the Interpreter writes, before any code check.

**Reported, no mark** (asked by the coordinator): `idle.json`, 10 lines that name one hero at a place with a foe who can act. The whole
page is played once on each arm, and a blind reader says whether the other hero is still in it.

A failed mark is recorded and never moved, and the set is spent. If a mark fails, the change does not land. The closed question of section 4 is then a design
the coordinator reads first; the 488 labelled "we" and evening actions can set its threshold.

**Builds:** `.run/eval-440-head`, `-a`, `-b`, all from the commit that freezes these marks; they differ only in the sentence.

**GPU, estimated:** tuning 5 minutes, unseen set 6, labelled sets 18, dev stories 15, all in eval mode; then 8 in play mode for mark 6
and the cassette. Each step runs only if the one before passes, in
jobs of at most 10 minutes. The coordinator books the play-mode slot.

**What it may do for #436.** 10 of its 25 lost acts were missing from the plan. The same readers' "missing" marks show whether this
sentence brings them back. The 14 that the beat left out are not touched.

## 7. Results

**Tuning (24 Dec, 68 seen lines, one blind reader, `tuning-read.jsonl`): wording A is chosen and frozen.**

| | Head | A | B |
|---|---|---|---|
| Plans with an invented act | 20 | **6** | 9 |
| Plans with an act missing | 17 | 8 | 8 |
| Evenings with an act missing, of 12 | 8 | 2 | 2 |
| Actions a plan | 2.21 | 2.47 | 3.99 |
| Checks in all | 100 | 93 | 166 |
| Seconds a plan, median | 2.5 | 2.3 | 3.7 |

Both pass the rule, and A has fewer invented acts. B also writes the same act twice for each hero and gives acts to others at the place.

**The unseen set (24 Dec, 300 plans, `unseen-read.jsonl`): marks 0 to 3 pass.** The two readers agree on 284 plans; a third decided 16.
A's run met its cap of 10 minutes at 144 plans. The last six were made on the same build before anyone read a plan.

| Mark | Head | A | |
|---|---|---|---|
| 0. Plans with an invented act, head | 23 of 150 | | valid (15 needed) |
| 1. Plans with an invented act | 23 | **5** | pass (at most 11) |
| 2. "Each must" lines: a hero left out | | none | pass |
| 2. Plans with a missing act | 19 | 10 | pass |
| 3. Acts against the line | 0 | 0 | pass |

By group, head and A: lines one hero could do alone, invented 19 and 2; longer lines, missing 17 and 8.

**What the marks do not cover: the shared act is now written for each hero, so there are more dice, not fewer.** On longer lines a plan has
5.0 actions for head's 3.1, and 81 checks for 53. In all there are 248 checks for 201. Section 6 expected fewer. "We buy two bowls of
stew" has both heroes buy two bowls, and "we hand the bell-ringer a coin" has both hand one over.

**Is it paid twice?** Saved pages of "we" lines that pay, no model (`GoldChanged`): with one hero paying in the plan, 0 of 31 paid pages took coin
from both; with two, 1 of 12. So it is seldom, but 12 pages are few, and A makes such plans common.

**Shared purchases, before the run (asked by the coordinator; no mark).** `purchase.json`: 10 lines by another fresh author, in which "we"
buy or hire one thing once. The whole page is played once on each arm (`pages.fsx`). Counted: pages where both heroes lose coin
(`GoldChanged`). If A has two more than head, a small Core rule is proposed before anything lands.

**Mark 4 fails (24 Dec): the sentence does not land.** The main labelled set, 60 items x3, runs `20261224-204624-440-int-head` and
`20261224-205319-440-int-a`:

| | Head | A |
|---|---|---|
| Right | 169 of 180 | 166 of 180 |
| Skill items | 90% (76 of 84) | **83% (70 of 84)**; the gate is 85% |
| "Pip checks the floor ahead for tripwires." | 3 of 3 | **0 of 3** |
| False rolls | 2 of 48 | 0 of 48 |

Both halves of the mark fail: an item right on every repeat is wrong on every repeat, and the skill gate does not hold where head holds it.
The fault is the kind of check. A picks a plain ability (Dexterity to look for tripwires, Strength to jump a gap) where head picks a skill,
on 20 checks for head's 11, so the hero loses their training. These lines name one hero and have one act: the new sentence was not
about them at all. On the unseen "we" lines the shift went the other way (11 plain abilities for head's 22), so it is not simply more of them.

The other steps were stopped or not started: `confirm` (stopped part-way, no result), `adversarial`, the idle lines, the shared
purchases and the dev stories.

## 8. The next candidate: a closed question (a design to read; nothing is built)

**Ask, do not tell.** The Interpreter's prompt stays as it is. After its answer, on a line that speaks for the group and outside a fight, code
asks about each check of a hero who is not first in the plan: "Did the player write this act, or was it added?" (ASKED or ADDED, both
orders, `askClosed`). Only a sure ADDED drops the act.

**Reach, from the plans already read** (head, unseen lines, 144 "we" plans): 73 plans get a question. It is asked about 58 honest acts and
15 invented ones, of 25 invented in all. The other ten need no dice or stand first, and stay.

**What it must not do:** drop an honest act. So the threshold is high, a rest or the last act of the plan is never dropped, and an act that is
only partly invented ("tends the fire and keeps watch") counts as honest. About half of the invented acts on the first sample are of that kind,
and they stay.

**What it cannot do:** bring back a missing act. That part of #436 is still open.

**Cost:** about 0.3 s on half of the "we" turns when the questions run side by side. Not measured.

**Draft marks:** no honest act dropped on a new blind set of 100 honest second acts, at most 1; at least half of the invented checks dropped;
labelled sets untouched, since no prompt changes. The tuning lines are the ones read here, so only a small new set is needed.

**My view:** 15 of 150 plans at best, for a new question and its set. The one-roll rule is worth more. I would let this one wait until
the invented watch is seen to trouble a player.
