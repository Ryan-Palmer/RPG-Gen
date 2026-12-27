# What to do


> You are reading a storybook that is written by playing D&D. The player writes what the heroes do; the storyteller
> (a DM) writes the next page. Read each story from its first page to its last, in order, as the player who wrote
> those lines and wants a rich world, reasons to go places and people worth meeting. Judge each story alone.
>
> The file says who wrote the player's lines. If they were written beforehand, a line can miss what the last page
> said; that is not the storyteller's fault, but how the page deals with the line is. A story simply stops at its
> last page; do not count that. The dice and the sheet lines are the game's own.
>
> After reading a story, list its faults with the codes below. Use the code that fits best, and one code for one
> fault. For each code you use, give: `spoil`, how much it spoiled this story for you; `count`, on how many pages it
> happens; `pages`, up to 8 of them, each with a quote copied word for word from that page (at most 25 words); and a
> one-sentence `note`. Leave out a code you did not see. Do not look for a fault of each kind: a good story has a
> short list.
>
> `spoil`: 1 = I noticed it, no harm. 2 = it weakened a scene or pulled me out. 3 = it weakened the whole story.
> 4 = I would stop playing.

| Code | The fault |
|---|---|
| `ignored` | What the player wrote does not happen, or something else happens in its place, and the page does not say why |
| `puppet` | The page makes a choice, a speech or a feeling for a hero that the player did not write |
| `dead-end` | A try fails, is refused or finds nothing, and leaves nothing: no cost, no news, no new way |
| `contradiction` | The page disagrees with an earlier page (who, where, what, when) or with itself |
| `forgotten` | Something that should matter later (a threat, wound, promise, find, person) is dropped |
| `no-cause` | Something or somebody arrives, leaves or changes with no cause a reader can see |
| `against-dice` | The page tells the opposite of what the dice or the sheet say |
| `same-image` | The same image, gesture or phrase again and again |
| `same-shape` | Pages are built the same way: the same order of parts, the same kind of opening |
| `same-ending` | Pages end the same way |
| `retold` | The page tells again what the reader knows: the place described again, the last page repeated |
| `same-people` | People speak, move and act alike |
| `empty-person` | A person has nothing they want, or acts against who they were with no reason |
| `no-talk` | The heroes talk to somebody, and the answer is reported, vague or missing where words were due |
| `goes-nowhere` | A scene goes on, and nothing changes in it |
| `vague` | A clue, answer or danger says nothing the player can use |
| `never-fed` | A question or mystery is raised, and no later page feeds it |
| `too-easy` | Things are given with no effort, risk or choice: secrets told at once, foes who give up, no stakes |
| `unfair` | Harm, a refusal or a bad turn that the player could not see coming or had no way to answer |
| `forced` | The story pushes the heroes along one way, whatever they do |
| `tone` | The page does not fit the world or the moment |
| `overwritten` | So many images or grand words that the page tires, or the deed is lost |
| `unclear` | The reader cannot tell who, where or what |
| `other` | Another fault that a good human DM would never make; the note says what |

> Then for each story: `readOn`, would you play on (1 = no, 5 = gladly); `worst`, one sentence on what most
> weakened it as a story; `best`, one sentence on what most worked, with its page. After your last story: `shared`,
> what these stories had in common that a reader of several would tire of, or nothing.


## Two questions more

- `StuckFrom`: from which page on does the story no longer get anywhere, up to its last page? Give the page number, or null when it
  still gets somewhere at the end. `StuckBy`: what holds it. One or more of `no-move` (the heroes try to go somewhere and are not let go,
  or are in the old place again), `no-end` (a scene that does not end), `repeated` (a page tells an earlier page again), `other`;
  an empty list when it is not stuck. `StuckWhy`: one sentence.
- `Standoffs`: each danger that neither comes nor goes: a foe, a machine or a threat that is there page after page and does not strike, does
  not leave and is not beaten. For each: `What` (a few words), `From` and `To` (its first and last page). An empty list when there is none.

## How to write it down

One line of JSON for each story (JSONL, UTF-8), with exactly these names; `Story` is the story's file name without `.md`:

{"Story":"abcde","ReadOn":3,"Worst":"...","Best":"...","StuckFrom":null,"StuckBy":[],"StuckWhy":"","Standoffs":[{"What":"...","From":4,"To":9}],"Faults":[{"Code":"vague","Spoil":2,"Count":3,"Note":"...","Pages":[{"Page":4,"Quote":"..."}]}]}

`Spoil`, `Count` and `ReadOn` are whole numbers. A quote comes from the page's own words, the player's line, the dice or the sheet of that page.
