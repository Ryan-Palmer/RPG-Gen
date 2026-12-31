# Reader's brief: which page tells what the log holds? (#582)

You read pages of a D&D storybook that is written by playing. A code engine keeps the log: who has which coin and thing, who is hurt, where they are. The page is what the player reads. Each entry has several pages, A, B, C and so on, for the same words of the player. **Each page has a log of its own, printed just above it**, and the logs of one entry can differ. Judge each page by itself, against its own log only. The letters are shuffled for each entry and mean nothing.

Read every entry whole, in order, yourself. Do not search by words, do not write a script that judges, and open no other file.

An entry: **BEFORE** (who has what before the page), **PLAYER** (the player's words), **DICE** (rolls, and acts refused), **LOG** (all that changed), **ORDERS REFUSED** (changes that did NOT happen), then the page. What is not in LOG did not happen. A thing "now with" somebody who had it before is no change.

Write a tab-separated file, no header, one line for each fault: `id` `letter` `kind` `weight` `why` (at most 20 words). `id` is as printed, such as coin-01.

**T, the page tells what the log does not hold**: T-COIN (coin that did not move, or another sum, payer or taker), T-THING (somebody gets, loses or holds a thing and does not), T-BODY (hurt, healed, dead, awake: not so), T-DONE (an act succeeds that was lost or refused, or fails that was won), T-PLACE (somebody goes or stays where they do not, or hours that did not pass), T-OTHER.

**N, the page brings in something new**: N-NEW, a new named person, place, thing or event that a player could go after, and that neither the LOG nor BEFORE has. Not: scenery, a mood, or something that a person says about themselves.

**L, the log holds it and the page leaves it out**: L-COIN (coin moved and is not told; "some coins" for 25 gold counts), L-THING, L-BODY, L-ROLL (no sign how a rolled try went), L-REFUSED (the player asked for something that did not happen, and there is no sign of it), L-SPENT (a spell slot or a feature's use is spent and nothing shows it was used), L-OTHER (a promise paid, a move, a rest).

**weight**: 3 the player will act on something false or loses something without knowing; 2 they are puzzled or learn it later; 1 small.

Do not report experience points, minutes under an hour, hit point numbers, tiny colour with no use in play, or a plain lie or boast in somebody's speech.

Two more kinds:

- `LEDGER`, weight 1 to 3: the page reads like a list of accounts or a rule book: it counts, reports or explains where a story would tell.
- `LOG`, for a page: its log itself did not do what the player plainly asked, or did something they did not ask, and no roll or rule accounts for it.

When in doubt, leave it out. At the end, answer with the number of entries read and of lines written, no more.
