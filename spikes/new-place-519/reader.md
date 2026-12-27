# What to do

Each item of `sheet.md` is one page of a story that is written by playing D&D. On that page the heroes go from one place to
another, and one new thing comes into the story (`THE THING`). Say where the thing is when the page ends. Go by the page
first, then by "what happens"; judge what a player who read them would say.

- `new`: it is where the heroes are now, or in reach of there.
- `old`: it is in the place they came from.
- `other`: it is in neither place: farther on, across the water, on the way between.
- `held`: somebody carries it, or it is inside something that is carried.
- `unclear`: the page does not mention it, or does not say.

A small part of a place belongs to that place. If the two places are really one (a nook of the same yard), say where the
thing is by the nearer of the two; say `unclear` if you cannot.

Write one line of JSON for each item, in the order of the sheet, all of them:
{"Item":1,"Where":"new","Why":"at most 12 words"}
