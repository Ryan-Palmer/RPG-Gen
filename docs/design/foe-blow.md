# A foe's blow outside a fight (#578)

**29 December. Counted, nothing built, no model run.** Script: `spikes/foe-blow-578/count.fsx`.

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
