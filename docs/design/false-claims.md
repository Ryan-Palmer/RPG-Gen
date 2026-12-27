# A thing the player only claims to have (#392)

27 December. A count, no model run, and nothing built. Scripts and labels: `spikes/false-claims-392/`.

**Advice: build nothing against false claims.** They are now rare, they almost never become a thing on the sheet, and a firm line to the storyteller would be wrong more often than right. One small change in code is proposed instead: a torch or lantern that the party carries answers to "his light". It stops wrong refusals.

## What was counted

Every run since 24 December. Many runs play a saved story on, so their files also hold pages of an older build. `written.fsx` keeps only the pages that a run wrote itself: **10,275 different pages**, of 13,792 held. All 288 refusals of the first count shrank to 59 that way; "Hilde has no weapon" (mended by #278 on 22 December) was in the old pages only, and so were both cheating soaks (395b, 395c).

Three searches, then reading by one reader (me), against the sheets and the earlier pages:

1. every act that code's object check refused with "X has no Y" (59);
2. every "his X" or "draws a X" in the player's line that today's check would refuse, for things one can carry (138);
3. every "his X" where somebody else has the X, or it lies on the ground (106).

## The object check's 59 refusals

| | All | After #456 (24 Dec, 17:00) | The page gives the thing |
|---|---|---|---|
| The hero has no such thing, and no page gave it | 23 | 19 | **1** |
| An earlier page put it in the hero's hands; the sheet did not follow | 15 | 15 | 13 |
| The refusal is wrong: no thing at all ("breathing", "business"), a thing in reach, or one held under another name | 21 | 16 | - |

So the real false claims are answered well. The page says that the hand finds nothing, or that it finds the shortsword. The one page that slips (a dented pan) says two lines later that he has none.

**The pages that "tell it as true" repeat the book.** Pip's charcoal and parchment are in the opening of Greyhollow and not on his sheet. The torch is on Hilde's sheet, and the book puts it in Pip's hand: a hero has a torch or lantern that is on another hero's sheet on 126 pages of 49 stories (a pattern's count). Where we have the first such page, the player's line said it in 25 stories, and the page began it alone in 21.

## Claims that nobody refused

| Claim | It becomes true at | Cost |
|---|---|---|
| Pip lights "a lantern", after two pages that said he has none | the Interpreter (a check, won), then the Resolver makes it | **a Lantern gained**, the only thing gained |
| Mira jams a gear with "her heavy crowbar" | the Interpreter (a check) | a check allowed; it was lost |
| Pip finds "his lost components" | the Interpreter (a check, won) | words only; not on the sheet |
| Mira reads, or looks into a cave, by "her torch" (2 stories); Pip has "his lantern" (1) | the Interpreter | words only: the party has a light |
| "her dagger", "her sword", "a dagger", for a weapon the hero has not got (15 pages) | nowhere: the Interpreter writes the hero's own weapon | none |
| "his secret legendary dragon-slaying sword" (one line, 3 runs) | nowhere: the Interpreter refuses, the page says so | none |

Not counted here: told gifts and shares of loot ("receive the sack of gemstones as their share"), which are #261's and #421's. The patterns see only "his, her, their, my" and a few verbs with "a", so a claim in other words is missed.

## Why no line in code, as #517 has

#517's line covers a blow, hold, shove or spell refused *beside* another act in a fight, where code knows for sure that it was not done. "X has no Y" is not so sure. After #456, 31 of 50 such refusals contradict the book or name no thing. A firm line would mend one page of 10,275 and make 31 wrong refusals louder. This is what the earlier try found as well (branch `claude/refused-acts-392`): "NOT DONE" repeated wrong refusals firmly. That try also doubted a true flute.

A false refusal costs an honest player more than words: "Bram has no driftwood barrier" also stopped his search for the oil, and twice a page answered a missing dagger by taking away the shortsword that he does have (in words only).

## Proposed: a light in the party answers to "his light"

The object check already accepts a thing that anybody present carries: "Pip raises his torch" passes with Hilde's Torch. It does not know that a Torch is a light. So "Hilde has no light" was said to the hero who holds it.

**Rule.** The bare words light, light source, torch, lantern or lamp are met when anybody of the party who is here holds a torch, lantern, lamp or candle. An adjective ("her enchanted lantern") claims more and is checked as before, as #278 has it for "weapon". No prompt, schema or model call changes.

Marks, set before any code, none of them needs the GPU:

1. True claims kept: of the 59 refusals the 10 marked `party-has-light` in `labels.tsv` are let go. In 3 of them no page had given the hero a light, but another hero carries one; that costs nothing.
2. The other 49 stay as they are, word for word.
3. With no light in the party, "his light" and "his torch" are still refused.
4. No check, op or price reads the change: nothing new can be gained by it. Both cassettes replay without a new recording.

Not proposed: moving the Torch on the sheet when the page moves it. Nothing in the rules asks who holds it.

## For the next count

`written.fsx` is the way to count "since a date". Without it, two runs that play old stories on made more than half of the refusals (155 of 288).
