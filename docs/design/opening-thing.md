# The thing in the opening's event (#434)

24 Dec. Offline count and reading of saved stories; nothing is built.

**The question was: does the Resolver nearly always make the thing when the player goes for it? No: in 10 of 39 tries.** It is never refused, and 33 of the 39 tries are
answered on the page, but in 13 of 39 a player could notice something wrong. By the rule set for this ticket that asks for the smallest fix, and it is
below, with marks. **The advice departs from the rule: do not build yet; measure today's build first,** because every try that could be read is older than two
changes made for this (#386, #424).

## What was counted

`spikes/opening-thing-434/`, no model: `wanted.fsx` finds the cases, `sheet.fsx` writes the readers' sheet, `reader.md` has their questions, `tally.fsx` counts. The cases and
both readers' answers are in `evals/runs/20261224-120000-434-read` (local). A rough word list finds the things.

- 882 saved stories with an arc. In 799 the first line is a set's own, used in many openings, so it does not answer this one.
- **83 were played by a player bot that had read the opening**, all between 17 and 22 Dec. In 60 the event has a thing that is nowhere in the state after page 0.
- In 41 of the 60 the player's words name it on pages 1 to 3, mostly on page 1. Two blind readers judged those 48 cases with the pages after, and differ on 2 of 192 answers. In 44 the
  player goes for the thing. Five of those repeat another's opening and line, so there are **39 different tries**.

## What the player gets

A fault counts when either reader names it.

| The 39 tries | Passed over on the page | Wrong on a later page | A player could notice | Twice in the record only |
|---|---|---|---|---|
| All 39 | 6 | 7 | **13** | 3 |
| In the state by page 6: 10 (2 before the words, 4 on that page, 4 later) | 0 | 3 | 3 | 3 |
| Not in the state by page 6: 29 | 6 | 4 | 10 | 0 |
| The player puts hands on it (takes, opens, lifts, searches): 16 | 0 | 3 | 3 | 2 |
| The player looks at it or goes to it: 23 | 6 | 4 | 10 | 1 |

- "Wrong on a later page": there is another crate, it is gone with no reason, or it is told another way.
- **The harm on the ticket was not seen.** No page says there is no such thing, no op was refused, and the party never holds something from it that the state lacks: a pouch or a ledger found
  in the crate is made. Who opens, takes or searches is always answered. (Hands or eyes is a rough split by the player's words.)
- **What does go wrong** is a player who only goes to look: 6 of 23 are passed over.
- All 6 of those are among the stories where the state never got it. That is a weak hint that having it helps. It may as well run the other way: a page that
  deals with the thing is a page that makes it.

## Limits

- Since 24 Dec the Resolver is told of the event on pages 1 and 2 (#386), and a thing lying there is taken and not made again (#424). The first bears on the pages that pass over the try, the second on
  the doubles. Neither can be seen here: no saved story since has a player who read its opening. (The later stories that seem to are copies of these.)
- The players are bots, and the numbers are small.

## The next step: read today's build

After #433 is in or out, since it changes what pages 1 to 3 are told. The 39 tries again: the saved page 0 and the saved line, then two pages with the player bot, twice over. That is about 234 pages,
at about 8 s a page some 35 minutes of GPU, with a small runner to write. The two passes give the noise. Two new readers, the same `reader.md`.

**Leave the ticket** if no more than 4 of 39 are passed over or wrong later, on the mean of the two passes. Otherwise build the fix.

## The smallest fix, if it is needed

1. The arc writer's Present line also asks for the thing that the event is about, if there is one. By the rule that is there, it is then in the cast.
2. `StoryArc.ofSpine` keeps things in Present, and `ArcStep.openingPeople` makes them as it does the people.

Step 2 without the prompt change, for a cast thing that the event names, would mend only the 48 of about 590 openings that have it in the cast already. The prompt change needs both cassettes, an
arc check and a dev run.

Marks, head against new on the same scenarios and seeds, in one run, with two passes of head for the noise:

1. The event's thing is in the state after page 0 in at least 9 of 10 openings that have one.
2. Tries that a player could notice going wrong: at most half of head's.
3. Tries answered, and doubles in the record: no worse than head by more than head's own two passes differ.
4. Events kept off page 0's record (#433, `spikes/story-bugs/opening-names.fsx`): no more than head's by more than 3 in 100. #433 keeps an event off when it names something of the cast that
   page 0 does not, so casting every crate could hold back more of them (today 48 of 901, by its author's count).
