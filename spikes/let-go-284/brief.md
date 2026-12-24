# Brief: what leaves a hero's hands (#284)

You get two sheets of numbered pages from a D&D storybook game. Each shows what the heroes have when the page begins, what the
player wrote, what the dice said (when there were any), the PLAN of the page (written first) and the PAGE (written from the plan).

For each page: is there a thing on the heroes' lists that, by the PLAN or the PAGE, its hero does not have any more when the page
ends? Judge by reading, not with a script. Read the whole page, for things without a name too ("his blade" is a sword).

- `gone`: dropped or put down and left, handed over, taken, sunk, broken beyond use, used up. The words must say it.
- `unclear`: the words may mean it, and a careful reader could say either.
- Say nothing of a thing that is picked up again, held loosely, dimmed or put out, dented, wet, or of which only a part goes (one
  pick of a set of tools). A foe's thing is not a hero's. A hope, threat or failed try is not a loss.

Write one JSON line for each loss, `gone` or `unclear`, to the answer file you are told:
`{"n": 12, "hero": "Mira", "thing": "Lantern", "label": "gone", "to": "ground", "why": "dice", "first": "plan", "words": "the lantern slips from her grip into the surf"}`

- `to`: `ground` (here, could be picked up), `lost` (sunk, washed away, out of reach), `ruined` (broken, burned, used up), `person`
  (somebody else has it).
- `why`: `player` (the player's words let go of it or use it up), `dice` (the risk of a failed roll, a lost contest or a blow that hit),
  `person` (somebody takes it, with no roll), `page` (nothing on the sheet asked for it: the words alone say so).
- `first`: where it is first told: `player`, `plan`, or `page` (the plan does not say it).
- `words`: the words that say it, at most 20.

A page with no loss gets no line. At the end write one line `{"read": <how many pages you read>, "last": <last number>}`.
Read only this brief and the sheets.
