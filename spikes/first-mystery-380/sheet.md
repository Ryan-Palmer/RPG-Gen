# Reading sheets: the first mystery (#380)

Written before any sample was read by a reader. Judge by reading; no script and no word search chooses a label. In doubt between two labels, take the weaker one (SIGN before WHAT, WHAT before CAUSE).

## Sheet 1: one sentence at a time (`texts.jsonl`, 450 lines, mixed)

Each line is one sentence or two from a game master's secret plan. You do not know what part of the plan it is.

| `label` | The text |
|---|---|
| `SIGN` | only a sign: something heard, smelt, felt, half seen, or a trace (tracks, a stain, a dropped object), and it does not say who or what makes it or left it |
| `WHAT` | says plainly who or what is there or does it, and leaves open why, or how it came about |
| `CAUSE` | says who or what it is **and** why they do it, or what brought it about |

An object that itself hums, leaks or shakes for no stated reason is a `SIGN`. Also give `sense`: `sound`, `smell`, `sight`, `trace`, `touch` or `none`, for what the sentence mainly offers.

Write one JSON line each, same order: `{"id":"s001","label":"SIGN","sense":"sound"}`.

## Sheet 2: does the story ever say? (`stories/*.md`, 48 stories)

Each file opens with the first mystery of the story as the plan has it, then the pages as the player read them. Read all the pages.

| Field | Meaning |
|---|---|
| `shown` | the first page where the mystery, or a sign of it, reaches the reader; null if none does |
| `what` | the first page that tells plainly who or what is behind it; null if none does |
| `why` | the first page that tells why, or what brought it about; null if none does |
| `still` | true if it is still open on the last page and the last three pages touch it again |

A guess by a character is not telling. Write one JSON line for each story: `{"id":"p01","shown":1,"what":null,"why":null,"still":true,"note":"up to 12 words"}`.
