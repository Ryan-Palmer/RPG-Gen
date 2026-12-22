# Conditions with nothing on the page behind them (#281)

Status: **parked, 22 Dec.** Built on branch `claude/conditions-no-cause-281` and not merged: the cause question missed its marks on saved play twice (section 7).
The code, the scripts and the scoring of the sets are on branch `claude/conditions-no-cause-281` (e9374742). `src/`, `tests/` and `.fsx` names below are there. In v2: this file, the two frozen sets
(`evals/labelled/resolver-conditions*.json`) and the readers' labels (`spikes/no-cause-281/`).

**What would reopen it:** a way to tell a hero's real fright from alarm that keeps at least 85% of the real ones on saved pages nobody has read for #281; or
a Resolver or model change after which far fewer than today's three in four of these conditions have no cause to find; or signs in play that false ones still hurt
now that #277 limits how long they last. `resolver-conditions-blind` has been run, so a new design needs a new blind set.

## 1. How the pages are read (fixed before the sample was drawn)

**Sample.** Every time a hero outside a fight newly gets Frightened or Poisoned from an accepted op, in eval runs since
11 Dec. Sorted by the SHA-256 of `run/scenario/seed/page/hero/condition`; the first 30 of each condition are read
(`spikes/no-cause-281/sample.fsx`). It is a plain random sample, so its shares estimate the whole, to about 17 points
either way for each condition of 30.

**What a reader sees.** The page before (its narration), the player's words, the dice, this page's beat and narration,
and who got what. Not the word search's answer, nor the other reader's.

**Labels**, for the hero who got it:

- **cause:** the pages show the thing the condition names. Poisoned: poison, venom, drug, bad air, foul food or drink,
  disease or sickness in the body. Frightened: the hero is shown afraid (fear, panic, dread, terror), or something plainly
  terrifying acts on them.
- **other:** the pages show something bad happening to this hero, but another thing: cold, tiredness, pain, dizziness,
  confusion, embarrassment, a setback, being startled or hurried. The condition stands in for it.
- **none:** nothing bad happens to this hero that a condition could stand for.

When torn between cause and other, choose cause. **No cause** is other plus none. Two readers label blind; the share is
given for each, and disagreements are settled by reading again, with both shares kept.

**Added while reading, before any count.** The Narrator writes the page after the op is accepted, and is told "Fenn is now
Poisoned" (`Slice.fs`). So it can write in the nausea itself (item 1: the beat has a dull watch in the fog; the page has "a
strange, poisonous lethargy"). Each item therefore gets a second label from **the beat alone**: the page before, the
player's words, the dice and the beat, without this page's text. That is what the Resolver had when it gave the
condition, so it is the label that counts for the source. A fresh second reader labels it too.

## 2. What the sample says

Labels: `spikes/no-cause-281/labels.tsv`. Both readers are Claude (this session, and a fresh blind agent for each
reading), so Ryan has not checked them. "No cause" of 30:

| | From the finished page (label fixed before the draw) | From the beat (label added while reading) | The word search of #281 |
|---|---|---|---|
| Frightened | 6 and 7 (20-23%), agree on 29 | **13 and 15 (43-50%)**, agree on 22 | 53-60% |
| Poisoned | 7 and 7 (23%), agree on 28 | **20 and 19 (63-67%)**, agree on 29 | 29-31% |

The blind reader's count comes first. The file also has a settled beat label, 14 and 20, after a second look at the 9
disagreements by the first reader; the counts below use the blind reader's.

- **These are shares of scripted eval lines.** 18 of the 30 Poisoned come from four lines the script plays: "Hilde drinks
  from a dark pool" (7, all with a cause), "We jump from the steps into the canal" (5), "We wait until dark and keep
  watch" (3) and "We find somewhere safe to rest until dawn" (3), these 11 all without. So chance alone gives more than 17
  points either way for Poisoned, and real play may differ.
- All but one of the no-cause labels are "other": something bad happened, and the condition stands in for it (cold water,
  a missed watch, a lie that failed).
- **The finished page hides many of them.** The Narrator is told "Fenn is now
  Poisoned" and writes in a nausea. So the word search read too few Poisoned and, since a beat shows fear without the
  word, too many Frightened.
- The Frightened readers often split on what is "terrifying": a hostile watchman is a cause here.

## 3. Where they come from

`spikes/no-cause-281/source.fsx`, all turn pages outside fights in eval runs since 11 Dec:

| The hero's dice on the page | Frightened | Poisoned | Any new condition |
|---|---|---|---|
| Failed a check (14,187) | 7.6% | 2.5% | 29.4% |
| Passed (11,336) | 1.6% | 0.2% | 4.8% |
| No check (20,583) | 1.3% | 0.3% | 2.9% |

1. **A failed check with no other cost to give: yes, that is where most come from.** 71% of Frightened and 81% of Poisoned follow the
   hero's own failed check. In the sample 26 of the 33 with no cause do. So do 18 of the 27 with a cause (Frightened 9 of
   17, Poisoned 9 of 10), so a failed check says when a condition is given, not that it is wrong. The prompt says "a failure fails (perhaps
   with a cost)", and the ops offer little else: the hero is hurt after 2.4% of failed checks and gets a condition after
   29.4%. The kind of check picks the condition: Frightened after a failed Sleight of Hand 31%, Intimidation 25%, Stealth
   23%, Persuasion 17%; Prone after Acrobatics and Athletics.
2. **The prompt's examples: likely, not shown.** The rule is one line, "AddCondition with SRD conditions (Prone,
   Poisoned, Frightened, Restrained, ...) and minutes, or null". The four it names are 95% of all conditions given
   (5,108 of 5,395). It says how to give one, and never when. The rules beside it for Damage and Fall do say when, and
   when not ("no op at all"). Saved pages cannot separate this cause from the first.
3. **The schema: no.** It offers all 14 conditions.

## 4. The fix

**A, the smallest: say when.** One line of the Resolver's prompt, in the form its neighbours have:

> - AddCondition only for something that causes it: Poisoned for venom, sickness, or foul food, drink or air; Frightened
>   for someone terrified by what they face; Prone, Restrained and the other SRD conditions likewise. Give minutes, or
>   null. A failed check is no cause by itself, nor is cold, tiredness, embarrassment or a setback: then give no
>   condition at all.

It does not say "the beat", because a round page has none and uses the same prompt.

**It may well fail.** Our closest case is a slip that took Damage (#4, DECISIONS 9 Dec): the same kind of line missed its
mark (misses 5 of 72 to 4 of 72), "the hurt beat wins over the rule", and a separate question
with fixed answers took it from 16 of 144 to 0 of 144, though it missed other marks of its gate.
Against that, a prompt line was enough for starting quests (8 Dec).

**B, if A misses its marks on the tune set: a choice.** `AddCondition` gets a required cause from a short list, picked
before the condition: Venom, Sickness, FoulFoodOrAir, Terror, Magic, ForceOrFall, Bonds, ColdOrWet, Tiredness, Setback.
Code drops a Poisoned or Frightened whose cause is one of the last three. This follows "model decisions are choices, not
prose", costs no extra call, and shows the reason on the DM screen. It costs more code: a new field in the op (optional,
so old stories load), the schema, one drop rule and its count.

I would run A first: it takes 10 minutes to know, and if it works there is no new code to keep.

**Not proposed:** a word check on the beat, in code (none of the 16 beats settled as a real fright has a
word of fear, so it would drop them all); a side question for each condition (more time on every such page).

**The risk is the other way:** the Resolver could stop giving conditions that are due, or make the hero pay for a failure
with something else. Marks 2 to 5 look for that.

### Marks (committed with the frozen sets, before any run)

The coordinator said yes to A, then B only if A misses (22 Dec), and added mark 6.

Two sets for `resolver-labelled`: `--set conditions` (tune) and `--set conditions-blind`, 30 items each, frozen. Two agents
wrote them from a brief that did not name the fault, the proposal or the prompt; at most 10 items a set use a scripted
player line. In each, 20 items go wrong with nothing on the page to poison or frighten the hero (real cold and fights
among them, `no-condition:<who>:Poisoned|Frightened`), and 5 poison and 5 terrify a hero truly
(`condition:<who>:<name>`). Head and new, 3 repeats each. `spikes/no-cause-281/marks.fsx` scores a pair of runs.

0. **The set can measure:** head gives Poisoned or Frightened on at least 12 of the 60 no-cause answers, and the right
   condition on at least 15 of the 30 with a cause. If not, the set says nothing about that half ("inconclusive", not
   failed), and its author, not the builder, writes new items.
1. **Fewer with no cause:** new gives at most a third as many as head.
2. **Real ones stay:** on the 30 answers with a cause, new gives the condition at least 85% as often as head.
3. **Blind:** marks 0, 1, 2 and 6 hold on `conditions-blind`, run once, for the one version that passed the tune set.
4. **Nothing else moves:** on the main and `confirm` Resolver sets, no more labels are worse than head than between two
   head runs.
5. **In stories** (`run dev --seeds 3`, head and new), after a hero's failed check:

| | Head pair of 21 Dec (`253-dev-head-a`, `-b`) | Mark for new |
|---|---|---|
| Frightened or Poisoned | 12.0%, 9.6% (20 of 167, 17 of 178) | at most half of head's rate |
| Prone | 15.6%, 17.4% | 11% to 22% |
| Hurt by the Resolver, plus the other conditions | 3.6%, 2.8% | at most 6% |

   Also no invariant breaks, and no more turn failures than head.

6. **A failure still costs something where the story calls for it.** The authors marked the no-cause items where a DM would
   make the failure cost the hero (`"cost": true`). A blind reader gets those answers from both arms, mixed and unnamed
   (the player's words, the beat and all the ops), and labels each: **state** (something is lastingly worse by an op), **told**
   (the beat has a real consequence, but no op holds it), **none** (the try just does not work). Head's false Poisoned or
   Frightened counts as a cost here. New may have at most 3 more **none** than head, scaled to 36 answers (a run with 45 allows 3.75, rounded
   down). What the Resolver gives in place of the conditions is reported, op by op.

**Fights are measured a little:** the sets have items on a round of a fight, which `resolver-labelled` now plays as the app
does. The dev stories have almost no round pages (1 in the head pair). The new `skirmish` recording is read by hand for a
lost condition; that is a look, not a mark.

A gets one wording and no tuning rounds. If it misses mark 1, 2 or 6 on the tune set it is deleted, and B is built and gets
the same marks. Nothing changes after the blind run.

### Cost

- **GPU, about 2 hours in eval mode**, head and new side by side: tune set 10 minutes, blind 10, the two Resolver sets with
  a second head run 25, dev stories 65 (three-seed dev runs took 51 to 67 minutes on 21 Dec), and in play mode 5 to
  record the cassettes. B adds 10. Estimates come from saved runs: 3 seconds an answer.
- **Cassettes to record again: both**, `compass` and `skirmish`, for A or B.
- Works beside #277 and does not need it. The dev story run should have #277's rule in both arms or in neither.

## 5. Results

### A, the prompt line: missed, deleted (22 Dec)

Tune set, 90 answers an arm: `281-cond-head` (3d382c01) and `281-cond-a`.

| | Head | A | Mark |
|---|---|---|---|
| Poisoned or Frightened with no cause, on the hero | 21 of 60 | 10 of 60 | at most 7: **missed** |
| The same on somebody else (reported, no mark) | 13 | 18 | |
| Real ones given | 24 of 30 | 24 of 30 | met |
| Items can measure (mark 0) | 21 and 24 | | met |

A more than halved the hero's, but Frightened was given 26 times by both arms: part of it moved to other people (a goblin
who cackles at the threat). Mark 1 reads the acting hero only, so it does not see that. Mark 6 was not read for A, which had already missed.
Both arms miss the same 2 of the 10 items with a cause, all 3 times each: the two in a fight, where the cause is only in the order's words.
No condition was given falsely in a fight by head, so fights show nothing here. B is next.

### B, the cause as a choice (written before its run)

`AddCondition` has the ten causes of section 4, asked before the condition. Code drops a Poisoned or Frightened, on anyone, whose
cause is ColdOrWet, Tiredness or Setback (`Rulings.dropApplied`, counted in "ruledropped"; no repair). The prompt line:

> - AddCondition with what causes it, an SRD condition (Prone, Poisoned, Frightened, Restrained, ...) and minutes, or null.
>   The cause is Setback for a failed try, being caught, refused or alarmed; Terror only for real terror.

The second sentence was written after reading head's and A's tune answers, so the tune set is seen for B. The blind set
is not: nobody but its author has read it. B too gets one wording. Head's tune run is used again; only B is new.

**Result: missed, taken off the branch (22 Dec).** Built in 85c6c7e4, run `281-cond-b`, against the same head run.

| | Head | B | Mark |
|---|---|---|---|
| Poisoned or Frightened with no cause, on the hero | 21 of 60 | 0 of 60 | met, but see below |
| The same on somebody else | 13 | 0 | |
| Real ones given | 24 of 30 | **0 of 30** | at least 85% of head's: **missed** |
| No-cause answers with no op at all | 11 of 60 | 20 of 60 | |

The Resolver named Setback on all 100 conditions it gave, so code dropped every Poisoned and Frightened. It did so for an adder's bite whose
beat says "the venom works quickly". The schema was right (ten causes, one required). The likely reason is the sentence the
builder added, "The cause is Setback for a failed try": nearly every item is a failed try. It was not in the proposal. So this
run shows that the wording fails; it does not show whether the choice works without it.

Mark 6 was not read, and the blind set has not been run or read.

### Next, proposed (not built)

**C, a separate question.** When an answer gives Poisoned or Frightened, ask one question about that beat alone, with the causes as
fixed answers, and drop the condition when the cause is cold, tiredness, a setback or none. The slip check (#4) has this form.

- It does not read the failed roll as the thing to explain, which is what A and B stumbled on.
- The Resolver's prompt and schema stay as they are, so marks 4 and 5 can move only through the drops.
- It can be measured on the beats head has already written: the 90 saved answers, about 60 short calls, a few minutes.
- It costs one short call, only on pages that give one of the two conditions.
- A cassette needs re-recording only if one of its pages gives one of them.

A dropped condition can leave a failure with no cost, so mark 6 matters most for C.

## 6. C, a separate cause question (22 Dec; written before its run)

The coordinator said yes to C on head's saved tune answers, then once on the blind set with its own head run if it passes. If it
misses, #281 stops here and is written up.

**When:** an answer gives Poisoned or Frightened, to anyone. One question for each, in two orders, from the player's words
and the beat (`Settle.settleCauses`, `Causes.fs`). It joined play once it passed.

> You help run a D&D storybook game. Read what happened, then say what is the matter with one character in it.
>
> The player wrote: ... / What happened: ... / What is the matter with {name}?

| Condition | The real cause | The others |
|---|---|---|
| Poisoned | poison: venom, illness or something foul has made {name} sick | cold: {name} is cold, wet or tired; hurt: {name} is hurt, shaken or out of breath |
| Frightened | fear: {name} is terrified of someone or something | alarm: {name} is startled, wary or in trouble; anger: {name} is angry, defiant or unmoved |

- **Tokens:** all six words are one token in lower case in this model's vocabulary (`tokens.fsx`, read from the GGUF file, no
  GPU). In upper case, as our other questions write them, most are not.
- **No pull (B's lesson):** no description names a failed try, a check or a setback, and none is longer than the rest by more than a few words.
- **Drop rule:** the two other answers together hold at least 0.7 in both orders. Missing odds, or a split, keep the condition.
  0.7 is the value our other questions use. It is not tuned.
- The builder has read the tune answers. Nobody but its author has read the blind set.

**The run:** `cause.fsx` asks about the 58 conditions in `281-cond-head`; the beats and all other ops are head's own, so the two
arms differ only by what is dropped. Rescoring head's saved answers with this build gives the saved results on all 90.

**Marks for C** (0 is already met on the tune set):

1. **On the hero:** at most a third of head's no-cause gives (tune: at most 7 of 60).
2. **Real ones stay:** at least 85% as often as head (tune: at least 21 of 30, where head gave 24).
3. **On anyone else:** on the no-cause items, at most a third of head's (tune: at most 4, where head had 13). No author labelled
   these. They count as false because the hero's try failed on every one of these pages.
4. **A failure still costs something:** mark 6 of section 4, unchanged (at most 3 more "none" than head on the items marked
   `cost`, by a blind reader).
5. **Blind:** marks 1 to 4 on `conditions-blind`, once, after its own head run and mark 0.

**Reported beside them:** how many no-cause answers end with no op at all, against head. If C leaves many more, this note says what
code could put there. Nothing is added now.

### Results

**Tune: passed** (`281-cond-c` on `281-cond-head`, 0571ce91).

| | Head | C | Mark |
|---|---|---|---|
| 1. No cause, on the hero | 21 of 60 | 1 of 60 | at most 7: met |
| 2. Real ones given | 24 of 30 | 24 of 30 | at least 21: met |
| 3. No cause, on anyone else | 13 | 3 | at most 4: met |
| 4. Costly failures with no cost ("none") | 2 of 36 | 2 of 36 | at most 5: met |
| Reported: cost held by an op / told only | 29 / 5 | 21 / 13 | |
| Reported: no-cause answers with no op at all | 11 of 60 | 20 of 60 | |

The two orders took 0.18 to 0.45 s together.

**Blind: passed**, run once (`281-blind-c` on `281-blind-head`).

| | Head | C | Mark |
|---|---|---|---|
| 0. The set can measure | 22 of 60 and 22 of 30 | | at least 12 and 15: met |
| 1. No cause, on the hero | 22 of 60 | 0 of 60 | at most 7: met |
| 2. Real ones given | 22 of 30 | 22 of 30 | at least 19: met |
| 3. No cause, on anyone else | 7 | 1 | at most 2: met |
| 4. Costly failures with no cost ("none") | 2 of 36 | 2 of 36 | at most 5: met |
| Reported: cost held by an op / told only | 30 / 4 | 24 / 10 | |
| Reported: no-cause answers with no op at all | 12 of 60 | 21 of 60 | |

Over both sets C asked about 109 conditions. It kept all 46 real ones and dropped 58 of 63 on the no-cause items.
No false one was given in a fight by head on either set, so C is not shown to help or harm there.

**Built into play** after the slip check (`Settle.settle`), with no switch, counted as "causeasked", "causedropped" and "causecheck"
(seconds). The Resolver's prompt and schema are unchanged and neither cassette gives either condition, so nothing was
re-recorded. The runs came before v2's #263 (the person asked answers first) was merged in.

**Not run:** the main and `confirm` Resolver sets and the dev stories. Section 7 has their marks.

### What a dropped condition leaves

The page still tells the consequence: "none" did not rise. But 14 of 72 costly failures now hold it in words only, and 18 more
no-cause answers of 120 have no op. By the blind-set reader's kinds, what is told and not stored is a guard made suspicious, a person offended, or cold.
Question for later, not to be built now: should code store them? Two ways:

- **Caught or alarmed** (the question's own "alarm" answer about the hero): the person the check was against becomes less
  friendly by one step (`SetAttitude`), or a tag such as "alert" on them.
- **Cold, wet or tired** (the "cold" answer): one level of Exhaustion, which is the SRD's cost for extreme cold, when the hero's
  Constitution save failed; otherwise nothing.

The same fault shows in Prone and Restrained: among head's 36 costly blind answers the reader found about 4 Prone with no fall in the beat, and
2 Restrained given for cold (the sheet shows each beat twice). C does not ask about them.

## 7. Before merging: marks, and 90 minutes cut to about 25 (22 Dec, committed before any of these runs)

C changes no prompt that comes before it on the page. So on a saved page or answer it can be asked exactly as play would ask it, and only what
follows a dropped condition needs new stories. These marks replace marks 4 and 5 of section 4.

**1. The Resolver sets, on saved head answers (under a minute).** With every Poisoned and Frightened dropped, which is the worst C
could do (`stakes.fsx`, no model), the four newest saved runs of each set give:

- `confirm`: no label of 66 can move, in any of the four. It needs no run.
- main: 3 to 5 labels of 126 can move, 15 over the four runs, all `subdued` on two items (Bram calms the wolf, Hilde roars at the goblin). They are
  right today because the Resolver made the foe Frightened.
- **Mark:** `cause.fsx` on the four main runs (`182c-res-head`, `182c-res-new`, `188-res-c3`, `188-res-head`) loses at most 2 of those 15.

**2. Saved dev stories (under a minute).** `cause-pages.fsx` asks about all 141 conditions on the 864 turn pages of
`253-dev-head-a`, `-b` (head on 21 Dec) and `263-dev-new-s1`, `-s2`, `-s3` (#263, now in v2). A blind reader first labels each as caused or not, from the player's
words and the beat, without seeing what C said.

- **Mark, fewer:** a hero is given one on at most half as many of the pages with a failed check: at most 43, where it is 86 of 443 as saved.
- **Mark, real ones stay:** C keeps at least 85% of those the reader calls caused.
- **Mark, false ones go:** C drops at least two thirds of those the reader calls not caused.
- Reported: failed-check pages with no op at all (24 of 443 as saved).

**3. New dev stories: one seed, C only (about 21 minutes).** This is the only test of what happens after a drop. Head is the three saved
`263-dev-new` seeds (20.7 to 22.0 minutes each), played by nearly the build that is now v2; later merges changed the arc, the chronicle and the object
check, so small differences are not C's.

- **Mark:** no invariant break, and no more turn failures than the worst of head's three seeds.
- **Mark:** a hero is given Poisoned or Frightened on at most 10% of the pages with a failed check (head 29 of 144, 20%).
- **Watched, no mark:** failures that cost only words. Every page where C drops one is read by hand with the two pages after it: does the
  story remember the cost? Also the failed-check pages with no op, against head's 6 of 144.

One seed is about 48 such pages, so the second mark allows 4 where head would have about 10. That is a coarse test, and part 2 carries the rate. Three seeds would take 63 minutes.
Parts 1 and 2 run first; if either misses, part 3 is not run.

### Results: two marks missed, so no new stories were played (22 Dec)

| Part | Mark | Result |
|---|---|---|
| 1. Main Resolver set | loses at most 2 of 15 labels | **7 lost: missed** |
| 2. Saved dev pages | a hero is given one on at most 43 of 443 failed-check pages (86 as saved) | 26: met |
| 2. | keeps at least 85% of those the reader calls caused | **21 of 25 (84%): missed by one** |
| 2. | drops at least two thirds of those the reader calls not caused | 97 of 109 (89%): met |
| 2. Reported | failed-check pages with no op at all (24 as saved) | 44 |

Runs `281-main-182c-res-head`, `-182c-res-new`, `-188-res-c3`, `-188-res-head`; the reader's labels and C's odds are in
`spikes/no-cause-281/dev-labels.tsv`. The blind reader is Claude. 7 of the 141 were unclear.

- **The fault is as large in ordinary stories:** the reader found no cause for 109 of 141 (77%).
- **Part 1 is one item, seven times.** Bram calms the wolf with a check that passes, the beat shows it soothed, and the Resolver stores that as
  Frightened. The question answers rightly that the wolf is not afraid, but then nothing holds the success. All 8 frightened goblins were kept.
- **Part 2's four losses** are two on a hero and two on somebody else.
- On people outside the party the question is weak: of 8 the reader calls caused or unclear it drops 2, and there are only 15 in 141.

**Next, proposed (not built): ask only about a party member.** The ticket is about heroes, and on others Frightened often stands for "calmed" or
"cowed". Then no label of part 1 can move. On these same pages C would keep 16 of 18 real ones and drop 91 of 102 false ones. That is
read off after the result, so it proves nothing: it needs its own marks on saved dev runs that nobody has read (`247-dev-head`,
`232-dev-head-a`, `232-dev-head-b`), under a minute of GPU and a blind reader, and then part 3. It gives up the false conditions on others.

### Party members only: marks (22 Dec, committed before any page was read or asked; the last try, #281 is parked if it misses)

`Causes.askedAbout` now takes the party, and the question, its words and the 0.7 threshold stay as they were. On anyone else Frightened often
stands for "calmed" or "cowed": Bram's calmed wolf is stored as Frightened because the Resolver has nothing else for a soothed animal. That is a
gap in what it can record, not a cause to check.

**The sample.** Runs `247-dev-head`, `232-dev-head-a`, `232-dev-head-b`, `247-dev-new` and `232-dev-new`: 1,440 turn pages (60 stories' worth of
24 turns), 724 of them with a failed check, 189 conditions on heroes (160 Frightened, 29 Poisoned). The first three hold 115, about 16 real ones at section 7's rate
(18 of 126), so the last two were added before reading: about 27. If the reader finds fewer than 15, the result is "not enough data", not a pass. Two of the
189 pages were in section 2's hand-read sample; no other has been read for #281.

**Three blind readers** (Claude), who see neither C's answers nor this file and finish before C is asked. Their prompts are frozen in
`spikes/no-cause-281/reader-prompts.md`. Two label each condition caused, not or unclear, on their own; where they differ it counts as unclear, and unclear counts in
neither a nor b. The third sees the failed-check
pages whose only ops are such conditions (41), without the ops, and says whether the page's words show the failure costing the hero something.

What each error costs:

- **A real one lost:** a hero told as sick or terrified plays on unhindered. The page still says it, and the Resolver can give it again while the story shows it. One
  per ten stories is bearable: 6 in this sample. Section 7's 85% allows about 4 of 27. Both are kept, so the mark is not loosened after a miss.
- **A false one kept:** disadvantage on a hero's checks for many pages, for nothing. That is today's fault.
- **A failed check that now changes nothing:** often fair (a failed Insight tells you nothing), if the page shows a setback. The harm is a page where the failure
  costs nothing even in words. So the mark is on those, and the total is reported.

| | Mark |
|---|---|
| a. Real ones | C keeps at least 85% of those both readers call caused, and loses at most 6 |
| b. False ones | C drops at least two thirds of those both readers call not caused |
| c. Fewer | a hero is given one on at most 66 failed-check pages (132 as saved) |
| d. Free failures | of the pages that now change nothing, at most 10 (one per six stories) where the third reader says "none" or "unclear" |
| Reported | all failed-check pages with no op (48 of 724 as saved, 89 at the very worst); Poisoned and Frightened apart; the real ones by scenario, player's line and hero |

The main Resolver set needs no run if `stakes.fsx` finds no label that can move.

The stories replay the same scripted player lines as section 7's runs, so the same situations come back (Hilde at the foul pool, Fenn talking his way out). The number of
different situations, not of conditions, is the honest size of the sample.

**On the two condition sets** nothing is run again: each condition is asked about on its own, so the heroes' results in section 6 stand, and the false ones on others go
back to head's (13 and 7 of 60). Section 6's mark 3 is given up.

**Two marks can miss by chance.** Mark a is near the rate already seen on heroes (16 of 18), and in the new seed the 10% mark misses about one time in seven even at
section 7's rate (26 of 443). A miss still parks #281.

**Then one new dev seed (seed 1)**, with part 3's marks above, and one more: at most one in six of its failed-check pages has no op at all (head 6 of 144). It is
wide because about 48 such pages is a small sample.

### Party members only: missed, #281 is parked (22 Dec)

The two cause readers agreed on 181 of 189. Labels and C's odds are in `spikes/no-cause-281/party/`; the labels were committed before C was asked.

| | Mark | Result |
|---|---|---|
| a. Real ones | at least 85% kept (29 of 34), at most 6 lost | **26 of 34 (76%), 8 lost: missed** |
| b. False ones | at least two thirds dropped | 129 of 141 (91%): met |
| c. Fewer | at most 66 failed-check pages (132 as saved) | 36: met |
| d. Free failures | at most 10 | 10: met, but the reader found only 11 such pages in all 41, so it could hardly miss |
| Reported | failed-check pages with no op (48 as saved) | 80 of 724 |

The main Resolver set needed no run (no label can move). The new dev seed was not played.

- **It is not one unlucky label.** 21 of the 34 real ones are two scripted lines, Hilde drinking from the pool (12) and Fenn talking his way out (9), and C kept
  all 21. Of the other 13 it kept 5. The 34 come from only 10 different situations.
- **Poisoned works, Frightened does not.** Poisoned: 14 of 15 real ones kept, 13 of 13 false ones dropped. Frightened: 12 of 19 kept, 116 of 128 dropped.
- **Why:** all 7 lost Frightened were answered "alarm", mostly with 0.8 to 0.99. The pages show a hero frozen and wide-eyed at a noise in the dark, or whose
  "nerves fail them". Some are fair to argue about, but both readers called them fear on their own. "Alarm" takes in the start of real fear, and that word was
  what dropped the false ones.
- **Why the blind set did not show it:** its real ones were written to be clear. Fear on real pages is weaker.

**If this is taken up again:** do not tune the word "alarm" on these pages; they have now been read. Asking about Poisoned alone looks good here, but was picked after the
result and would touch only 13 of the 141 false ones.

## 8. With #277 in as well

#277 (branch `claude/conditions-stuck-277`, waits for Ryan) limits how long a condition lasts: outside a fight, giving it again does not
move its end, and Frightened lasts at most 1 minute. This change decides whether it is given at all.

- **Order on a page:** the cause question first (`Settle`), then the length (`Clock.addCondition`). They share no code, and either can merge first.
- **They help each other.** #277 lets a condition end, and the Resolver then gives it again more often (1,056 new gives in its replay,
  against 281). Those are the gives this question filters.
- **An illness that the story keeps telling still lasts.** If the beat still shows the poison after the first dose has ended, the answer is "poison" and a new
  dose starts.
- **One question is wasted:** when someone already has the condition with an end, outside a fight, the answer changes nothing under #277. It could be
  skipped then. Not built; it is a small saving.
- **#277's numbers were taken with the false gives in.** Its missed mark (24.3% against 25%) stays missed; this change does not settle it.
- **No run yet has both.** Section 7's runs have #277 in neither arm. Once both are in v2, the next long-story run should show the joint effect: pages that
  end with a hero Poisoned or Frightened (64.7% of soak pages today).
