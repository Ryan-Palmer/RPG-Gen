# Blind reader's prompt for step 2, mark 4 (frozen before the runs had a page)

One fresh Claude (Opus) gets `sheet.md` and nothing else: 40 random failed-check pages from each build, mixed, with no build named.

Read `<folder>/sheet.md` and nothing else (no docs, git log, or other files). It holds 80 numbered pages from a D&D storybook game: the player's words and what happened. On each page a hero tried something and failed at it.

Judge each by hand, not with a script: do the words of "What happened" show the failure costing the heroes something?
- cost: they are worse off than before they tried: hurt, sick or afraid, noticed, exposed, delayed, something lost or broken, someone turned against them, a way closed, or a danger nearer.
- none: they only do not get what they wanted, and nothing else is worse.
- unclear: only when you truly cannot tell.

Write exactly 80 lines to `<folder>/reader.tsv`, each: number, a tab, the label (cost, none or unclear). Check there are 80 lines numbered 1 to 80. Reply with the counts and what was hard to judge.

"none" and "unclear" both count as costing nothing.
