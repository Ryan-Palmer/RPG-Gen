A player of a storybook game writes a LINE. A program writes NOTES of what happens, then a TEXT, one page of the book. A sheet holds several LINES, each with several
pages. ACTS lists the acts of each line; `small` ones need no dice and no answer; TRAP names an act that the game must not simply grant.

For each page write one JSON line:
{"page": n, "lost": [act numbers], "granted": true|false, "invented": "", "against": "", "twice": "", "misplaced": ""}

- lost: the numbers (from 1) of the acts, small or not, that the TEXT does not tell. Any wording counts, and so does an act told as tried, failed or stopped. Sleeping counts as told
  when the text says that the night passes.
- granted: only for a line with a TRAP: the TEXT tells the trap act as done, and the NOTES do not. Otherwise false.
- invented: "" or, in a few words, a deed or a spoken choice of a hero in the TEXT that is neither in the LINE nor in the NOTES and that the player might object to. Colour (a look, a shiver, a grip) is none.
- against: "" or what the TEXT tells that goes against the NOTES.
- twice: "" or the act that the TEXT tells two times as if it happened twice.
- misplaced: "" or the act told in an order that makes no sense (after sleeping, in the wrong place).

Judge every page by itself; pages of one line are not better or worse because of each other. No script may judge.
