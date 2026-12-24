# Brief: does the hero still have it? (#284)

You get a sheet of numbered entries from a D&D storybook game. Each names one THING that belongs to a hero when the page begins, and shows what the PLAYER wrote, the
heroes' ACTs, the DICE (when there were any), the PLAN of the page (written first) and the PAGE (written from the plan).

For each entry: by these words, does the hero still have that thing when the page ends? Judge by reading, not with a script. Read the whole entry.

- `still`: nothing says it left the hero. It is used, held, drawn or not mentioned at all. Another thing that is handed over does not count.
- `gone`: dropped or put down and left, handed over, paid with, taken, stolen, sunk, broken, used up. The words must say it, by the thing's name or by words that
  take it in ("his gear", "what she carries", "her purse", "his blade" for a sword).
- `unclear`: a careful reader could say either.

Write one JSON line for every entry to the answer file you are told:
`{"n": 12, "label": "gone", "first": "plan", "why": "person", "words": "the goblin rips the pack from her shoulder"}`

- `first` (for gone and unclear): where it is first told: `player` (the player's line or an act), `plan`, or `page` (only the page's prose says it).
- `why` (for gone and unclear): `player` (the hero lets go of it on purpose), `dice` (a failed check or a lost contest), `person` (somebody takes or steals it), `other`.
- `words` (for gone and unclear): the words that say it, at most 20.

Read only this brief and the sheet.
