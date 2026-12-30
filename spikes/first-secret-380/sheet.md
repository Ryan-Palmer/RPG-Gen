# Reading sheets: does the first secret have a cause? (#380, 30 December)

Written before any reader saw a row. Judge by reading; no script and no word search chooses a label. In doubt between two labels, take the weaker one.

## Sheet 1: one sentence at a time (`texts.jsonl`, mixed)

As in December's first count (`../first-mystery-380/sheet.md`), so the numbers compare.

| `label` | The text |
|---|---|
| `SIGN` | only a sign: something heard, smelt, felt, half seen, or a trace (tracks, a stain, a dropped object), and it does not say who or what makes it or left it |
| `WHAT` | says plainly who or what is there or does it, and leaves open why, or how it came about |
| `CAUSE` | says who or what it is **and** why they do it, or what brought it about |

An object that itself hums, leaks or shakes for no stated reason is a `SIGN`. One JSON line each: `{"id":"t001","label":"SIGN"}`.

## Sheet 2: does the plan know the cause? (`plans.jsonl`)

Each line is a game master's plan: a `secret`, the `event` it leads to, who and what the event needs, and the rest. For the `secret`: do the words of the plan say what is behind it?

| Field | Meaning |
|---|---|
| `event` | `NO`, `WHO` (the event alone says who or what is behind the secret), `WHY` (and why, too) |
| `plan` | the same, with all the plan's words: the event, its needs, the opponent, the cast, the story. Only what they say of **this** secret, not what one could make up to join them |
| `from` | up to 20 words of the plan that say it, or "" |

`{"id":"n001","event":"NO","plan":"WHO","from":"..."}`

## Sheet 3: the mysteries of the first ten pages (`stories/p??.md`, then `plans/p??.md`)

1. Read pages 0 to 10. Write down up to four mysteries that these pages open and that a curious player would want the answer to: who or what is behind this, and why. In your own words, the first one opened first. **Do not open the plan yet.**
2. Read the rest of the pages. For each mystery: `told`, the first page that tells plainly who or what is behind it (a guess by a character is not telling), and `why`, the first page that tells why; else null.
3. Only now open the plan. For each mystery: `notes` is `CAUSE`, `WHAT`, `SIGN` (the notes hold it only as a sign or a pointer) or `NONE` (the notes do not speak of it). Judge the notebook's secrets with their events, and the rest of the plan, together. `secret` is the same by the notebook's secrets alone, without "-> event" and without the rest.
4. `against`: true if a page tells an answer that cannot be true together with the notes.

One JSON line for each mystery: `{"story":"p01","m":1,"mystery":"up to 15 words","opened":0,"told":null,"why":null,"notes":"SIGN","secret":"SIGN","against":false}`.
