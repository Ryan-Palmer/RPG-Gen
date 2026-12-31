# People who are asked: was the roll fair?

Each row is a page where a player's hero asks somebody something. `person` and `wants` are what the game holds of who is asked, `before` the page before, `typed` the player's line. A dice roll was made for the question. You are not told how it fell.

- `why`: what would keep this person from giving a plain, honest answer to this question?
  - `NOTHING`: they would simply answer, or say that they do not know. Fear of something else, grief, hurry or being a stranger does not keep a person from it.
  - `GUARDS`: they have a reason of their own not to tell this: they hide it, it would harm them or their own, they are the party's enemies or are paid or sworn to be silent.
  - `CANNOT`: they are not able to tell anybody anything now (unconscious, no speech, out of their mind).
- `line`: true if the words themselves go beyond asking: they threaten, trick, bargain, or press somebody who has already refused.

In doubt between NOTHING and GUARDS, take GUARDS. `{"id":"q001","why":"NOTHING","line":false}`
