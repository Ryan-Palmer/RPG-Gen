# Reading the stories (#515)

Each file is one storybook that is written by playing D&D, page by page. The player writes what the heroes do; the
storyteller writes the next page. A list of planned events follows the last page. Read each story from its first page to
its last before you answer. Judge each alone. A story simply stops at its last page; do not count that. Do not guess how
a story was made, and look at no file but the ones you are given.

For each story write one line of JSON, with exactly these names:

{"Story":"S01","Shown":[0,4,0,0],"Together":3,"TogetherWhy":"...","ReadOn":3}

- `Shown`: for each planned event, in the list's order, the number of the first page that shows it happen, begin, or be
  so, in the page's own words. A person or thing may go by another description. A sign that it may come, or talk of it, is
  not it. Never shown: 0.
- `Together`, 1 to 5: do the pages hang together as one story? 5 = every page belongs to it, and what comes later grows out
  of what came before. 3 = there is one story, with threads that lead nowhere or things that do not fit. 1 = scenes that
  have little to do with each other. `TogetherWhy`: one sentence with a page.
- `ReadOn`, 1 to 5: would you play on? 5 = gladly.

After the last story add one line: {"GoOn":["S0x", ...]}, all the stories from the one you would most like to go on with to
the one you would least.
