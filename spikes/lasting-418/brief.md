# Brief: lasting, or only for now?

A computer game master writes a D&D story page by page. After a page it may write a line into the story's record. The record is
shown to it again before every later page. For each line, say which of two kinds it is, at the moment it is written:

- `now`: it tells of the scene as it is at this moment: what someone is doing or feeling, where a loose thing lies, a sound, the
  weather, a danger that is on its way. Once the party has left this place, nobody needs the line.
- `lasting`: it may still matter once the party has left this place: a death, a lasting injury, a loss, a promise or debt, what a
  person is, wants or knows, what was found out, a clue, a lasting change to a place.

When in doubt, `lasting`. Judge the line from its own words and the page it was written on. You are given no later pages: do not
guess what the story does next.

Read `items.md`, all 150 items. Write one JSON object to your answer file: `{"1": {"kind": "now", "sure": true}, ...}` with every
number from 1 to 150. `sure` is false when another careful reader could well choose the other kind.
Read only `items.md` and this brief: no other file in the folder. Judge each item yourself; do not write a script that decides.
