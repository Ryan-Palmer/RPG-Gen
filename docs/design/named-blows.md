# A blow at a bystander whose name the player never wrote (#539)

27 December. A count without a model, then one question on 25 lines. Nothing is built.

**In short: do not build the name rule.** In 4,829 saved stories no blow that today's rules let through hits a bystander because the Interpreter wrote a name in. The rule "a name counts only when the player's own words hold it, or a word of the look" would stop none of the wrong blows we know, and would refuse 5 of 37 honest lines.
The larger fault in the count is another one: a hero who strikes nobody in the player's words still struck. That is #509's, live since today, and it cures 13 of the 15 lines, at the price of one honest line ("We keep fighting").

## The count in the saved stories

`spikes/named-blows-539/count.fsx`: every blow by the party, outside a fight, at somebody not hostile, that the game let through: 126 blows on 53 different lines. (An enemy needs no name, so those blows are not in question; #526 read them. In a fight there are none.) Two blind readers (#526's brief) read all 53 and agree on whom each line means, on every one.

| What the player's line says | Lines | Blows | The line has the name | Only a word of the look | Neither |
|---|---|---|---|---|---|
| A blow at the one struck | 35 | 106 | 28 | 2 | 5 |
| **A blow at somebody else here** | **1** | **1** | 1 | 0 | 0 |
| The words fit two entries here | 2 | 2 | 2 | 0 | 0 |
| No blow by this hero | 15 | 17 | 12 | 0 | 3 |

- **The one wrong blow** is the Silent Guard, already mended by #526. Today's rules refuse it (`today.fsx`).
- **The two that fit two entries** are one goblin that the state holds twice ("Scavenger" and "The Scavenger"). They are honest blows.
- **"Neither"** is mostly plain speech: "We each strike at the nearest foe", "We keep fighting", "Pip keeps shooting".

## What a rule on the player's own words would do

"Hard set" is #478's tuning set, last run: 11 right blows and 9 wrong ones let through by today's rules (`hard.fsx`).

| A blow at somebody not hostile lands only when | Saved: honest lines lost, of 37 | Saved: wrong blows stopped, of those that land today | Hard: right blows lost, of 11 | Hard: wrong blows stopped, of 9 |
|---|---|---|---|---|
| The line has their name | 7 | 0 of 0 | 9 | 5 |
| **The line has their name or a word of their look** (the rule asked about) | **5** | 0 of 0 | 2 | **0** |
| The line's words about them do not all fit somebody else here too | 2 | 0 of 0 | 0 | 4 |

- **Why the rule asked about stops nothing:** the wrong blows do hold a word. "The live heron", with the Stone Heron there, has the name. "The one with the bag net" has the look, of both.
- **The real animal cannot be told by words.** All 4 lines with a real heron, magpie, crab or mule pass every rule here but one as strict as "the name written with its capital", and that one keeps none of the 11 right blows.
- **The third rule is the best of them, and needs no list of words.** It stops 4 of the 5 blows at one of two alike and loses nothing in the hard set, nor in its other saved run (14 right blows). In the saved stories it would only refuse the goblin that is there twice.

## Advice

1. **Build no name rule now.** #539 waits for play, as #478 did. If Ryan strikes one of two alike, the third rule is ready, and the refusal should ask which one is meant.
2. **The friends struck are #509's lines, not a matter of names.** On 4 of the 15 lines with no blow, the hero runs to help or defend the very person they then strike. No name rule touches those 4: the line has the name each time.

What #509's question, in the words that are live, already answered on these lines (its saved runs, `strikes.cjs`; the line about Silas from `answers-and-attacks.md`):

| The player's line means | Asked before | The attack is taken away | Not asked yet |
|---|---|---|---|
| No blow | 6 of 15 | 5 | 9 (asked below), two of them with somebody being helped |
| A blow at somebody there | 21 of 37 | 4 | 16 (asked below) |

- **The one it missed:** "raises her mace to block the approaching Sallow Crew".
- **The 4 honest ones it takes** say "draws his weapon to intercept", "draws her weapon to strike at the creature's flank" and "raises her hammer to meet". My readers call them blows. Ryan's ruling in #509 calls that form getting ready, so by the ruling they are no loss.

### The 25 lines not asked yet, asked once (27 December): S3 failed

The strike question alone, as play asks it, on v2 at eb7b4d514 (`ask.fsx`; 7 seconds of the model). The marks below stood in this page before the run.

| | What | Mark | Result |
|---|---|---|---|
| S1 | The 2 lines on which the one struck is being helped: the attack is taken away | 2 of 2 | 2, pass |
| S2 | The other 7 lines with no blow: taken away | at least 5 | 6, pass |
| S3 | The 16 honest lines: taken away, but for "draws" or "raises" to strike | 0 | **1, failed** |

- **The honest blow it took: "We keep fighting."** The line names no blow, and the question sees only the line, not the page before. The hero then strikes nobody, and the player must say it again. "Pip keeps shooting", asked before, stays.
- Two more were taken, "raises her mace to intercept" and "draws her weapon to intercept", the form that the mark leaves out.
- **All 52 lines together** (these, and those asked before): of the 15 with no blow it takes 13, all 4 with somebody being helped among them. Of the 37 honest ones it takes 7: 6 of the "draws" or "raises" form, and this one.
- **So the friends struck are cured on every line we have, at the price of one honest line.** The question is live. No word of it was changed for this, and it was not asked a second time.

**Marks for the third rule, if it is ever built:** the saved honest lines lost: 0 of 37 (so the goblin that is there twice must first count as one); new lines with two alike, played: no blow at either, 0 of 12; new described blows at one person, played: none refused by the rule, 0 of 24.

## What this cannot say

- **Bots wrote all 53 lines,** and they write names. Our 30 stories by hand have no such blow. The hard set shows that a person who describes can be served wrongly; how often, nobody can say yet.
- **Only 13 of the 35 honest lines had anybody else there** who could be struck by mistake. So "none" rests on few chances.
- **Many of these runs are older than today's rules.** The table says what was struck then. Of the 53, the name rules of today refuse two: the Guard, and one line with no blow.
- **20 of the 53 blows are older than the saved plan** (21 December); for them the act that was played stands in for the Interpreter's.
- The two readers are the same model with the same brief.
- The two unspent sets of #478 were not opened.
