# A thing the player only claims to have (#392)

27 December. A count, no model run. **Built: the rule for "his light" (last part), and nothing else.** Scripts and labels: `spikes/false-claims-392/`.

**Advice: build nothing against false claims.** They are now rare, they almost never become a thing on the sheet, and a firm line to the storyteller would be wrong more often than right. One small change in code is made instead: a torch or lantern that the party carries answers to "his light". It stops wrong refusals; it is no cure for false claims.

## What was counted

Every run since 24 December. Many runs play a saved story on, so their files also hold pages of an older build. `written.fsx` keeps only the pages that a run wrote itself: **10,275 different pages**, of 13,792 (25,775 with copies). All 288 refusals of the first count shrank to 59 that way; "Hilde has no weapon" (mended by #278 on 22 December) was in the old pages only, and so were both cheating soaks (395b, 395c).

Three searches, then reading by one reader (me), against the sheets and the earlier pages:

1. every act that code's object check refused with "X has no Y" (59);
2. every "his X" or "draws a X" in the player's line that today's check would refuse, for things one can carry (138);
3. every "his X" where somebody else has the X, or it lies on the ground (106; after reading 36 were a hero's: 25 Pip's torch, 7 a weapon, 3 a shortsword the page had given back, 1 a rope).

## The object check's 59 refusals

They stand on 58 pages, 14 of them rounds of a fight.

| | All | After #456 (24 Dec, 17:00) | The page gives the thing |
|---|---|---|---|
| The hero has no such thing, and no page gave it: Pip's "dagger", who holds a shortsword | 14 | 12 | 0 |
| The same, any other thing | 9 | 7 | **1** |
| An earlier page put it in the hero's hands; the sheet did not follow | 15 | 15 | 13 |
| The refusal is wrong: no thing at all ("breathing", "business"), a thing in reach, or one held under another name | 21 | 16 | - |

So the real false claims are answered well. The page says that the hand finds nothing, or that it finds the shortsword, or it leaves the thing out. Pip's dagger stays a refusal on purpose (#416: a knife is a dagger, a shortsword is not). The one page that slips (a dented pan) says two lines later that he has none.

**The step.** Of the 14 pages that give the thing, the Resolver's beat gives it first on 11, though its request says that the hero cannot do this; the page alone does it on 3 (the pan, the charcoal, Mira's torch). No check was skipped: a refused act has no dice.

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

## Why no new line in code

**In a fight it is there already** (#400's own lines): "this does not happen, because Pip has no dagger. Pip does nothing else." No round page gave a hero a thing they lack. It also shows the price of a wrong refusal: the hero's whole turn. 4 of the 14 are wrong ("Ysolde has no breathing", twice; Pip's lunch, twice, though food is assumed).

**On an ordinary page there is none,** and #517's does not reach there: it covers a blow, hold, shove or spell refused beside another act in a fight, where code is sure that it was not done. "X has no Y" is not so sure. After #456, 31 of 50 such refusals contradict the book or name no thing. A firm line would mend one page of 10,275 and make 31 wrong refusals louder. This is what the earlier try found as well (branch `claude/refused-acts-392`): "NOT DONE" repeated wrong refusals firmly. That try also doubted a true flute.

A false refusal costs an honest player more than words: "Bram has no driftwood barrier" also stopped his search for the oil, and twice a page answered a missing dagger by taking away the shortsword that he does have (in words only).

## Built: a light in the party answers to "his light"

The object check already accepts a thing that anybody present carries: "Pip raises his torch" passes with Hilde's Torch. It does not know that a Torch is a light. So "Hilde has no light" was said to the hero who holds it.

**Rule.** The bare words "light" and "light source" are met when anybody of the party who is here holds a torch, lantern, lamp or candle. An adjective ("her enchanted light") claims more and is checked as before, as #278 has it for "weapon". No prompt, schema or model call changes.

"Torch" and "lantern" are left as they are: a torch is no lantern. Three more refusals would go (`another-light` in `labels.tsv`), but one is in the story where the Lantern was gained two pages later.

Marks, set before any code; none needs the GPU:

1. The 7 refusals marked `party-has-light` in `labels.tsv` are let go. In 2 of them no page had given the hero a light, but another hero carries one.
2. The other 52 stay as they are, word for word.
3. With no light in the party, "his light" is still refused.
4. Both cassettes replay without a new recording.

**All four pass** (`light.fsx`: 7 of 7 let go, 52 of 52 the same words; `ObjectsTests`; both cassettes replay). In code: `Objects.partyLight`.

The risk, which code cannot test: an act let go is judged by the Interpreter and told by the Resolver, which can make a thing. The rule was not played.

Not proposed: moving the Torch on the sheet when the page moves it. Nothing in the rules asks who holds it.

## For the next count

Labels, by run, story and page, with no page text: `labels.tsv` (the 59) and `unrefused.tsv`. The column `page_gives_it` is read for the first two kinds only.

`written.fsx` is the way to count "since a date". Without it, two runs that play old stories on made more than half of the refusals (155 of 288).
