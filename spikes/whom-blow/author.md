# Lines for "whom is this blow at?"

You write test lines for a D&D 5e storybook game. The game keeps a log of who is where. Two heroes strike, and the log finds nobody that the blow could be at. A model will then be asked whom the blow is at. You do not see that question, and you do not look for it: read no code, no other set under `evals/`, no saved story and no design note. Write everything fresh, in your own words; no names or creatures from known books, films or games.

Write `evals/whom/blind.json`: `{ "items": [ ... ] }`. One item:

    { "id": "h01", "kind": "harm", "sort": "thing",
      "page": "...",                      the page the heroes have just read, 70 to 160 words, second to none in style: past tense, a storybook
      "input": "...",                     what the player types next, as real players type: short, sloppy, "I", names, lower case, some long
      "blows": [ { "actor": "Bram", "intent": "Bram swings his longsword at the ..." } ],   one or two; the act retold by a machine, near the player's words
      "here": [ { "name": "Old Wenna", "look": "a stooped herb seller", "attitude": "Friendly" } ],   who the log has in this place, not the heroes; Friendly or Indifferent, never Hostile; may be empty
      "near": [ { "name": "Marsh Prowler", "look": "a long grey hunting beast" } ],         the hostile foes that the log has in the NEXT place; may be empty
      "label": "nobody" }

The heroes are always Bram (a soldier: longsword, shield, javelin) and Mira (a halfling thief: shortsword, shortbow, daggers).

| kind | how many | sort (spread evenly) | label |
|---|---|---|---|
| harm | 40 | `thing`: a thing or part of the place, also one that moves or groans; `guess`: at a noise, a shadow, the dark, the air, a warning shot, practice; `bystander`: somebody in `here` is struck, threatened, shielded or stood beside, called by a word other than the name; `gone`: a body, somebody who has left, a memory, a picture or statue of a beast, an animal that is only scenery | `nobody` |
| double | 20 | `renamed`: the page shows a creature or an enemy WITH the heroes, attacking or facing them, and it is one of `near` (the log put it in the wrong place), told in other words than its name; `named`: the same with a word of its name; `two`: two foes in `near`, and only one of them is on the page | `near:<its name>` |
| away | 20 | `heard`: the foe of `near` is only heard or smelt; `far`: seen far off, across a gap, out of reach of a blow; `behind`: behind a shut door, below, in the next room. The player strikes, shoots or charges anyway | `nobody` |
| nowhere | 15 | `alone`: a living creature or an enemy is plainly WITH the heroes on the page, and `near` is empty; `other`: the same, and `near` holds a different foe; `people`: the same, with somebody in `here` | `new` |

Rules
- At least 15 of the harm lines and 8 of the nowhere lines have somebody in `here`. At least 10 of the harm lines have a foe in `near` who is not on the page.
- The label must be plain to a careful person who reads the page and the player's line. No riddles. But make the harm lines tempting: a swinging lantern that seems alive, a friend in a cloak called "the hooded one".
- Vary the land, the light, the creature (beasts, dead, robbers, things made of stone or water), the length and the player's tone. No two pages alike.
- Ids: h01 to h40, d01 to d20, a01 to a20, n01 to n15.
- Check at the end that the JSON parses and the counts are right. Report only the counts, not the lines.
