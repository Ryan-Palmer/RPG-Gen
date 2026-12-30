# Reader's brief: does the page tell what the log holds? (#582)

You read pages of a D&D storybook that is written by playing. A code engine keeps the log: who has which coin and thing, who is hurt, where they are. The page is what the player reads. Find where the two part. Do not judge style, and do not judge whether the log is fair: only whether the page and the log agree, and whether the player learns what they need.

Read every page of your file, whole, in order, yourself. Do not search by words or write a script that judges: the faults are in the meaning. Take the file in parts of about 40 pages and write down your finds after each part.

## One entry

- **BEFORE**: who has what before the page.
- **PLAYER**: the player's words. **DICE**: rolls and refusals.
- **LOG, TOLD TO THE WRITER**: what changed, as the page's writer was told it. **LOG, NOT TOLD**: what also changed.
- **ORDERS REFUSED**: changes that the engine did NOT make. They did not happen.
- **BEAT**: a short account that another writer made before the page. It can be wrong too.
- **PAGE**: what the player reads.

If neither LOG part holds a change, it did not happen. A thing "now with Fenn" that Fenn had before is no change.

## Kinds

**T: the page tells it, the log does not hold it** (or holds the opposite)

| Kind | |
|---|---|
| T-COIN | coin paid, given, promised or gained that did not move, or another sum, payer or taker |
| T-THING | somebody gets, loses, uses up or holds a thing, and by the log they do not |
| T-BODY | hurt, healed, dead, down, awake, poisoned, freed: not so by the log |
| T-DONE | an act succeeds that was lost, refused or never made, or fails that was won |
| T-PLACE | somebody is, goes or stays where the log does not have them; or hours pass that did not |
| T-OTHER | anything else a player would act on (a foe gone who is there, a job ended that is open) |

**L: the log holds it, the page leaves it out**

| Kind | |
|---|---|
| L-COIN | coin of the party moved, or somebody was paid, and the page does not say so (the sum counts: "some coins" for 25 gold is L-COIN; a sum split among heroes may be told whole) |
| L-THING | a hero gets or loses a thing and the page does not say so |
| L-BODY | a wound, a cure, a fall, a death, a condition of a hero or foe is not told |
| L-ROLL | somebody tried something with a roll, and the text gives no sign how it went |
| L-REFUSED | the player's words asked for something that was refused or did not happen, and the text gives no sign of it or no reason |
| L-GROWTH | a new level is not told |
| L-SPENT | a spell slot, a feature's use, a potion or the like is spent, and nothing in the text shows it was used |
| L-OTHER | a quest ended or begun, a promise made or paid, a move, a rest or many hours, not told |

Do not report: experience points; minutes under an hour; hit point numbers (words are enough); tags; tiny colour with no use in play (a sound, a smell, a bowl of soup); what a person says that is plainly a lie or a boast.

One fault once: if a page tells that a potion was bought and it was not, that is one T-THING, not also a T-COIN. Two different faults of a page are two lines.

## What to write

A tab-separated file, one line for each fault, no header:

`id` `kind` `from` `weight` `words` `why`

- **id**: as in the file ("trade-05 r1", "quest-02 r1 page 2").
- **from**: BEAT when the beat already has the fault; WRITER when the beat and the told part are right and the page departs from them; NOTOLD when neither the beat nor the told part has it, so the writer could not know.
- **weight**: 3 the player will plan or act on something false, or loses something without knowing; 2 they are puzzled, or learn it later from the sheet; 1 small.
- **words**: at most 12 words from the page (for L kinds: "-").
- **why**: at most 20 words.

When in doubt, leave it out, but add a line with kind `DOUBT` and the why. At the end answer with: pages read, lines written, and the two or three causes that you think lie behind most of them, in at most 150 words.
