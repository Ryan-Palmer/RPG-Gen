# Write test items: where is a thing when a page is over? (#455, #450)

You write test items for a D&D storybook game. The player types a line for the heroes; a planner writes a short plan of what then happens; a program keeps a list of who has what. You write lines and plans, and say where one thing truly is when the page is over. Do not read any code or design page in this repository: only this brief and `fixtures.md` beside it, which lists the scenes you may use (their heroes, people and things, by id). The items must be new and yours.

Write in many voices, as real players type: first person and third, short and long, sloppy and careful, a quoted line, two acts in one line, pronouns after the first mention. The thing must be mentioned in the line in some natural way, but not always by its full name. British spelling. No item may copy another's phrasing. Do not signal the answer with stock words; make the hard ones hard. Plans are two to four sentences of plain present-tense story prose, and tell what happens to the thing the way a novelist would, not like a stock list. Use at least eight of the scenes, and different things.

## File 1: `evals/labelled/placed-blind.json`, 72 items

`{"about": "...", "items": [ ... ]}`, each item:

{"id":"look-1", "kind":"took", "family":"look", "fixture":"ex-mill",
 "input":"the player's line",
 "acts":[{"who":"mira","does":"Mira turns the ledger's pages, looking for her father's name"}],
 "beat":"the plan",
 "thing":{"id":"bram-shield"}    a thing already in the scene, by its id
      or {"name":"Salt Ledger","description":"A damp ledger in blue cloth.","at":"here"},    a new small thing, lying there ("here") or carried by a hero (their id)
 "end":"mira"}    a hero's id, or "place"

`acts` is a dry one-line restatement of each thing a hero does, as a clerk would note it; it may lose a detail of the line. New things are ordinary goods or keepsakes, not weapons or armour (for those use the scene's own). Before the page, a thing named by `id` is where `fixtures.md` says it is.

| kind | family | how many | what |
|---|---|---|---|
| took | look | 9 | The thing lies there. The hero picks it up in order to look at it, read it, smell it, try it; the plan tells that, and they still have it at the end. `end` is the hero |
| took | plain | 5 | The thing lies there and the hero picks it up, plainly |
| took | again | 4 | A hero put it down earlier (say so in the line or plan; `at` is "here"), and now takes it back, some to use at once |
| let-go | left | 8 | A hero's thing is put down, leaned, hung, hidden or left behind, on purpose, and it stays there |
| let-go | dropped | 4 | A hero drops their thing to have their hands free, or lets it fall. At least one shield |
| let-go | thrown | 4 | A hero throws their thing at something, into something or away, and it stays where it lands. At least one shield |
| kept | held | 18 | The hero STILL has the thing at the end, though the line sounds like letting go: throws one end of a rope and holds the other; sets a thing down and takes it up again; swings, leans on or raises it; puts it away in their own pack; wants to throw it but thinks better of it; a try that goes wrong and does not lose it |
| stays | failed | 5 | The thing lies there, the hero tries to take it and fails; it stays |
| stays | looked | 5 | The hero only looks at it, touches or reads it where it lies |
| stays | heavy | 3 | Too heavy or fixed |
| stays | goods | 4 | It lies there and is somebody else's (a stall's goods, a host's things); the hero handles it, or asks, or reaches, and it stays theirs |
| stays | claim | 3 | The player's line claims that a hero has it already, or has always had it; the plan does not go along |

"end" is "place" for every let-go and stays item.

## File 2: `evals/play/placed-lines.json`, 24 items

Lines only, to be played by the real game. Same shape, without `beat` and `acts`, plus `seen`: one sentence that shows a new thing in the scene ("A coil of tarred line lies by the bollard."), "" for a thing named by its `id`. `end` is where the line plainly puts it. New lines, not those of file 1. 10 of kind `took` (4 look, 3 plain, 3 again), 10 of kind `let-go` (4 left, 3 dropped, 3 thrown; at least 3 shields among them), 4 of kind `kept`. Nothing that could reasonably need a roll or that a person would object to.

## Before you finish

Read each item again as a stranger: is `end` the only fair reading of the line and the plan? Mend any where it is not. Check that both files parse, that the counts match, that the ids are unique and that each fixture and thing id exists. Report only the counts and anything you were unsure of; do not quote the items.
