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
