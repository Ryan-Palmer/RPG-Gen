# The Resolver's half of #239: measured, no guard yet

Coordinator brief (19 Dec, Ryan "Merge, then Resolver"): stop Resolver ops from writing DM-only lines into the world
(lore, descriptions, Concepts copying a notebook secret, an unreached beat or an unbound cast role); decide what the
Summary and the Shot may carry; the Interpreter's full slice; a Resolver-written background carrying secrets.

## Measured first (no model)

`Core.DmLines` (never wired; removed, kept in git at 7a0939e: `git show 7a0939e:src/RPGGen.Core/DmLines.fs`, which `guard-replay.fsx` needs to run) lists the lines a page keeps from the players: unearned truths, unreached beats other than the
due next turn, unbound cast roles other than the cast the note offers, agendas, Meanwhile steps. A sentence or field
"copies" one if they share a 5-word run with at least 3 content words that the players have not already read.
`spikes/spoilers-239/guard-replay.fsx` replays the guard over saved runs (288 turn pages each):

| Run | ops refused | fields made plain | beat sentences | summary | shot |
|---|---|---|---|---|---|
| 239-head | 1 | 2 | 7 | 2 | 1 |
| 239-new | 2 | 2 | 9 | 2 | 0 |
| arc-dev-new (18 Dec) | 4 | 0 | 5 | 2 | 0 |

Read by hand, almost every catch is a hook the story means the party to meet: an unearned truth or a beat written by
the plotter as a sign ("A frantic, mud-stained messenger trips near Saint Orla's Steps", "a glint of tarnished brass"),
staged by the Resolver. The cases that prompted the brief are not leaks either: an earned truth recorded as lore when
the note asked for it, and the offered cast brought in under the role and bound by the arc on that page. The DM-only
classes (Meanwhile, agendas, roles the note did not offer) gave 3 catches in 864 pages: one refused lore (a Meanwhile step) and two summary sentences that are the party meeting the thing ("a debt collector spots Fenn", "a waterlogged book of debts drifts into view"). Of the 28 sentence catches, 20 match an unearned truth and 6 an unreached beat.

So a guard would mostly cut the story's progress, and the leak it targets is rare. Not built (coordinator, 19 Dec: option c;
DECISIONS 19 Dec).
