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

**Who comes along** (`moves`): the party and those who always go with them; and whom the words name as with them ("with Old Tam"). Whom the plot step took to the log's place since the party last moved goes back to where they were: the page had the party with them.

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

Counted under the first rule, which refused foes, events, hard ways and long walks. The 102 pages behind of `log-behind-2.md`, with the place that the reader named (`spikes/log-behind/pressed.fsx`, no model):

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

## 8. Evening 9: it failed twice (1 January)

On pages 15 and 66 the player typed "We are already at ..." and the log stayed. Two causes, on both:

1. **It was not heard.** The line went on ("..., at the gate, with Kim. Ann kneels ...") and had no "GM" in it, so it was played as any other. The sentence that the DM's own answer tells the player to say was heard only after "GM".
2. **It would have been refused.** The place was half an hour or more away, and on page 66 behind a hard climb.

Since then, on the saved pages with no model (`spikes/log-behind/said.fsx`): of 85,335 saved lines the app takes two as said so, these two, and both set the place, with the person named or taken along. After pages 13, 39 and 76 of evening 9 and 13 to 15 of evening 8, "Where are we?" names the page's place, and the sentence that it gives sets it.

Not known: how the page reads that begins there. No model has played one.
