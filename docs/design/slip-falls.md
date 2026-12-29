# A lost roll does not fell a healthy hero (#583)

29 December. A hero with 14 hit points failed one climbing roll, fell 90 feet, took 29 damage and died (`20261229-193442-shut-ways-567-2`, `shaft`, page 3).

## The count (no model)

Every fall that the Resolver ordered for a hero in the saved runs, a page that several runs share counted once: 570 (`spikes/falls-583/count.fsx`). 384 of them are off a fight and after a lost check of the hero who falls.

| Feet | Falls | Hero brought to 0 | Of these, with half their hit points or more | Dead at once |
|---|---|---|---|---|
| under 10 | 171 | 0 | | |
| 10 | 169 | 2 | 0 | 0 |
| 11 to 20 | 33 | 7 | 4 | 0 |
| 21 to 30 | 2 | 2 | 1 | 0 |
| 31 to 50 | 8 | 7 | 7 | 1 |
| over 50 | 1 | 1 | 1 | 1 |

- 213 of them hurt. The median takes 42% of the hero's full hit points.
- 19 brought a standing hero to 0. 13 of those heroes had half their hit points or more, 8 had all of them.
- **Down is nearly the end.** None of the 13 was on their feet again in the pages that followed (eight at most were looked at).

**The height is mostly not made up.** These are the falls that brought a standing hero down. The 40 feet is the cliff of the Silver Compass ("a cave mouth sits forty feet up"), and the 90 is in the hero's own description ("a drop of ninety feet"). After a lost check, only the falls of 30 feet and less have a height that nothing in the state gives (`heights.fsx`). So a rule about heights that no page has told would have missed the worst cases.

## The rule

In `Decide.decideFall`, with no model and no prompt. When a party member lost a roll on this page, no fight is on, and the one who falls has at least half their hit points, the fall takes at most all but 1. They lie Prone, and the reason of the wound says "but catches hold on the way down", so that the storyteller can tell why they live.

**At Hard the SRD's fall stands**; the rule holds at Gentle, at Normal and in a story without a difficulty. It is a house rule and not the SRD's, decided by the coordinator, for Ryan to judge in the play test.

The height stays as the story has it, so a cliff still costs nearly everything, and the next slip can kill.

**As before:** a hero below half; a jump, or any fall on a page with no lost roll; a fight; other hazards.

**Not covered:** two healthy heroes in one story fell 40 feet, to 0, when stairs gave way with no roll at all. Code cannot tell that from a jump. Open on the ticket; nothing is built.

**Not known:** the beat is written before the dice. It may tell of a fall that nobody could live through. The rule is not played live.
