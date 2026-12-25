# A secret role cleaned out once, when it is written (#505)

25 December 2026. Built as designed the same day; the last section has the result.

## The fault

The Resolver reads each cast member's secret role, and sometimes writes it as how the person looks. The log keeps that text as it was written, and every reader
must clean it (#489, #504). Some readers do not: the DM screen without spoilers, a portrait drawn again after a rewrite, the next book of a companion who joined
before #504. The next reader somebody adds will be another.

## The change

Clean the look in the two places where it becomes an event, `Decide.newNpc` and `decideUpdateDescription`, with today's `StoryArc.withoutRole` and `publicLook`:

1. **Somebody made:** their description without the clause that says the role; their picture's look when nothing else is left.
2. **A rewritten look:** the same. When nothing is left there is no event, and no refusal, so no repair call.
3. **The DM's side keeps the role.** The Resolver reads the Concept on the same line as the look. When a look is cleaned and the Concept does not hold the role, the
   role becomes the Concept.
4. **A role of one or two words is no secret text** and is never cut. "Guard" would take "the guard's spear is levelled at the party" with it.

No prompt wording changes. Both cassettes must replay as they are.

## What the count says

`spikes/role-once-505/count.fsx`, no model: 2,339 saved stories since 15 December, 34,191 turn pages. 57 different texts say a role.

| | Texts |
|---|---|
| Cleaned by the readers today, and at writing | 50 |
| Cleaned by the readers only | **0** |
| At writing only | 7: five are the picture's look itself, so nothing changes; two are one-word roles (rule 4) |
| Cleaned at writing, with no role in the Concept (rule 3) | 4, the two one-word roles among them |

## What can be deleted

- **All three later cleanings:** `publicLooks`, `publicLookOf` with `publicEvents`, and `withoutRole` over a page's events, with their calls in `StoryView`, `Bestiary`,
  `Questions` and `Slice`; and the cleaning in `Companions.classSheet`.
- **`withoutRoleLooks`** too, inside `seenOn` and `roleless`.
- **What stays:** the hiding of the Concept (`ArcMade`, `broughtIn`, the rest of `roleless`). The Concept holds the role on purpose.

What that loses: a story saved before the change would show such a look again. **None of the 27 stories on this PC that load has one** (160 pages). The saved eval
stories do, and nobody plays them on; an eval that rebuilds an old page would send the Narrator the raw look for those people.

## What it does not mend

- **The DM screen's raw order** still shows the Concept the Resolver wrote. By `dm-screen.md` the orders are shown there on purpose. Ryan may want them behind the
  spoiler toggle.
- **A picture's look that repeats the role:** 4 of 31 people, all plain looks ("a skeletal scavenger"). An empty look would leave the storyteller nothing.
- **The role in a page's summary or beat** is prose (#444).

## Marks for the build

1. The count again, with the new code run over the saved orders: no look that says a role of three words or more, but for those whose picture's look says it too.
2. No refused order and no repair that head does not have.
3. The tests of #489 and #504 pass with the later cleanings gone. They ask what the players see, so they need no change but the ones that build an event by hand.
4. Fewer lines than before in `src`.

## Result

`count.fsx` now decides every saved order about one of the cast again with the new code: 620 different orders since 7 December, 67 of which say the role.

1. **Met.** 57 are cleaned. 10 still say it: 7 whose picture's look is that text, and 3 with a one-word role ("guard", "enforcer", "skeleton").
2. **Met for these orders.** None is refused. On the DM's side no role is lost.
3. **Met.** The tests of #489 and #504 pass with the later cleanings gone. Those that built the event by hand now give the order instead, and the companion sheet's own test went with
   its cleaning. Both cassettes replay as they are.
4. **Met.** `src` is 41 lines shorter.
