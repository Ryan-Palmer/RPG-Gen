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

## 5. Marks for the build

1. The rule, replayed on all saved pages: at least 70 of the 105 blows, 0 of the 568 hazards.
2. Page 29 replayed: Bram loses no hit points.
3. Tests: a fall, fire, a dart trap with a bandit near, and "the bandit's trap" all still hurt.
4. B only: no fight with a foe who is not Hostile, is too strong, or while a hero is down.
5. Live, when the GPU is free: the repaired page does not tell a wound that the log does not have.
