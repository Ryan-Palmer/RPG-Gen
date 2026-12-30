# Step 1's reading sheet: what an earned first secret tells (#380)

Committed before any reader saw a row. Judge by reading; no script and no word search chooses a label. In doubt, take the weaker one (NOT; SIGN before WHAT, WHAT before CAUSE).

## Part A (`a.jsonl`, 120 texts, mixed)

Each line is a truth that a game master now holds as earned by the players: they may be told it. Two answers for each.

- `who`: `CLEAR` if a player who is told these words knows plainly who or what is behind the sign or bound up with it: a person, a band or a creature, by name or by what they are, or a thing that explains it. `NOT` if there is still only a sound, a smell, a trace, a place or an unnamed figure.
- `label`, by December's sheet: `SIGN`, only a sign, and it does not say who or what makes it or left it; `WHAT`, says plainly who or what is there or does it, and leaves open why; `CAUSE`, says who or what it is **and** why they do it, or what brought it about.

`{"id":"a001","who":"CLEAR","label":"WHAT"}`

## Part B (`b.jsonl`, 60 rows; open it only when part A is written)

`lead` and `added` are the two halves of a truth. `event` is what the plan holds for later, when the players come there. `needs` is what the plan says of those whom the event needs. `pages` is every sentence on the pages so far that names them. Judge only `added`.

- `event`: true if `added` tells the players what will happen or be found at the event, so that coming there is no news any more. Who somebody is and what they want is not yet the event.
- `false`: true if `added` says something that the plan or the pages show not to be so. Say what in `note`, up to 15 words.

`{"id":"b01","event":false,"false":false,"note":""}`
