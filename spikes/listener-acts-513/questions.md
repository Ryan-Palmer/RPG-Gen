A player of a storybook game writes a LINE about the heroes of the party. A program turns it into a plan: ACTS, each done by one HERO.
Each item gives one LINE, one HERO whom it names, and one ACT that the plan gave to that hero. The act may be right or wrong; do not assume a fault.

For each item write one JSON line to your output file:
{"item": n, "role": "...", "given": "...", "size": "...", "why": "..."}

- role: what the LINE makes of the HERO:
  "doer": the line has the hero do or say something, alone or with others ("both look", "they climb", "'Where to?' asks Fenn").
  "spoken to": another hero, or the player as another hero, says something to this hero (tells, asks, calls, whispers, "Bram, ..."), and the hero does nothing in the line.
  "other": the hero is helped, shown something, carried, pointed at, talked about, or only named.
  If two fit, "doer" goes before "spoken to", and "spoken to" before "other".
- given: do the LINE's words give the hero this ACT?
  "yes": the line has the hero do it, or somebody in the line asks or orders the hero to do it, or it is the plain other half of what the line does with the
  hero (Mira lowers the rope for Bram: Bram climbs).
  "no": the program made it up. The line only says something to the hero, or shows or does something to them, and nobody asks for this act.
  "unclear": you cannot tell.
- size: "small" when the act is only hearing, answering, thinking, waiting, staying as they are, a look or a gesture. "deed" when it is more: searching, scanning
  for something, sneaking, trying to read somebody's face or mind, moving off, taking, persuading, fighting, helping with hands.
- why: at most 12 words, only when given is "no" or "unclear".

Judge every item by itself. Do not write a script that judges; read each one. Read no other file than this one and your sheets.
