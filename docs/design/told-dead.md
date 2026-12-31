# Somebody dies on the page and stays alive in the log (#563)

29 December. A count, no model asked, nothing built. **Advice: close it, together with #527 (`gone-people.md`).** It is rare, the later pages mostly keep the person dead without
help, and a mend that writes the death down would itself have done harm in 2 or 3 of the 18 cases.

31 December: two signs by code counted and turned down, and bodies made as persons mended: `nobody-here.md` section 5.

## 1. The count

Off fights, somebody who is not a hero dies in the log only through harm that code works out (a fall, a hazard). The Resolver has no order that says "this person dies", so a death that
only the beat or the Narrator tells never reaches the log.

`spikes/told-dead-563/count.fsx` puts a net of words over all saved pages: 53,180 different ones, 48,678 of them off a fight, from the eval runs and 38 of Ryan's saved stories. It keeps
a page where the words stand near the name of somebody whom the log has alive. 1,293 pages were caught, 1,214 with that person beside the party. I read the
caught sentences of all of them, without names such as "Drowned Man" and spoken words, and `follow.fsx` gave me the whole page and the next ones for about 80 of them.

Nearly all are no death: sounds and lights that die, the undead, threats, fallen heroes, a body whom the log never knew, a foe killed in a fight, somebody "dying" who
still breathes. **18 are the death of a person whom the log keeps alive** (`spikes/told-dead-563/cases.tsv`). None is in Ryan's stories, but those have only 238 pages here.

| | Deaths | Different stories looked at |
|---|---|---|
| All pages off fights | 18 | 5,889, most of them a few pages long |
| Stories of 20 pages or more | 8 | 531 (they share beginnings, so fewer are truly apart) |
| The same, since 24 December | 5 | 368 |

Left out: undead and beasts that a beat fells without a fight. I saw seven on 7 to 9 December, before fights had rules, and one since (a walking corpse, `435-typed-greyhollow`, p13:
the log has it alive from p18, and the pages go on calling it a corpse).

## 2. Would a player notice?

| Afterwards | Deaths | Which |
|---|---|---|
| **The dead one lives again** | **4** | Old Griz coughs (`288-head2`, compass-long, dead on p13, coughs on p16); the Dying Courier breathes again (`311-talk`, bell-talk 1, p4); Kaelen breathes again (`play-29-compass-1`, p7); a scout gets up and strikes (`rc2-long-head`, compass-long 2, p13, then p22) |
| Called "dying" once more, then nothing | 2 | the creditor (`383-a-head`, a18, p17); the Wounded Traveler (`mend-compass-2`, p34) |
| Stays dead, or is not told of again | 8 | the ticket's own case among them (`again-new-compass-2`, p32: four more pages, the body is searched and hidden) |
| Died on the last saved page | 4 | cannot be said |

None of the 18 speaks, trades or is met on his feet afterwards, but for the scout. These runs hold no line for the
picture, so I cannot say who would be drawn.

By date: 12 of the 18 are since 24 December. Of the four who live again only Kaelen is.

## 3. Why not write the death down

What a rule "a death is told, so the log has it" would have done, even with a perfect reader of the words:

- **The wrong person dies.** On p32 of `holds-new-compass-2` the beat gives the Dying Man's death to Kaelen, who is beside the party; the Dying Man lies in another place. If the rule
  reads the page too, it happens twice: in `228-short2` (hunt-ex-market 10, p7) a stranger dies in the beat, and the page calls him Brother Anselm.
- **It ends a rescue, once.** Kaelen's chest is still on p7 of `play-29-compass-1`. The player's next words are to bring him back, and the story lets them try for the rest of the book.
- The courier, one of the four that a reader sees, dies in the Narrator's text alone. A rule that reads only the beat misses him.

So of the four that a player can notice, a rule on the beat helps with two (Old Griz and the scout), both from builds before 24 December. A wrong death is far worse than a missed one.

If play shows it often after all, the smallest try is one closed question after a beat that the net catches: is NAME dead now, or still alive? Only a sure "dead" would count.

## 4. What this cannot say

- The net misses deaths told in other words, and people who are not named in that sentence or the one before. So 18 is the least.
- One reader (me), not blind. Whether a player would notice is my judgement from the pages after.
- The players are mostly bots.
