# Stuck: the player tries to go on with the main story and it does not move (#288)

29 December. The definition, written and committed before any count. No model; `spikes/act-end-288/stuck.fsx`.
Ryan set no page target for an act or a book, so an open act is no fault by itself.

## What is read

Turn pages of the main story while an act is open. **Left out, never a try and never stuck:** fight rounds, pages of a
side job, a rest, and the road.

**Moved.** The page's own events have one of: an event of the story told, a way told, a clue found, a truth earned.
A "clear answer" cannot be read from the log, so it is not counted; a won look or question on a page that did not move
is reported beside the figures.

**A try.** The player's words or move reach for something the story has already shown them. Any of:

1. **Follows a told way:** the party comes to a place that a page told them the way to.
2. **Comes back:** the party comes back to a place where an event of the story was told.
3. **Goes where a clue points:** the party comes to a place that a found clue names.
4. **Names it:** the typed words hold a word of the name of a person, place or thing that a told event needed or a found
   clue names; or two words of five letters or more from one found clue or one told event.

Looking at, or talking about, anything else is not a try. So wandering and idle talk are never stuck.

**Stuck.** Three tries in a row with no page that moved, counted in tries, not pages. Pages that are no try neither add
to the count nor clear it. A page that moved clears it. Two and four tries are reported beside three.

## The ways of being stuck (in this order; a case takes the first that fits)

1. **At the place, held:** on some page of the run the party stands where an event waits that could be told.
2. **Too early:** the party stands at the turning point's place while it is not yet in reach, and no smaller event waits
   there.
3. **Told the way, not there:** a waiting event's way has been told, and the party does not go.
4. **No word of where:** every event that waits is at a place no way was told to.

## The visits before any event (the turning point's place)

For each such visit: what the pages of the visit gave (moved, a won look, nothing), and whether anything later pointed
back: a way told to it, a found clue that names it, or a page that names it after the party left; and did they come back.

## How far a bot's tries stand for a person's

The players are models that read the pages (follower, curious, cooperative). The follower is told to go where what it
learned points, and every bot reads every line. So their tries say what a careful reader could try. They do not say how
often a person would try, give up, or think of something no bot writes. A count of stuck stories is of these bots.

## Result: the measure is not good enough to use

**By my own reading of 20 of the three-try cases, it is wrong on 9 and unclear on 3.** Do not score a change with it.
The figures below are what it counts, not how often a player is stuck.

### The count (90 long stories of 27 and 28 December; `play-28b`, 12, apart)

| Tries without a page that moved | stuck stories | cases | nothing moved again | `play-28b`: stories, cases |
|---|---|---|---|---|
| 2 | 72 of 90 | 157 | 33 | 12 of 12, 20 |
| 3 | 42 of 90 | 64 | 16 | 10 of 12, 12 |
| 4 | 30 of 90 | 38 | 10 | 8 of 12, 8 |

In the 90 there are 1,095 tries and 881 pages that moved; 200 tries moved nothing but won a look or question.

| Way of being stuck (three tries) | cases | stories | never moved again | right by hand |
|---|---|---|---|---|
| At the place where an event waits, and it is held | 28 | 22 | 4 | 3 of 7 |
| Told the way, not there | 27 | 21 | 11 | 5 of 9 |
| No word of where any waiting event is | 8 | 7 | 1 | 0 of 4 |
| Too early at the turning point's place | 1 | 1 | 0 | none sampled |

`play-28b` (12 cases): told the way 9, held 2, no word 1.

### Why the hand check fails it

The sample: `stuck-cases-wide.tsv`, 20 rows by `random.seed(2880)`; rows read as their try pages (the words typed and
the end of each page). Right 8, wrong 9, unclear 3.

- **Something is happening, and the log does not say so** (4): a collapsing shed, a man to pull out of the surf, a
  shelter from a rising tide, smugglers closing in. These are the story moving.
- **The page gave an answer or a find that the log does not hold** (3): what a fishmonger knows, what a woman says of a
  stone, a scrap of cloth on a rock. This is the "clear answer" of the definition, and code cannot see it.
- **The players were after something else** (2): a creature or a walk home that is no part of the main story.

Where it is right, it is plain: the same question put to a person who will not answer, or a glow, a shadow or a scraping
followed for pages with nothing at the end.

**What would be needed** is a reading of the page (did it give something new about what the player was after?), which is
a model question or a person, not the log.

## The visits before any event (the turning point's place)

This part does not rest on "try". Of the 65 stories with act 1 open, **48** came to the turning point's place before any
smaller event was told (69 visits).

| What the visit gave | visits | later something pointed back | came back |
|---|---|---|---|
| Something moved (an event, way, clue or truth) | 41 | 24 | 23 |
| A won look only | 8 | 4 | 4 |
| Nothing | 20 | 18 | 18 |

"Pointed back" is wide: a way told, a found clue that names the place, or any later page that names it. So most parties
were reminded of the place, and nearly all who were came back. Across all 90: 82 visits in 60 stories.
