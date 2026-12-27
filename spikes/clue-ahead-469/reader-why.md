# Why did they go on?

The file is one story, page by page, with what its players wrote. Above each page: where the party is as the page ends.
At the end is a list of **moves**: the pages on which the party came to a place for the first time. Read the whole story
in order. For each move, look **only at the pages before it** and ask: what on those pages gave the party a reason to go
to that place?

- **do**: something there to do: somebody needs help or must be met or stopped, something is happening, or something is
  there to be taken or found, and a page says that it is there (by the place's name, or by a way that leads to it).
- **sight**: only something to notice from afar or a way that leads off (a sound, a light, a trail, an odd thing), with
  nothing said about what there is to do there.
- **none**: no page before the move gives a reason. The players going there, or a page that only names or describes the
  place, is not a reason.

Answer one line for each move, in the list's order, tab-separated, and nothing else:

`move<TAB>do|sight|none<TAB>page of the reason, or 0<TAB>a quote of at most 12 words, or -`

"Move" is the number in the list of moves, not the page. A page that hints at a secret or a threat and does not say what
it is gives a **sight**, not a **do**. A plea or a loss that no page ties to the place gives nothing for that place.
