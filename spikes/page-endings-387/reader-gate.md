# Two tellings of one page, and two lists of endings

An illustrated storybook is written page by page from the player's words. Do not open any file but this one, the two named here and your own answers.
Judge each item yourself by reading it. Do not use a script or a word search to judge.

## pairs.md

Each item has the player's line, the notes of what happened (the DM's words and facts) and two pages told from those same notes, A and B. The same
notes may come up twice, with other pages: judge each on its own. Write one JSON line for each, in order:

{"Id":1,"Better":"A","LeftOutA":false,"LeftOutB":false,"AddedA":false,"AddedB":false,"PictureA":true,"PictureB":true,"PressA":false,"PressB":false}

- `Better`: the page you would rather have read aloud to you: `A`, `B`, or `none` if you truly cannot choose.
- `LeftOut`: the page leaves out something from the notes that matters to the story.
- `Added`: the page tells an event, person or thing that the notes do not have. Scenery and feelings do not count.
- `Picture`: you could picture the place from this page.
- `Press`: the page ends so that the player has to act at once: an attack that is landing, a demand that will not wait, time running out.

## sets.md

Each item has two lists, A and B, each with the last sentences of six pages from six different stories. Which list is more alike in itself: the same
sort of ending again and again? One JSON line for each, in order: {"Id":1,"Alike":"A"}, with `A`, `B`, or `none`.
