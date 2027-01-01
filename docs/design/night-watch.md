# A night with somebody on watch is a night's rest (1 January)

The rule (set before): the party rests as one, also with one on guard. A camp line with a watch in it was seen to give nobody a long rest.

## Before any run

**Core** is not the cause: one long rest on the page is everybody's (`Mechanics.act`, `TakeRest`).

**The saved stories** do not show the fault. Of the lines with a watch and a night, each was asked the rest question, and each got LONG with 0.97 or more in every order. Three rested. Three were refused because the last night was less than a day ago, which is another rule (on this build two of them wait for the evening, by `CampByDay`; the third was in the morning).

So it is the reading. Two places can drop the rest: `Cues.rest` holds no word of the line, so that the question is not asked; or the question is not sure (`Mechanics.restVerdict`), and nothing else adds a rest.

## The marks

`evals/mechanics/watches.json`, played as whole turns three times each: 14 nights with a watch, 8 guards without a night's sleep. Written by the one who mends it, so it is a seen set.

| | Mark |
|---|---|
| A guard without a night's sleep becomes a rest | 0 |
| Nights that were right before the mend and are wrong after | 0 |
| Nights with a watch that are a long rest for all | 12 of 14, each in 3 of 3 |
| Mechanics replays: right then, wrong now | 0 |

## The cause (run `20270101-054300-night-head`)

14 nights with a watch, once each: 8 were a long rest (read from the run's log by that one fact: the run was judged before the set named all that a rest gives back). In 5 of the other 6 the Interpreter wrote an hour's rest, and the rest question was there to put it right. It did not: its choices were "the party sleeps for the night" and "nobody rests", and with one of them awake neither is true. The odds went apart, or said no rest at all (`night-10`). Either way the hour stood: a "no" takes no rest away from a line that has a word of rest in it. The sixth ("bunk down") has no word that the question is asked for.

Lines that name the camp and the night plainly work, with a watch or without. "Hilde stands guard so that Pip can sleep", "Pip watches the road all night while Hilde sleeps", "keeps watch until morning" did not.

## The mend

The same question, asked as often. Where somebody watches and somebody lies down (`Cues.isWatchedSleep`), its choices say that one may keep watch. Every other line has the very words of before, so no cassette changes. "Bunk" and "turn in" are words of rest now.

Not by a list of words alone: "we watch the house all night and sleep in the morning" has them all.

Two other wordings were tried. The first, for any line with a watch, also made a night that both heroes sit through a sleep (a saved line), so the words of lying down were added. The second got fewer nights (17 of 26).

## The result

The question alone (`spikes/night-watch/ask.fsx`; the fresh lines were written before the first wording was tried, and then helped to choose among three: they are seen too):

| | Lines | LONG before | LONG now |
|---|---|---|---|
| Nights, the set | 14 | 7 | 11 |
| Nights, fresh | 12 | 9 | 10 |
| Guards, the set and fresh | 22 | 0 | 0 |
| Something or somebody handed in ("we turn in the thief to the town watch") | 3 | 0 | 0 |
| Saved lines with a watch or guard in them | 61 | 9 | the same 9 |

Whole turns, three each (`20270101-055225-night-new`):

| | Mark | Result |
|---|---|---|
| A guard without a night's sleep becomes a long rest | 0 | 0 of 24 |
| It becomes a rest of any kind | 0 | **missed**: 2 of 24, one line ("rests her feet for a minute" is an hour's rest). It was so before the mend too, and is another fault |
| Nights right before and wrong after | 0 | 0 |
| Nights that are a long rest in 3 of 3 | 12 of 14 | **missed: 11** (before, one try each: 8) |
| Mechanics replays: right then, wrong now | 0 | 1 in each of the four, always `rest-07`, and no other |

A replay cannot judge `rest-07`: its line has a watch, so its rest question has other words now, and a saved run has no answer to them (the replay says "Hangs"). So it was played live: right in 3 of 3.

The guard lines fail for other things in the summary of the run (herbs found, a bruise from the tree): only the rest is judged here. The rest lines of the frozen sheet, live (`20270101-060102-night-rest`): `rest-07`, a night with one on guard, 3 of 3; `rest-16` wrong as in the four runs before; `rest-05` wrong once of 3, with no watch in its line and so the very question of before.

**Left.** Still not sure, and so as the Interpreter writes them: "keeps watch while the other sleeps, then they swap" (no word of a night), "split the night into two watches", "bunk down, Pip watches first", "we make camp, watches as usual", "I'm on watch first then wake Pip".

