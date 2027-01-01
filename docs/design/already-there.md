# "We are already there" (#589)

31 December. No model call.

On one page in seven the page has the party somewhere and the log has them where they were. No sign in code is sure of that (`log-behind-2.md`), so the player says it.

## 1. What the player does

- **By a line to the DM:** "GM, we are already at the mill". `/ask we are already at the mill` is the same.
- **On the map:** "We are already there" under a place's button, for a place a few steps away that they may set out for.

The DM answers in a sentence on the card. The party is there from then on. There is no page, no time goes by and no die is rolled.

## 2. When it may be so (`AlreadyThere.may`)

Changed on 1 January (section 8): the player has read the page and is believed.

| Asked | Answer |
|---|---|
| any place that they know, by any open way: a long walk, a hard way, a foe or an event there do not count | "You are at the Old Mill, then. The map has it so now, and no time has passed." |
| a fight is on, or the tale is over | not now |
| somebody holds them, a hero is dying, or a danger must be answered | not now, and why, in words the players know |
| the way is shut or hidden | "The story has you at Cliff Foot still, and no way that you know of leads from there to the Old Mill and is open." |
| more than a day's march | "..., and the Old Mill is more than a day's march away. You have yet to go there: by the map, or in your own words." |
| they are there | "You are at the Old Mill. The map has it so too." |

- What waits at the place is met there, on the next page.
- **A foe left at the old place does not hold them.** A danger that the page has told, and that must be answered, does: else these words would be a way out of it.

**Who comes along** (`moves`): the party and those who always go with them; and whom the words name as with them ("with Old Tam"). Whom the plot step took from that very place to the log's, since the party last moved, is there again: the page had the party with them. Taken from a third place, they stay: on evening 8 the page had met them where the log has the party.

## 3. Which words (`AlreadyThere.read`, `put`, `begins`)

By code. "We" or "the party", is or has come, and a place that the players know, by its whole name or its last words ("the landing"); not by any word of it, since "we are in the dark" is no Dark Hollow. A question, "almost", "not", "if", "they", somebody's speech, or another place by a like name ("the cave mouth") is read as before. When more than one fits, the DM asks which. Two places with the very same name can only be told apart on the map, and the DM says so.

| The line | What happens |
|---|---|
| to the DM, or plain "We are already at the mill, at the gate." | the DM's answer, no page; no "GM" is needed with "already" |
| "We are already at the mill, with Tam. Mira kneels ..." | the page begins at the mill: the move is its first event, with no roll and no time, and the rest is played there |
| the same, and something of section 2 stops it | the DM says what; no page is written, and the words stay to be sent again |

**"Where are we?"** is answered by code (`whereText`): the log's place, and, when the last page names another one where they may be, "If the page has you at the Old Mill, say "We are already at the Old Mill"."

## 4. How it is kept

It is an aside (`Turn.Aside`) on the latest page, with the player's words, the DM's answer and a `PartyMoved`; where the line goes on, the move is in the new page's own events instead. So it is in the log, the Journal and the DM screen, goes when its page is torn out, and stays in a story told another way from there. An answer that changes nothing is not stored.

A move could only be in a page's own events before. What asks where they have been, which ways they used and when they came now reads the asides too (`Evolve.pageEvents`). What asks what a page *told* still reads the page alone: chapters, music and rides do not start from a press.

## 5. The two words

`log-behind-2.md` section 5. "We go to the sheds **and wait** politely until ..." is a walk: all who go wait there. "And Fenn waits", "and wait here" still hold it. "Out through the **gates** to the Strips" is a walk like "down the steps to". On 340 saved lines since 24 December with "wait" or "gate" in them, code walks 15, each to the place that the words name (`spikes/log-behind/two-words.fsx`). The two lines themselves walk now: S18 pages 4 and 39 (`starts.fsx`).

## 6. How often it helps

The 102 pages behind of `log-behind-2.md`, with the place that the reader named (`spikes/log-behind/pressed.fsx`, no model):

| The player's word | First rule | Since 1 January |
|---|---|---|
| sets the place | 55 | 87 |
| refused for what waits, the way, or the distance | 32 | 0 |
| a danger to answer (4), somebody near death (3), nobody who can walk (1) | 8 | 8 |
| a fight is on | 7 | 7 |

The map shows its button by nearness alone, so on 14 of the 87 only the words do it.

## 7. Not known

- Whether a player sees that the map is wrong. The map shows where they are; the page does not say it.
- Nobody has played with it on the model.

## 8. Evening 9: it failed twice (1 January)

On pages 15 and 66 the player typed "We are already at ..." and the log stayed. Two causes, on both:

1. **It was not heard.** The line went on ("..., at the mouth, with Old Tam. Mira feels the sand.") and had no "GM" in it, so it was played as any other. The sentence that the DM's own answer tells the player to say was heard only after "GM".
2. **It would have been refused.** The place was half an hour or more away, and on page 66 behind a hard climb.

Since then, on the saved pages with no model (`spikes/log-behind/said.fsx`): of 85,335 saved lines the app takes two as said so, these two, and both set the place, with the person named or taken along. "Where are we?" names another place after 110 of 333 pages of the evenings, among them pages 13, 39 and 76 of evening 9 and 13 to 15 of evening 8, and each time the sentence that it gives sets that place (`where.fsx`).

Limits:

- Two places that fit, with an act in the same sentence: the line is played from the old place, and nobody asks which.
- The fake engine answers the plain sentence, but plays a line with an act without the move.

Not known: how the page reads that begins there. No model has played one.
