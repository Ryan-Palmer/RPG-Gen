# Conditions with nothing on the page behind them (#281)

Status: investigation, 22 Dec. Offline only; nothing is built.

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

| | From the beat (what the Resolver had) | From the finished page | The word search of #281 |
|---|---|---|---|
| Frightened | **14, 47%** (readers 15 and 13, agree on 22) | 7, 23% (7 and 6, agree on 29) | 53-60% |
| Poisoned | **20, 67%** (readers 19 and 20, agree on 29) | 7, 23% (7 and 7, agree on 28) | 29-31% |

- Each share is about 17 points either way. All but one of the no-cause labels are "other": something bad happened, and
  the condition stands in for it (cold water, a missed watch, a lie that failed).
- **The page hides about half of the Frightened and two thirds of the Poisoned.** The Narrator is told "Fenn is now
  Poisoned" and writes in a nausea. So the word search read too few Poisoned and, since a beat shows fear without the
  word, too many Frightened.
- 7 of the 10 Poisoned with a cause are one scripted eval line, "Hilde drinks from a dark pool". In real play the no-cause
  share may be higher.
- The Frightened readers often split on what is "terrifying": a hostile watchman is a cause here.

## 3. Where they come from

`spikes/no-cause-281/source.fsx`, all turn pages outside fights in eval runs since 11 Dec:

| The hero's dice on the page | Frightened | Poisoned | Any new condition |
|---|---|---|---|
| Failed a check (14,187) | 7.6% | 2.5% | 29.4% |
| Passed (11,336) | 1.6% | 0.2% | 4.8% |
| No check (20,583) | 1.3% | 0.3% | 2.9% |

1. **A failed check with no other cost to give: yes, the main source.** 71% of Frightened and 81% of Poisoned follow the
   hero's own failed check, and so do 26 of the sample's 34 with no cause. The prompt says "a failure fails (perhaps
   with a cost)", and the ops offer little else: the hero is hurt after 2.4% of failed checks and gets a condition after
   29.4%. The kind of check picks the condition: Frightened after a failed Sleight of Hand 31%, Intimidation 25%, Stealth
   23%, Persuasion 17%; Prone after Acrobatics and Athletics.
2. **The prompt's examples: likely, not shown.** The rule is one line, "AddCondition with SRD conditions (Prone,
   Poisoned, Frightened, Restrained, ...) and minutes, or null". The four it names are 95% of all conditions given
   (5,108 of 5,395). It says how to give one, and never when. The rules beside it for Damage and Fall do say when, and
   when not ("no op at all"). Saved pages cannot separate this cause from the first.
3. **The schema: no.** It offers all 14 conditions.

## 4. Proposed fix: say when (not built; waits for a yes)

One line of the Resolver's prompt, in the form its neighbours have. No schema change, no guard, no new question:

> - AddCondition only when the beat says what causes it: Poisoned for venom, sickness, or foul food, drink or air;
>   Frightened for someone terrified by what they face; Prone, Restrained and the other SRD conditions likewise. Give
>   minutes, or null. A failed check is no cause by itself, nor is cold, tiredness, embarrassment or a setback: then
>   give no condition at all.

**Not proposed:** a word check on the beat, in code (no beat in the sample with a Frightened has a word of fear, cause or
not, so it would drop the 16 real ones too); a side question for each condition (more time on every such page, and one more guard).

**The risk is the other way:** the Resolver could stop giving conditions that are due, or pay for a failure with Damage
or a tag instead. Marks 3 to 5 look for that.

### Marks (to be committed with the frozen sets, before any run)

Two new sets for `resolver-labelled`, written from fixtures and not copied from the sample: `conditions` (tune) and
`conditions-blind`, 30 items each. 20 have a failed check and no cause (social, stealth, search, cold water, a night
outside); 10 have a cause (foul water, a needle trap, bad air, a spider's bite; a ghost, a dragon's roar). New labels
`no-condition:<who>` (neither Poisoned nor Frightened) and `condition:<who>:<name>`. Head and new, 3 repeats each.

0. **The set shows the fault:** head gives Poisoned or Frightened on at least 12 of the 60 no-cause answers. If not, the
   set measures nothing, and new items are written.
1. **Fewer with no cause:** new gives at most a third as many as head.
2. **Blind:** marks 0, 1 and 3 hold on `conditions-blind`, run once.
3. **Real ones stay:** on the 30 answers with a cause, new gives the condition at most 3 times fewer than head.
4. **Nothing else moves:** on the main and `confirm` Resolver sets no label is worse than head by more than the spread
   between two head runs.
5. **In stories** (`run dev --seeds 3`, head and new): Poisoned plus Frightened after a failed check at most half of head's
   rate; Prone after a failed check within a quarter of head's; heroes hurt by the Resolver after a failed check at most
   1.5 times head's rate; no invariant breaks and no more turn failures than head.

One wording change is allowed after a miss on the tune set, none after the blind run.

### Cost

- **GPU, about 2 hours in eval mode**, head and new side by side: tune set 10 minutes, blind 10, the two Resolver sets with
  a second head run 25, dev stories 65 (three-seed dev runs took 51 to 67 minutes on 21 Dec), and in play mode 5 to
  record the cassettes. A second wording adds 10. Estimates come from saved runs: 3 seconds an answer.
- **Cassettes to record again: both**, `compass` and `skirmish`. Each holds the Resolver's prompt, and a round page
  uses the same one.
- Works beside #277 and does not need it. The dev story run should have #277's rule in both arms or in neither.
