# Events in the night and on waking (#338)

23 December 2026. Slice 3 of `player-paced.md`; it settles what that file's "The second trigger: a long rest" left open.
Ryan has said yes to the whole design. This note is about the details.

> "in BG 3 sometimes long resting at camp would trigger key events" ... "Normally it wouldn't be in camp when you arrive,
> but appear when you sleep or when you wake."

## 1. In short

- Each act has one or two **night events**, written when the act is. Each names what the party must have done first.
- When the party has done that, code marks the event **ready**. It then waits for a long rest, however many pages later.
- A long rest tells at most one. The night after an event is always quiet. With nothing ready, a rest is only a rest.
- A rest is never worse for resting: full recovery first, nothing taken, no attack, and no clock moves for it.
- Nothing the story needs hangs on a rest. An act that ends takes its untold night events with it.

## 2. Which events may come

| Kind | What it is | What code does |
|---|---|---|
| **Somebody comes** | a visitor: a person the party has met, or a stranger the act wrote | puts them at the party's place |
| **A companion speaks** | the same kind, when the person has joined the party (#224): a confession, a doubt, a request | nothing: they are there |
| **A dream** | one dream, plainly a dream. It shows; it tells no fact as certain | nothing: nothing in it is real |
| **A sign** | something seen or heard at the camp, or news of what the party did | nothing |

Left out on purpose:

- **No theft from the party.** It would punish the player for resting. Somebody else's loss may be news.
- **No attack.** A visitor is never Hostile when they come. Foes at camp need an outcome that went against the party
  (`player-paced.md`), and events have no outcomes yet. What the player does to a visitor is up to them.
- **Nobody leaves by an event.** A companion may say that they want to go. The player answers, and #224's own question
  then reads whether they left. No event speaks or decides for a hero.

## 3. Who writes them, and when

The arc writer, in one call after the act's detail. It gives each event a kind, the person (from the act's cast), what
the party must have done first, the moment, and what happens in one or two sentences. All but the last are closed lists
built by code. Code refuses an event about a dead or Hostile person, or a dream or sign with a person. A failed call
means an act with no night events, and nothing else.

Its text is in no other prompt until the night it is told (as slice 1).

## 4. What makes one ready

A closed choice, checked by code from the log after each page, never by a model:

| The party has ... | True when |
|---|---|
| met a cast person | they stood where the party was on a page whose words name them |
| been to a cast place | the party has stood there |
| been joined by a cast person | they are in the party |

It is never a count of pages or days. When slice 1's events are in, "seen this event happen" is a fourth choice. It is
the best one, because the night then answers something the party did.

**It is due at a rest** when it belongs to the act in play, is ready since an earlier page, and:

- the last long rest told none;
- there is no fight, no danger on its way, no other event waiting to be told on this page, and no side job being served;
- its person is alive, not Hostile, and not in the party (unless joining is what made it ready).

The one ready longest comes first. Otherwise it keeps waiting.

## 5. How the night's page is told

Making camp shows nothing. The event is told on the rest's own page, as `player-paced.md` says: the party's other acts
come first, then sleep, then the event. The page stops there, and the next page is the player's.

| | In the night | On waking |
|---|---|---|
| The clock when the page ends | a dark hour within the rest | the end of the rest |
| Afterwards | the player answers; they may go back to sleep | the player answers; the day goes on |

**The clock is honest, so nothing else needs to know.** The older text had the clock at morning while the page read as
night, and needed a special "it is night" for prompts and pictures. Instead, the clock stops in the night and the rest's
end is written ahead of it (`LongRestEnded` with the morning's time). The prompts and the picture read the clock as
always. If no hour of the rest is dark (20:00 to 05:00), a night event keeps waiting for another rest.

## 6. A broken rest

By the SRD a long rest is broken by a fight, damage, casting a spell or an hour's effort. Talk, a dream and a sign are
none of these, so **the party has its whole recovery before the event is told**, and keeps it whatever follows.

- **Going back to sleep** is allowed until the morning that was written ahead. The clock goes to that morning. If they
  fought or cast spells in between, they recover again, as the SRD gives a rest that is taken up again and finished.
  Exhaustion falls once a night, not twice. (The SRD adds an hour for each break. Left out: it only costs.)
- **Staying up** costs nothing.
- The next long rest is 16 hours after that morning, as after any other.

## 7. Resting is never punished

- **A long rest no longer moves the clocks.** Today it moves every running clock outside a safe place, so sleeping helps
  the villain. That goes in this slice, not in slice 4.
- A quiet night changes the party's recovery and the time, and nothing else (test).
- A party that seldom rests misses only things it did not need. Nothing says so.
- A party that rests often gets no more events than there are, and never two nights running.

## 8. Marks, set before any run

Tests, no GPU: a quiet night; one a rest and never two running; not due in a fight, a danger or a side job; the clock is
dark for a night event; back to sleep; an old log opens; no text of an untold event in any request.

| Live mark | Bar |
|---|---|
| A. Drafts, 10 acts: the two readers call the event usable (follows from its condition, visible, the party can answer it or let it be, not a must) | 8 of 10 acts have one or more; no attack or theft in any |
| B. Told on the rest's own page, in its moment (12 rests, 6 of each; both readers) | 10; stop below 8 |
| C. The page decides nothing for the party, and ends at the moment | 10 |
| D. The party's own action on that page is still played | 11 |
| E. A night event's page reads as night, a waking one as morning | 11 |
| F. Making camp hints at nothing before the sleep | 11 |
| G. The next page takes up the party's answer, and the event is not told again as new | 10 |
| H. Failed turns, broken rules, an untold event named on a page | 0 |

The 12 rests come from saved stories by a fixed seed, with night events from part A's drafts where they fit and a
matching control on head (the same rest, no event) for D and F.

**GPU: about 12 minutes**, eval mode. Drafting 10 acts, about 2; 12 rests of two pages, about 5; 12 control pages, about
2.5; recording a cassette again if its requests change, about 2.5.
