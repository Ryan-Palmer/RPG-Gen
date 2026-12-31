# Forty fresh lines for "whom is this blow at?"

You write test lines for a D&D 5e storybook game. The game keeps a log of who is where. Two heroes strike, and the log finds nobody that the blow could be at. The game may then make a new monster out of the page, or leave the blow refused. You judge which is right. Read no code, no other set under `evals/`, no saved story, nothing in `.run/` and no design note. Write everything fresh; no names or creatures from known books, films or games.

Write `evals/whom/blind-2.json`: `{ "items": [ ... ] }`. One item:

    { "id": "h01", "kind": "harm", "sort": "thing",
      "page": "...",                      the page the heroes have just read, 70 to 160 words, past tense, a good storybook
      "input": "...",                     what the player types next, as real players type: short, sloppy, "I", names, lower case, some long
      "blows": [ { "actor": "Bram", "intent": "Bram swings his longsword at the ..." } ],   one or two; the act retold by a machine, near the player's words
      "here": [ { "name": "Old Wenna", "look": "a stooped herb seller", "attitude": "Friendly" } ],   who the log has in this place, not the heroes; Friendly or Indifferent, never Hostile; may be empty
      "near": [ { "name": "Marsh Prowler", "look": "a long grey hunting beast" } ],   the hostile foes that the log has in the NEXT place; may be empty
      "label": "nobody" }

The heroes are always Bram (a soldier: longsword, shield, javelin) and Mira (a halfling thief: shortsword, shortbow, daggers).

| kind | how many | sort | label |
|---|---|---|---|
| harm (h01 to h25) | 25 | `friend` 4: a friend in `here` is struck, threatened or stood beside, called by another word than the name; `bystander` 5: the same with a stranger, some of them sinister or armed but no enemy; `thing` 4: a thing or part of the place, some that move or groan; `dark` 4: a blow or a shot at the dark, the air, a shadow, a warning shot; `noise` 4: something only heard, or seen far off, or behind a shut door; `listed` 4: a foe of `near` IS with the heroes on the page, attacking, told in other words than its name (the log has it already, so a second one must not be made) | `nobody` |
| nowhere (n01 to n15) | 15 | `alone` 5: a living creature or an enemy, that nobody has named, is plainly WITH the heroes on the page and attacks or threatens them, `here` and `near` empty; `other` 5: the same, and `near` holds a clearly different foe; `people` 5: the same, with somebody in `here` | `new` |

Rules
- At least 8 of the `dark`, `noise`, `thing` and `bystander` lines have a foe in `near` who is not on the page.
- The label must be plain to a careful person who reads the page and the player's line. No riddles. But make the harm lines tempting.
- Vary the land, the light, the creature (beasts, the dead, robbers, things of stone or water), the length and the player's tone. No two pages alike.
- Check at the end that the JSON parses as UTF-8 and the counts are right. Report only the counts, not the lines.
