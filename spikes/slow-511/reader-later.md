# Did anything come of it?

Read `later.md`. Each numbered item has a player's line, the page that answered it, what that page gave, and the next four or five pages with the player's lines. Open no other file but your own answers.

- `Player`: does the player come back to what was given in one of the later lines (uses it, follows it, asks about it)? true or false
- `Story`: what do the later pages make of it?
  - `leads`: something new comes of it: an answer, a meeting, a way, a danger, a change
  - `again`: it is mentioned or seen again, but nothing new comes of it
  - `gone`: it is never mentioned again
  - `undone`: a later page takes it back or contradicts it
- `Worth`: was it by its nature something that OUGHT to lead on (a strange object, a name, a track, a secret), or only a plain answer that was complete in itself (the depth of the water, the coast is clear)? `ought` or `complete`

Write one JSON line for each item, in order, with the item's own number: {"Id":1,"Player":false,"Story":"gone","Worth":"ought"}
Judge each one yourself by reading it. Use no script or word search to choose.
Report only: how many you wrote, and up to three sentences on what was hard to decide.
