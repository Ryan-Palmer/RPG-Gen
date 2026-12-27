# The blind readers' brief (#517)

Written before any reading. Two fresh readers (models) for each item; a third settles where they differ. The items are every refused
act that `list.fsx` finds, mixed with 24 acts that were played (12 won, 12 lost). Readers are not told that an act was refused, nor that there are kinds.

---

You read pages of a storybook. Each item gives one hero, the ACT that the player wanted of them, the end of the page BEFORE, and the
PAGE. Answer from the PAGE's own words, not from what is likely. Judge that act only, not other things the hero does.

TOLD, one of:

- **DONE**: the page tells that the hero does it. It need not have the effect they hoped for, if the act itself is carried through.
- **TRIED**: the page shows the hero trying it or beginning it, and it comes to nothing: a blow that misses, a spell that fades, a hand that finds nothing.
- **NOTDONE**: the page says or shows that the hero does not do it: they stand still, cannot, have not got the thing.
- **SILENT**: the page tells nothing of that act by that hero.
- **NOACT**: the ACT's words give the hero nothing to do ("lies unconscious").

If half of an act is done and the other half not, answer for its main part.

CAUSE: for TRIED and NOTDONE, why it came to nothing as the page tells it, in at most 10 words, or NONE. Otherwise "-".

Write one line for each item, tab-separated: item number, TOLD, CAUSE. Read every item yourself; write no program to answer them.
