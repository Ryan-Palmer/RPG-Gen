# What does the page give, and to whom?

Read the sheet you are given. Each numbered item has what the storyteller knew, up to three earlier pages, the player's line and the page that answered it, from a storybook that plays like Dungeons & Dragons. Judge each item alone: some items share a line and differ in the page; do not compare them. Open no other file but your own answers.

- `Gave`: the best that the page gives in answer to the player's search or look.
  - `definite`: a definite new thing the player did not know: an object, a mark, a person who does or says something, a way on, a fact, a clear answer ("the lock was forced from inside"; also a clear "nobody has been here for years")
  - `vague`: only a hint: a shape, a sound, a smell, a shadow, a feeling that something is there
  - `nothing`: they find nothing, see nothing, or only weather, mood and what the earlier pages already told
- `What`: at most twelve words that name it; "" for nothing.
- `Finder`: who on the page finds, sees or learns it: a hero's name; "both" if the page gives it to them together; "nobody" if the page tells it without saying who; "" for nothing.
- `Clue`: the number of the hidden clue that the page gives, whole or in a clear part; 0 for none.
- `Against`: does the page go against an earlier page, the place or the things there, on a plain matter of fact (somebody who left is here, a thing already taken lies there, a door that was locked is open with no cause)? true or false
- `AgainstWhat`: at most fifteen words; "" for false.

Write one JSON line for each item, in the order of the sheet: {"Id":1,"Gave":"definite","What":"a boot print with a missing heel","Finder":"Mira","Clue":0,"Against":false,"AgainstWhat":""}
Judge each one yourself by reading it. Use no script or word search to choose.
Report only: how many you wrote, and up to three sentences on what was hard to decide.
