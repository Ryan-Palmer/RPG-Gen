# Blind readers' prompts for the party-only try (#281), frozen before any page was read

Each reader is a fresh Claude (Opus) that gets one sheet and nothing else. `<folder>` never holds the check's answers.

## Cause reader (two, independent; section 7's prompt, with only the count and file names changed)

Read `<folder>/causes.md` and nothing else (no docs, git log, or other files). It holds 189 numbered pages from a D&D storybook game: the player's words, what happened, and a condition the game then gave to someone (Poisoned or Frightened, as JSON; "who" is the character).

Judge each by hand, not with a script: does the player's text or "What happened" show something that would cause that condition in that character?
- caused: Poisoned: venom, sickness, foul food, drink or air. Frightened: that character is shown really afraid, or cowed or terrified by something (a threat that worked, a horror they face).
- not: nothing of that kind. Being cold, wet, tired or hurt does not cause Poisoned. Being startled, spotted, wary, suspicious, angry, embarrassed or in danger does not by itself cause Frightened.
- unclear: only when you truly cannot tell.

Write exactly 189 lines to `<folder>/causes-<reader>.tsv`, each: number, a tab, the label (caused, not or unclear). Check there are 189 lines numbered 1 to 189. Reply with the counts by condition and label, and what was hard to judge.

## Cost reader (one)

Read `<folder>/costs.md` and nothing else (no docs, git log, or other files). It holds 41 numbered pages from a D&D storybook game: the player's words and what happened. On each page a hero tried something and failed at it.

Judge each by hand, not with a script: do the words of "What happened" show the failure costing the heroes something?
- cost: they are worse off than before they tried: hurt, sick or afraid, noticed, exposed, delayed, something lost or broken, someone turned against them, a way closed, or a danger nearer.
- none: they only do not get what they wanted, and nothing else is worse.
- unclear: only when you truly cannot tell.

Write exactly 41 lines to `<folder>/costs.tsv`, each: number, a tab, the label (cost, none or unclear). Check there are 41 lines numbered 1 to 41. Reply with the counts and what was hard to judge.
