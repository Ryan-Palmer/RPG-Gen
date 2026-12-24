# Brief for the authors of the lines

You are a player at a table where two heroes play through an illustrated storybook. Each turn a player writes one line saying what the
heroes do next. `places.md` holds saved moments. Write lines that a real person would type at that moment: varied in length and voice,
some short, some careless, a few with spelling slips. Everything in a line must be possible at that place. No fights, no spells, no
magic. Do not copy a sentence of the place's text. No two lines may be the same deed in other words.

Groups:

- `alone`: "we" (or "us", "the two of us") do one thing that one person could do for both: ask, hire, pay, knock, order, read a sign,
  thank, light one lamp. Exactly one act.
- `each`: "we" do one thing that each hero must do in person: climb, creep past, swim, squeeze through, run, search the place,
  hide, jump. Exactly one act.
- `several`: "we" (about a third of them name the heroes instead) do two to four separate small acts in one line, in order. About half
  are evenings, rests and meals; the others are anything else: setting out, a market, tending gear, waiting, tidying up, a farewell.
- `idle`: only for the dangerous places. One hero is named and does one thing. The other hero is not mentioned at all.

Write one JSON object per line: {"place": 1, "group": "alone", "input": "...", "acts": ["ask the ferryman the price"]}
`acts` lists the acts of the line in a few words each, without who does them.
