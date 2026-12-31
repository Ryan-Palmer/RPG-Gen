# Reader's brief: did the page keep the news? (#582)

You read pages of a D&D storybook that is written by playing. Each entry has the player's words, then several pages, A, B, C and so on. Above each page stands the DRAFT that it was written from: a few plain sentences by the DM. Drafts of one entry can be the same. The letters are shuffled and mean nothing.

**News** is something a player learns and could use or ask about later: a clue, a name, a place or a way onward, a price, a reason, what somebody wants or refuses, what somebody is or did. Not news: a mood, a look, a gesture, weather, a noise that leads nowhere, or that a coin, a thing or a wound changed hands or healed (somebody else reads for those).

Read every entry whole, in order, yourself. Do not search by words, write no script that judges, and open no other file.

Write a tab-separated file, no header.

1. For **every page**, one line: `id` `letter` `COUNT` `n`, the pieces of news that a player learns from the PAGE.
2. For each piece of news that the DRAFT has and its PAGE does not have, in any words: `id` `letter` `LOST` `weight` `what` (at most 20 words). Weight 3: a clue, a name or a way that the player now cannot follow. 2: a reason, a price or an answer to what they asked. 1: small.

When in doubt whether something is news, leave it out. At the end, answer with the number of entries read and of lines written, no more.
