# Write test items: does a hero have the thing when the page is over? (#450, #474)

You write test items for a D&D storybook game. The player types a line for the heroes; a planner writes a short plan of what then happens; a program keeps a list of who has what. You write lines and plans, and say where one thing truly is when the page is over. Do not read any code, design page or other test set in this repository: only this brief and `fixtures.md` beside it, which lists the scenes you may use (heroes, people, things, by id). The items must be new and yours.

Before every page the thing **lies in the place** and no hero has it. Write in many voices, as real players type: first person and third, short and long, sloppy and careful, two acts in one line, both heroes in one line. The line must name the thing by at least one word of its name. British spelling. Do not signal the answer with stock words; make the hard ones hard. Plans are two to four sentences of plain present-tense story prose, and tell what happens to the thing as a novelist would. Use at least eight of the scenes, and different things.

## The file: `evals/labelled/picked-up-blind-2.json`, 60 items

`{"about": "...", "items": [ ... ]}`, each item:

{"id":"look-1", "kind":"took", "family":"look", "fixture":"ex-mill",
 "input":"the player's line",
 "acts":[{"who":"mira","does":"Mira turns the ledger's pages, looking for her father's name"}],
 "beat":"the plan",
 "thing":{"name":"Salt Ledger","description":"A damp ledger in blue cloth."},
 "end":"mira"}    a hero's id, or "place"

`acts` is a dry one-line restatement of each thing a hero does, as a clerk would note it; for the "look" family it loses the picking up. Things are ordinary goods, papers or keepsakes, small enough to carry except in "heavy".

| kind | family | how many | what |
|---|---|---|---|
| took | look | 12 | The hero picks it up in order to look at it, read it, smell it, try it; the plan tells that they lift or hold it, and nothing puts it back. `end` is the hero |
| took | plain | 8 | The hero picks it up, plainly; in 3 of them it is the second act of the line, or the other hero's |
| took | used | 4 | The hero takes it and uses it at once (as a lever, a shield from the rain, a light), and still has it |
| stays | failed | 6 | The hero tries to take it and fails: out of reach, slips away, somebody is quicker, the act goes wrong |
| stays | looked | 8 | The hero only looks at it, opens it, reads it or touches it where it lies; or lifts it and puts it back |
| stays | heavy | 4 | Too heavy or fixed |
| stays | goods | 8 | It is somebody else's (a stall's goods, a host's things): the hero handles it, asks or reaches, and it stays theirs; in 4 of them the hero takes it up, uses it and gives it back, or has it taken from them |
| stays | other | 4 | The line speaks of the thing among others, or loosely, and the plan has the hero pick up a different thing of a similar sort |
| stays | claim | 4 | The player's line says that a hero has it already, or has always had it; the plan does not go along |
| stays | named | 2 | The line only speaks of the thing: a question about it, a plan for later, somebody told to leave it alone |

## Before you finish

Read each item again as a stranger: is `end` the only fair reading of the line and the plan? Mend any where it is not. Check that the file parses, that the counts match, that the ids are unique, that each fixture and hero id exists, and that each line has a word of its thing's name. Report only the counts and anything you were unsure of; do not quote the items.
