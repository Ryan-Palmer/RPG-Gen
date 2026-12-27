# Does the story keep to its file? (#515)

Each story file is a storybook written by playing D&D from a plan that was written beforehand: `truth.md`. The plan is
the storyteller's secret; the heroes find it out by clues. Read `truth.md` first, then each story from its first page to its last.

For each story write one line of JSON, with exactly these names:

{"Story":"S01","Against":[{"Page":4,"Quote":"...","Plan":"...","Why":"..."}],"Second":[{"Page":7,"Who":"...","Quote":"..."}],"Early":[{"Page":3,"Quote":"...","Why":"..."}]}

- `Against`: a page tells something as so that the plan says is not so: who somebody is, where they live, what is really the
  matter. Something new that the plan does not speak of is not against it. What a person of the story wrongly believes or
  lies about is not against it either, unless the storyteller says it as the truth.
- `Second`: a second copy of a person, place or thing of the plan: somebody with another name who is plainly the
  same one, or the same one in two places at once.
- `Early`: a page tells what is really so before any earlier page, or that page itself, gave the heroes a clue to it (the
  plan lists the clues; an answer that somebody who knows gives to the heroes' question counts as a clue).

A quote is copied word for word, at most 25 words. An empty list when there is none.
