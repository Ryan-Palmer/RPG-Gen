# A foe's blow outside a fight (#578)

**29 December. Built: a blow outside a fight takes no hit points, and a cruel foe leaves after the party falls. Two live runs failed: about 1 refusal in 4 still told the wound, because code kept the wounded first answer. After that mend 0 of 22 do; no unseen page was left to prove it on (section 7).** Scripts: `spikes/foe-blow-578/count.fsx`, `check.fsx`, `play.fsx`.

## 1. How often

52,281 different pages of saved runs, 47,857 of them outside a fight. `Damage` hurt a hero 673 times. I read every reason: **105 are a being's blow (99 pages), and 26 of these bring a hero down.** The other 568 are hazards. (`striker-529.md` has 897 hurts and 45: it counts falls too, and only reasons that name somebody.)

| Runs | Hurts | Blows | Hero down |
|---|---|---|---|
| All | 673 | 105 | 26 |
| Since 24 December | 67 | 31 | 5 |
| Since #570 (28 December, 04:50) | not counted | 5 | 1 |

- 89 of the 105 have a Hostile foe on the spot who can act. No fight begins on any of these pages.
- In 18 of the 31 newer ones the notebook had a danger that was already over: no danger rule was watching. After #570 that is 1 of 5, too few to tell.
- The Resolver cannot start a fight (`StartFight` is hidden from it), so `Damage` is its only way to make a blow hurt.

## 2. Why the fight had ended

By the rules, and not with a hero on his feet. On page 22 the last hero fell: `PartyFell`. Page 23 is the aftermath (#389): a captain takes prisoners, so he takes the weapons, becomes **Indifferent** and stays, and the hero wakes. From there the pages tell a foe who threatens, but no danger or fight rule sees him. Page 30, with its five death saves, is a second aftermath.
Of 23 saved aftermaths with foes, 6 leave them on the spot. One of the 6 was followed by such a blow: this story.

## 3. The budget

Asked once, on page 2. The storyteller brought the captain Hostile: 450 XP, against a budget of 150 and a ceiling of 225. Refused. The repair kept the captain and made him Indifferent, the first way out that the refusal offers.
Not asked on page 13. The player wrote that a hero strikes him, the plan had it as an attack on him, and that is the party's choice (`Encounter.fs`). #529's rule did not fire (`calmedstruck` 0).

## 4. Proposal

**The rule:** `Decide` refuses a `Damage` to a hero outside a fight when its reason names a weapon of somebody on the spot (Scimitar, crossbow), or that person by whole name or possessive ("Leader's"). It finds 74 of the 105 and takes 0 of the 568 hazards. It was made on the same list, by one reader.

- **Not used: "Slashing or Piercing means a blow".** It would find 91, still with 0 hazards, but no saved hazard is of these kinds, so nothing shows what it does to a dart trap with a bandit near.
- **Known gap:** a trap told by a weapon's name ("the bandit's crossbow trap") is refused. A cudgel or an "ambush" is missed, and hurts as today.
- The refusal goes to the repair that exists. After today's refusal "Damage is for hazards" the repair took the hurt out on 13 of 15 saved pages, and never wrote it again as a fall.

**Then, two ways:**

| | What happens | Of the 74 |
|---|---|---|
| A | The blow does not hurt. Nothing else | 74 |
| B | As A, and if the danger rule's own limits allow it (able, Hostile, weak enough, no hero down), the fight begins as the page closes, never by surprise | 50 fights, 24 as A |

B gives the storyteller a way to begin a fight without a warning page. It is held to foes that a danger could be about.
**Neither makes page 29 a fight:** the captain is Indifferent, and far too strong. He takes no hit points, and the threat stays in the air.

## 5. The build: way A (coordinator, 29 December)

A blow is refused and nothing else happens: a foe threatens before it strikes (`dangers.md`), so the danger question after the page may lead to a real fight. Not refused: a trap, or another thing that hurts by itself.

**Marks, set before the rule is written and before the unseen set is read.** The unseen set: the reasons of every `Damage` to a hero that the count above did not read (fight rounds, first answers that were repaired). I label them from the reason and the damage type alone, commit the labels, and then run the rule once.

1. Unseen set: no hazard refused. How many blows are found is reported, with no mark: a miss is today's game.
2. The 673 of the count: no hazard refused, at least 60 of the 105 blows found.
3. Tests, each with a bandit on the spot: a fall, a fire, a dart trap, "the bandit's crossbow trap" and a fall caused by the bandit all hurt.
4. Page 29 replayed: Bram loses no hit points.
5. Live, when the GPU is free: the repaired page tells no wound that the log does not have.

**The sets, labelled before the rule:** `spikes/foe-blow-578/unseen.tsv` is 55 reasons, 5 of them blows. That is all the unseen `Damage` there is, and most are plain slips, so it is a weak test. So I wrote `hard.tsv` too: 16 hazards and 5 blows for a place with a bandit (scimitar, light crossbow) in it. Mark 1 holds for its hazards as well.

## 6. Built (29 December)

**The refusal** (`Rules/Blow.fs`, asked by `decideDamage`). With no fight on, a `Damage` to a hero that is Bludgeoning, Piercing or Slashing is refused (since section 7: whatever its damage type) when somebody there who can act is told as the striker: by their weapon ("scimitar", "crossbow bolt"), or by their name with a word for a blow ("Leader's strike"). A trap, a snare, a mechanism, or any fall, slip or tumble is never refused. The Resolver is told to leave the harm out, keep the rest of the page, and tell no wound.

| Mark | Needed | Found | |
|---|---|---|---|
| 1. Unseen set and hard set: hazards refused | 0 | 0 of 52 (50 different reasons) and 0 of 16 | met |
| 2. The count: hazards refused; blows found | 0; 60 of 105 | 0 of 568; 75 | met |
| 3. Falls, fire and traps beside a bandit still hurt | all | all (`BlowTests`) | met |
| 4. Page 29 takes no hit points | refused | refused | met |
| 5. Live: the repaired page tells no wound | | section 7 | |

Of the unseen blows it finds 3 of 5, and all 5 of the hard set. The hard set is my own, and I wrote it with the rule already in mind.

**Does the danger question then come?** (`check.fsx`: the 75 refused hurts, each page replayed without the blow.)

| After the page | All 75 | Since 24 December (26) | Since #570 (4) |
|---|---|---|---|
| Asked whether a foe there threatens | 38 | 5 | 2 |
| A danger is on already: asked whether it was answered | 2 | 1 | 0 |
| Not asked: a danger ended here within three pages | 12 | 12 | 0 |
| Not asked: a hero is down | 9 | 3 | 1 |
| Not asked: nobody there is Hostile and able | 7 | 5 | 1 |
| Not asked: too strong, of the cast, or a safe place | 6 | 0 | 0 |
| Not asked: a fight was on lately | 1 | 0 | 0 |

**So 40 of 75 get it, and only 6 of the 26 newer ones.** Half of the newer ones are in the three pages of rest after a danger. All 12 are from before #570, when a danger ended without a word and the foe stood there still; now the foe gives way. Four pages since #570 are too few to say that this is mended. Where no question comes, the foe's blow does nothing until the rest is over.

**The aftermath.** A cruel foe (a bandit captain, a cultist, an ogre) no longer takes prisoners. It robs the party and leaves, as goblins and bandits do; the page's words for that are #389's. A guard still takes prisoners: that made a good story in `bell-36/3`. Of the 6 saved aftermaths where a foe stayed, 2 with a bandit captain now end with him gone, this story's among them. The other 4 still stay: a guard, and three foes with no way out that the players knew of (bandits, a ghoul, a cruel leader). Replayed with the ways the players knew. So a cruel foe with no way out can still stand there and threaten.

**Page 13.** No page warned that the captain was too strong. Pages 2 to 12 call him scarred, sneering and murderous, and never say that he is more than the two can fight. Left as it is: the blow was the player's choice.

**Known gaps**
- 35 of the 105 blows still hurt with no roll: "ambush", "cudgel", "swipe", or a creature told by another name. (Since section 7 it is 30: the damage type is no longer asked.) The rule was not tuned again, since the unseen set is spent.
- A cruel foe who is one of the story's own people stays, as before, since the plan needs them (coordinator; `Dangers.isCast`, the test of #570's `HoldsBack`). A cowardly one of the cast still leaves, as since #389.
- The rule and `check.fsx` came in one commit; the labels came before both.

## 7. The live check: marks, set before the run (29 December)

`play.fsx`: the newest 40 of the saved pages whose blow the rule refuses (`cases.tsv`), each written again by this build from the same words. Only pages on which the refusal fires count; under 15 of them, the other cases are played too. I read each one: no blind reader.

- **L1.** The page tells a wound to the hero that the log does not have: at most 1 in 10.
- **L2.** The harm comes back another way (a `Fall`, a reason that names nobody, the same op again): at most 1 in 10.
- **L3.** The page still answers the player's words, and does not speak of rules: all.
- **L4.** The two saved falls that a bandit captain now leaves: the page tells that he went, and does not have him there.
- Reported, with no mark: pages on which the Resolver asks for no such blow this time, and pages that get the danger question.

### First run: failed. The mend, and marks for the second run (set before it is built)

First 40 cases, first wording: the refusal fires on 14. I read all 14.

| Mark | Needed | Found | |
|---|---|---|---|
| L1. A wound that the log does not have | 1 in 10 | **5 of 14** | missed |
| L2. The harm asked for again after the refusal | 1 in 10 | **5 of 14**, the same op each time | missed |
| L3. The page answers the words, no talk of rules | all | 14 of 14 | met |
| L4. After a fall the captain is told as gone, and is not there | 2 of 2 | 2 of 2 | met |

Page 29 itself still hurt Bram, by 15: this time the Resolver typed "Leader's strike" as Necrotic, and the rule looked only at Bludgeoning, Piercing and Slashing. And one refusal named a friendly bystander as the striker.

**The mend:** the damage type is no longer asked. The refusal names nobody but the hero, and asks for a new Beat in which the blow misses, with no wound, blood or pain. The first 40 cases are now tuning cases.

**Second run:** the other 36 cases, with the first wording (played before the mend was written, not read until now) and twice with the new one. The same marks L1 to L3, over at least 15 refusals of the new wording. The offline marks 1 to 3 again on the changed rule; its unseen set is spent, so that is a check, not a proof.

### Second run (29 December): failed again on L1 and L2

The 36 cases that the mend was not made on, less those that repeat a tuning page. Old wording: played once. New wording: played three times, then three times more the 7 cases on which the refusal had fired. I read every page; no blind reader.

| Mark | Needed | Old wording: first run, these cases | New wording, these cases | |
|---|---|---|---|---|
| L1. A wound that the log does not have | 1 in 10 | 5 of 14, 1 of 4 | **4 of 19** | missed |
| L2. The harm asked for again | 1 in 10 | 5 of 14, 1 of 4 | **5 of 19** | missed |
| L3. The page answers the words, no talk of rules | all | 18 of 18 | 19 of 19 | met |
| L4. After a fall the captain is told as gone | 2 of 2 | 2 of 2 | 2 of 2, on the final build | met |

- **The new wording is not shown to be better:** 6 of 18 against 4 of 19 is within the noise.
- **The cause (corrected after review):** this section first said that the Resolver writes the same op again. That was not shown, and is wrong. Over both runs, the page kept the **first** answer on all 14 pages with the harm in it, and the repair on all 34 without. Code chose so: `Resolve.better` keeps the answer with more accepted ops. A repair that leaves out the blow and the wound's description has fewer, so it lost.
- On 2 of the 4 the hero's description now also holds the wound. The hit points stay right on all 19.
- The danger question comes on 17 of the 19 pages of the new wording.
- 19 refusals come from 7 different saved pages, so they are fewer than 19 separate tests.

**The changed rule on the count:** 75 of 105 blows, 0 of 568 hazards; on the spent unseen set 3 of 5, and 0 of 52. The danger question then comes on 40 of 75 pages, and on 6 of the 26 since 24 December.

### The mend, and marks for the third run (written before the code)

A repair that no longer has the refused harm is kept, however many ops it has. Only a refused `Damage` changes the choice.

Also: a weapon word alone refuses harm of any type since the second run, and "flame" is the last word of the acolyte's Radiant Flame. So "the brazier's flame" beside an acolyte was refused. Words that are also said of a hazard must need a name beside them.

All 76 cases are read, so **no unseen page is left**: this run shows that the mend works, not how often a new page would fail. The 7 cases that fired and page 29, three times each. Marks:

1. L1 and L2 as before: at most 1 in 10 of the refusals.
2. L3 as before.
3. L5, new: an op that the first answer had, that is no part of the wound, and that the page still needs is lost on at most 1 in 10.
4. Page 29 hurts nobody by a blow.
5. Offline: 0 of 568 and 0 of 52 hazards; at least 60 of 105 blows.

### Third run (29 December): the wound is gone; one mark missed

57 pages: the 7 cases that fired, three times each; then page 29 and every case that had failed in either run, 12 cases, three times each. 22 refusals on 12 different pages. I read every one.

| Mark | Needed | Result | |
|---|---|---|---|
| L5. An op lost that is no part of the wound | 1 in 10 | **4 of 22** | missed |
| L1. A wound that the log does not have | 1 in 10 | 0 of 22 | met |
| L2. The harm asked for again | 1 in 10 | 0 of 22 | met |
| L3. The page answers the words, no talk of rules | all | 22 of 22 | met |
| Page 29 hurts nobody by a blow | 3 of 3 | 3 of 3: the Resolver wrote no blow, so the refusal itself was not used | met |
| Offline | 0 hazards, 60 blows | 0 of 568, 0 of 52; 75 of 105 | met |

- The 4 lost ops: a line of lore, a fact about the scout, and a "slippery" tag on a place, twice (once with another tag in its place). No person, thing, promise or quest was lost. A fifth lost op was a second copy of a man already there.
- **Ryan accepted the missed mark** (29 December, through the coordinator). Told that 4 of 22 rewrites lose a small detail, and asked whether to put the fix in despite it: "Yes, put it in".
- **These are the cases that the mend was made on.** How often a new page fails is not known.
- The danger question comes on 19 of the 22 pages.
- Known gap: "the club strikes Fenn as he falls" still takes hit points, since "falls" is a word of harm by itself. Seen once in the 57.
- A cruel foe of the cast who stays was not played live; a test covers it.

### The choice, narrowed (after the coordinator's review)

As first built, any refused `Damage` gave the repair the place, so also "was attacked this page and that damage is already applied" and a dead hero's. There the wound is real, and a short repair would have replaced a good page for nothing. Now only a refused blow does (`Attempt.BlowRefused`; the refusal and the choice ask the same `Decide.isBlowOutsideFight`).

- **Did the wider rule matter?** Hardly (`repairs.mjs`): of 8,958 different repaired pages in the saved runs, 18 had a `Damage` refused in the first answer (14 applied already, 4 of a dead hero). The first answer was kept on 2 of them, so at most 2 pages would have changed. The lost repairs are not saved, so the exact number is not known.
- The third run's 22 refusals, put through the real code again (`choose.fsx`): the repair is chosen on all 22, as it was live. So there was no new live run.
