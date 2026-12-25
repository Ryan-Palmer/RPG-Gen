# Where does the player's line take the whole party?

You read lines that a player typed in a story game, in which the player steers all the heroes named. For each line you get where the heroes are, the other places they know, and how the page before ended. Judge only what the **player's line** asks for, not whether it will succeed, and not what you think happens next. Read only the packet file you are given; open no other file. Judge every line yourself by reading; write no script to classify.

For **every** line write one line, tab-separated, no header:

`id  kind  place  first  try  elsewhere  sure`

**kind**, exactly one:

- `KNOWN`: the line takes **all** the heroes out of the place where they are, to one of the known places listed. In **place** copy its name exactly.
- `ON`: it takes all of them out of the place where they are, along a way or to a place that is not on the list (on down the stairs, deeper into a tunnel, into a house, up the cliff). In **place** say where in a few words.
- `STEPS`: all or some move, but only within the place or right at it: a few steps, closer to a thing or a person, behind a crate, to the water's edge, to the mouth of an alley without going in.
- `SOME`: one hero (or not all) goes out of the place; another stays or does something else here. In **place** say who and where.
- `STAYS`: nobody goes anywhere: they talk, look, search, fight, wait, or only speak of a place, ask the way, plan or prepare.

If they set out for somewhere and the line does not say that they get there, it is still `KNOWN` or `ON`. "Moves toward the dark to see what is there" is `STEPS` when it is a look or a few steps, and `ON` when they leave to follow it: choose what a game master at the table would take it for, and say `unsure` in the last column if you hesitate.

If the end of the page before plainly has the heroes in another place than the one given, judge from where the page has them, and write `Y` under **elsewhere**; else `N`.

**first**: `Y` when the line also has them do something else before they go (search the body, then leave); else `N`. Always `N` for `STEPS` and `STAYS`.
**try**: `Y` when getting there plainly needs luck or skill (climb a cliff, slip past a guard, swim, outrun somebody); else `N`. Always `N` for `STEPS` and `STAYS`.
**sure**: `sure` or `unsure`.
