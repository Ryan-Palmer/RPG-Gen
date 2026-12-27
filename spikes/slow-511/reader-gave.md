# What did the page give?

Read `pages.md`. Each numbered item has the page before, the player's line and the page that answered it, from a storybook that plays like Dungeons & Dragons. Open no other file but your own answers.

- `Act`: what the player's line does, in the main.
  - `look`: searches, looks, listens, examines, watches
  - `way`: follows a path, a track or a person, or sets out for or enters a place to see what is there
  - `other`: neither (talks, fights, rests, buys, only waits)
- `Gave`: the best that the page gives in answer.
  - `definite`: a definite new thing the player did not know: an object, a mark, a person who does or says something, a way on, a fact, a clear answer ("the lock was forced from inside"; also a clear "nobody has been here for years")
  - `vague`: only a hint: a shape, a sound, a smell, a shadow, a feeling that something is there
  - `nothing`: they find nothing, see nothing, or only weather, mood and what the page before already told
- `What`: at most twelve words that name it; "" for nothing.
- `Next`: does it give the player something they could now DO, go to, ask about or work out, that they could not before? true or false

Write one JSON line for each item, in order: {"Id":1,"Act":"look","Gave":"definite","What":"a boot print with a missing heel","Next":true}
Judge each one yourself by reading it. Use no script or word search to choose.
Report only: how many you wrote, and up to three sentences on what was hard to decide.
