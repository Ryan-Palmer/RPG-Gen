# "We are already there" (#589)

31 December. No model call.

On one page in seven the page has the party somewhere and the log has them where they were. No sign in code is sure of that (`log-behind-2.md`), so the player says it.

## 1. What the player does

- **By a line to the DM:** "GM, we are already at the mill". `/ask we are already at the mill` is the same.
- **On the map:** "We are already there" under a place's button, for a place a few steps away that they may set out for.

The DM answers in a sentence on the card. The party is there from then on. There is no page, no time goes by and no die is rolled.

## 2. When it may be so (`AlreadyThere.may`)

| Asked | Answer |
|---|---|
| near by, over ways that ask for nothing, with nobody on them | "You are at the Old Mill, then. The map has it so now, and no time has passed." |
| a fight is on, or the tale is over | not now |
| somebody holds them, a hero is dying, or a danger must be answered | not now, and why, in words the players know |
| a foe or an event waits there or on the way; the way is hard, shut or hidden; it is a journey; it lies behind a place where they have not been | "The story has you at Cliff Foot still. You have yet to go to the Old Mill: by the map, or in your own words." |
| they are there | "You are at the Old Mill. The map has it so too." |

- **The last refusal is one sentence for all its causes**, so it tells nothing of what waits. The map shows the button by nearness alone, for the same reason: a button that is missing would tell it.
- **A foe left at the old place does not hold them.** The page has often gone from there. A danger that the page has told, and that must be answered, does: else these words would be a way out of it.
- The path and what stops on it are the typed walk's own rules (`PartyMove.walkStop`), and a foe or an event at the end counts too.

## 3. Which words (`AlreadyThere.read`)

By code. "We" or "the party", is or has come, a place, and nothing else: a question, "almost", "not", "they" or an act beside it is read as before. The place is one that the players know, by its whole name or its last words ("the landing"); not by any word of it, since "we are in the dark" is no Dark Hollow. When more than one fits, the DM asks which. Two places with the very same name can only be told apart on the map, and the DM says so.

A line that names no known place goes to the model, as every line to the DM did before.

## 4. How it is kept

It is an aside (`Turn.Aside`) on the latest page, with the player's words, the DM's answer and a `PartyMoved`. So it is in the log, the Journal and the DM screen, goes when its page is torn out, and stays in a story told another way from there. An answer that changes nothing is not stored.

A move could only be in a page's own events before. What asks where they have been, which ways they used and when they came now reads the asides too (`Evolve.pageEvents`). What asks what a page *told* still reads the page alone: chapters, music and rides do not start from a press.

## 5. The two words

`log-behind-2.md` section 5. "We go to the sheds **and wait** politely until ..." is a walk: all who go wait there. "And Fenn waits", "and wait here" still hold it. "Out through the **gates** to the Strips" is a walk like "down the steps to". On 340 saved lines since 24 December with "wait" or "gate" in them, code walks 15, each to the place that the words name (`spikes/log-behind/two-words.fsx`). The two lines themselves walk now: S18 pages 4 and 39 (`starts.fsx`).

## 6. How often it helps

The 102 pages behind of `log-behind-2.md`, with the place that the reader named (`spikes/log-behind/pressed.fsx`, no model):

| The player's word | Pages |
|---|---|
| sets the place | 55 |
| "you have yet to go there": a foe or an event waits, the way is hard or shut, or it is not near | 32 |
| a danger, somebody near death, or nobody who can walk | 8 |
| a fight is on | 7 |

On 21 of the 32 the map shows the button all the same, as section 2 has it. There the player must still go: "We go to the mill" begins the next page there, or plays what waits.

## 7. Not known

- Whether a player sees that the map is wrong. The map shows where they are; the page does not say it.
- Nobody has played with it on the model.
