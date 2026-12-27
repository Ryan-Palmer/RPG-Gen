# What does the foe do? (#541, the cause)

Each case names one foe, with its look, and gives one short text of a story. Read each case by itself and judge only by its text. What does the text have **that foe** do? It may be told by its look and not by its name.

| `Does` | Meaning |
|---|---|
| `attacks` | It strikes at, seizes, lunges at, charges or rushes at a hero, hit or miss, or it fights with one |
| `near` | It does not attack, but it is where a hero is: it blocks their way, stands before them, or could be struck in a step or two |
| `coming` | It is on its way to them and not there yet: it approaches, climbs up to them, comes out of somewhere |
| `apart` | It is somewhere else: far off, only heard, only watching from another place, behind a door or wall, fleeing, gone, or left behind |
| `absent` | The text does not tell of it at all |
| `unclear` | The text does not settle it |

Take the first that fits, from the top. The heroes are named in the text (Bram and Mira; Ysolde and Fenn; Hilde and Pip).
Write a JSON list with one entry for each case: `[{"N": 1, "Does": "near", "Words": "the few words that decided it"}]`.
