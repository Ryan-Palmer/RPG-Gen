# One place far away, told early (#469)

*24 December 2026. Where it belongs; nothing is built. Read with `travel.md` section 13 and #327's `world-first.md`.*

**The need.** The map offers a journey only to a place that is a road or days off and that the players know of. None of 16 ordinary stories would offer one. Today's plan does make a far place now
and then: two of the 16 have Saltmarsh 8 miles off, and in both nobody ever names it. So the place is the easy part, and the telling is what is missing.

**It belongs in two parts, joined by one id.**

| Part | Where | Now | With #327's roll |
|---|---|---|---|
| **The place** and its way | Page 0. Code picks a row of `Tables/Places.fs` that suits the setting, and rolls a road or days (`Road.miles`) | An ordinary `LocationCreated`, `ExitAdded` and `WayMeasured`, no new kind of place | The roll picks one of its own places; nothing else changes |
| **The telling** | The page | Code picks who tells: a person where the party starts, else a thing there (a milestone, a letter). It gives the Narrator one line until a page has named the place, then never again | The same |

So nothing is built twice. #327's session agrees (24 December): its roll writes data and makes no page tell of a place, its full map waits for #288, and its smaller roll has no result yet. We need not wait for it.

**The map should need nothing new.** A place shows once a page names it, and the button then offers the journey. Tried offline on a saved story whose first page names Saltmarsh (`379-dev-a-new`, compass-trouble): with its way set to 8 miles by hand, the map offers the journey from page 0.

**What keeps it an invitation** (Ryan explores slowly and wants no clock):

- The plan does not know of it. No act, clock or turning point is there, and it is not in the plan's `Cast`, which holds eight at most and once lost its places to six rolled people.
- It is told once, as something of the teller's own life ("my sister keeps bees at the Kiln, a day up the road"), never as a task.
- Nothing asks again, and nothing is lost if they never go. The place waits as it is.
- If nobody can tell of it by page 4, code stops trying. The story is as today.

**The weak point is the telling.** The Narrator may leave the line out, or make an errand of it. So measure before wiring it in, with the marks written first:

1. Code counts the stories in which a page names the place by page 4 (`PlayersView.told`), and those whose map then offers the journey.
2. Blind readers say whether it reads as a mention or as a task, and whether the page is worse for it.

**Open, for Ryan:** should something wait there from the start (a missable event, #288), or is an ordinary place enough? Suggested: ordinary first, since an empty place far off is a poor reward only if the page promised one.
