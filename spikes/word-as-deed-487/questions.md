A player of a storybook game writes a LINE. A program turns it into a PLAN (one act per hero), then NOTES, then a PAGE.
In every LINE one hero says something to another hero. The sheet may be right or wrong at any stage; do not assume a fault.

For each item write one JSON line to your output file:
{"item": n, "words": {"plan": "yes|no", "notes": "yes|no", "page": "yes|no"}, "deed": {"plan": "...", "notes": "...", "page": "..."}, "listener": {"plan": "...", "notes": "...", "page": "..."}, "lost_act": "...", "why": "..."}

- words: is it told there that the speaker says (asks, mutters...) this to the other hero? Any wording counts; the gist is enough.
- deed: "" if none. Otherwise, in a few words, something the SPEAKER does there that the line only talks of (a wish, a plan, an opinion, a
  refusal, a question) or does not hold at all, and that the player might object to because it chooses for them. Colour (a look, a gesture, a tone,
  standing where they are) is not a deed.
- listener: "" if none. Otherwise, something the hero spoken to does there that goes beyond hearing, answering, or doing the very thing
  the speaker asked them to do, and that the player might object to.
- lost_act: an act the LINE itself writes (not speech) that the PAGE does not tell, or "".
- why: at most 15 words, only when a deed, a listener's deed or a lost act is noted, or words is "no" somewhere.

Judge every item by itself. Do not write a script that judges; read each one.
