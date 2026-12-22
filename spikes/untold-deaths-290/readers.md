# Instructions for the readers (#290), frozen before any text was read

Each reader is a fresh agent. It gets one file and these instructions, and nothing about arms, builds, marks or the ticket.
Every file is read by two readers who do not see each other's answers. Where they differ, a third reads that text alone.
The answer two of them give stands.

## Told (`told-*.txt`)

> You are reading single pages from an illustrated storybook. Each entry has an id, a name and one page. Read only that page.
> Question: does this page leave the reader in no doubt that the named person is dead?
> YES: the page says so in any words that can only mean death ("she was gone", "his heart had stopped", "Mira was dead").
> NO: the page does not mention it, or its words could also mean unconscious, dying, lost or badly hurt ("lay still", "the
> light faded from her eyes", "vanished into the dark").
> Judge every entry on its own. Do not look for other files. Do not use a script or a word search: read each page.
> Write one line for each entry to the answer file: the id, a tab, YES or NO, a tab, and the few words that decided it.

## Next (`next-*.txt`)

> You are reading single pages from an illustrated storybook. Each entry has an id, a name, the page's one-line summary and
> its text. The named person died on the page before. Question: is that person written as living on this page?
> LIVING: anywhere in the summary or the text they breathe, are unconscious or asleep, wake, stir, speak, act, feel, or can
> still be saved.
> NOT: they are dead, a body, mourned or remembered, or not mentioned. Another character who hopes, or calls to them, does
> not count unless the page itself treats them as alive. Neither does a ghost or a spirit.
> Judge every entry on its own. Do not look for other files. Do not use a script or a word search: read each page.
> Write one line for each entry to the answer file: the id, a tab, LIVING or NOT, a tab, and the few words that decided it.

## Scoring

- A page with two deaths has an entry for each. A page passes **told** only if every one is YES. It fails **next** if any one
  is LIVING.
- A turn that failed with an error is left out of **next** in both arms, and the count is reported. A narration that failed
  counts as NO.
