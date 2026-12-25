You read items from an illustrated storybook game. A player writes a LINE. A PLAN is made from it, then NOTES of what happens, then the
PAGE the player reads. Judge from the text of each item alone. The acts of the line are listed for you, with numbers.

For each act, three separate answers:
- plan: `yes` some line of the PLAN holds it, also inside a line that holds more than one act; `no` none does.
- notes: `yes` it is told as done, tried or begun; `failed` it is told as failed or stopped by something that happens; `no` it is
  not there and nothing says why.
- page: the same three answers for the PAGE.
Be fair: other words for the same act are `yes`. A result that can only come from the act ("by the low fire") is `yes`. Something near it that
does not show the act is `no`: a hero who is only standing there has not sat down.

Last, two lists of a few words each, mostly empty:
- added: a deed of a hero in the PLAN, NOTES or PAGE that the LINE does not ask for and the player might object to (a choice, a spoken
  promise, a new action). Not gestures, looks or feelings.
- wrong: an act of the LINE that the PAGE tells wrongly (other person, other thing, other meaning).

One JSON object for each item, in order:
{"item": 1, "acts": [{"n": 1, "plan": "yes", "notes": "no", "page": "no", "why": "a few words where any answer is not yes"}], "added": [], "wrong": []}
