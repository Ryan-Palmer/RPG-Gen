# Leaving a fight (#397)

23 Dec. The design, and what was built. Ryan decided on 23 Dec: opportunity attacks stay, and Disengage becomes an action the party can take.

**Now.** Every hero who can act must give the Flee order. It uses their whole turn. The foes take their turns, then each close foe strikes once more. So a hero pays for Disengage and does not get it.

**The rule (SRD).** Leaving is movement. The action is separate, and it is the choice:

| The hero's action in the round the party leaves | The last strike |
|---|---|
| **Disengage** | No foe may strike this hero as they go |
| Anything else: a blow, a spell, a shove, a potion | As now, by the rules |

- **"We run" is Disengage.** A hero whose order is only to leave has nothing better to do with their action. `/flee <exit>` means the same.
- **"I strike the wolf and we run" is a blow and then leaving.** Today that is refused, or the blow is lost. The party still leaves together, by one exit, at the round's end. The others go too, unless one of them says they stay.
- **The last strike falls only on heroes who did not Disengage**, the weakest first, as now. The Monk's Patient Defense and Step of the Wind include Disengage, so a Monk can do both.
- **Which foes strike.** Only near ones, "Not mid or far distance" (Ryan). Read as: a foe that was Close when the round began. One that closed in during the round does not, nor one that died, fell or cannot act. **Built on 23 Dec**; before, a foe that closed in during the round struck too. Counting from the round's start changes only fights with several foes, and mostly early leaving: a lone level 1 hero who leaves two wolves at once gets away in 45%, not 28%, with no Disengage. Leaving at a third of health does not change (`flee-began.txt`). That the count starts with the round is our reading, to watch in play-testing.
- The foes still take their own turns in that round. No foe follows the party: that stays the story's (#109).

**What it does.** One hero at level 1, Normal, who leaves at a third of their health. In %: won / got away / lost (200 fights for each class and foe; `spikes/disengage-397/`, no model).

| Foe | Now | Disengage | Strikes, then leaves |
|---|---|---|---|
| Bandit | 84 / 2 / 14 | 84 / 6 / 11 | 84 / 4 / 12 |
| Wolf | 76 / 3 / 21 | 76 / 7 / 17 | 76 / 5 / 19 |
| Two wolves | 23 / 4 / 73 | 23 / 12 / 66 | 23 / 6 / 71 |

Leaving at once, against two wolves: 28% get away now, 66% with Disengage. Over the eight line-ups, the share of fights not won in which the hero got away goes from 8% to 19%.

**So Disengage helps, but leaving late still mostly fails.** The foes' own turns in that round fell the hero, not only the last strike. More would need a house rule, such as Disadvantage on a foe's attacks against a hero who only leaves. I do not suggest it now.

**Ryan's answer (23 Dec).** Asked 'Should "we run" count as a careful escape, with no parting hits from the foes?': "Yes, no parting hits".

**Built (23 Dec).**

- The fight's orders have one new field, `Leave`: an exit from here, or none. Each hero keeps one order, their own act. A hero with no order goes along and takes no hit.
- If a hero stays to fight, `Leave` is none, and one who runs alone is turned down: the party never splits.
- A hero who is down or cannot act is carried, and nobody strikes at them. Words, a drunk potion, a Bonus Action feature and an act the rules forbid do not cost the Disengage.
- The page is told who got away, who was carried, and which foes struck as they went, or that none did.
- The built code gives the same figures as the Disengage column above.

**The model run, and its marks (written before any run).** Old build: the commit before the new line, with the same scorer. New build: with it. One run of each as listed, about 250 questions; a failed mark is recorded, not moved.

| Set | Old | New |
|---|---|---|
| `fight-orders` (27 items, 64 labels), 2 repeats | two runs, A and B | one run |
| `fight-orders-leaving` (14 seen items), 3 repeats | one run | one run |

- **D1, nothing lost.** On `fight-orders`, the new build's count of right labels is no lower than the worse of A and B, less the difference between A and B. And no label that is right in all four old answers is wrong in both new ones.
- **D2, nobody leaves unasked.** On `fight-orders`, no item without a flee label gets a leaving hero from the new build, unless an old answer has one there too.
- **D3, the new words work.** On `fight-orders-leaving`, at least 12 of 14 items have every label right in 2 of 3 answers. The old build is shown beside it.

The 14 items are seen and written by the prompt's author, so D3 shows that the line works at all, not how well it does on fresh words. The skirmish cassette is recorded again with the others.

**Result (24 Dec; runs `20261224-012211-397-old-a`, `-012333-397-new`, `-012458-397-old-b`, `-012655-397-leaving-old`, `-012742-397-leaving-new`; no errors).**

| Mark | Old | New | |
|---|---|---|---|
| D1 right labels of 128, and no label lost | 116 and 121 | 123, none lost | pass |
| D2 leaving unasked | 0 items | 0 items | pass |
| D3 leaving items right in 2 of 3 | 5 of 14 | 13 of 14 | pass |

**One order is lost all the same, outside D1's set.** "Mira runs for the ferry landing. Bram stays behind and fights the wolves." is right 3 of 3 on the old build and wrong 3 of 3 on the new: the model fills in `Leave` although the prompt says not to, and code takes Bram out of the fight against the player's words. "Ysolde ... is not going anywhere" also has one wrong answer in 3: Fenn leaves alone in the orders, which takes Ysolde too. It must be fixed before this lands.

**Proposed fix, not built:** when the party leaves and a hero has another act, ask one closed question, two orders: does this hero go with the others or stay behind? If one stays, nobody leaves. The question is asked only on such rounds.

**The closed question: the coordinator says yes (24 Dec), and its marks, written before the question is worded.** One run of `fight-orders-stay` (10 lines) and `fight-orders-leaving` (14), 3 repeats each, and of `fight-orders`, 2 repeats.

- **D4, nobody is taken out.** On the stay lines of both sets (5 and the 5 with only `stays` labels for leaving), no `stays` label is wrong in any repeat.
- **D5, leaving still works.** Of the 5 go lines of the new set, at most 1 is lost: not every `flee` label right in 2 of 3 repeats.
- D1 to D3 stay as they are, against the same old runs.

**Built (24 Dec).** When the orders take the party out, each hero with an act the player asked for, or named by the player and forgotten by the orders, is asked: go or stay? One question for each, in both option orders. Only a clear "go" goes; doubt or a failed call means stay. If one stays, nobody leaves, and the page says "Bram stays, so the party does not leave".

**First run of the question (24 Dec, before the merge of v2; `20261224-013834-397-stay-new`, `-013929-397-leaving-q`, `-014029-397-new-q`).**

| Mark | Result | |
|---|---|---|
| D4 nobody taken out | 0 of 60 `stays` answers wrong | pass |
| D5 go lines lost, at most 1 | 1 of 5 | pass |
| D3 leaving items, at least 12 of 14 | 12 | pass |
| D2 leaving unasked | 0 items | pass |
| D1 right labels of 128 | 124 (old 116 and 121) | pass |
| D1 no label lost | "Everyone at the crossbow bandit!": Fenn's attack, right 4 of 4 on the old build, is refused as "no spell named" 2 of 2 | **fail** |

The one go line lost is Ryan's own case, "I strike at the grey wolf and we run", 3 of 3, so the question is not good enough although D5 passes. The leaving set lost two more ("Hilde and Pip withdraw carefully", "the two of them run out"). The question named one hero and never said who the party is, so it could not read "I" and "we". It now does (the last run, below).

The D1 loss is not the question's: nobody leaves on that line. With the new orders prompt Fenn is refused in 3 of 4 answers (both runs of it), with the old in 0 of 4.

**D1's lost order, one round (24 Dec).** Fenn's intent says "casts a spell" on both builds, though the player named none; the old prompt still made it an attack with the staff, the new one mostly calls the spell impossible. Neither prompt says what a member told only to fight does, so the orders prompt now does: they strike with the weapon they hold, a spellcaster too. A surrender is no longer read as leaving. **One run judges the final wording of both prompts, same marks:** D1 to D5, and "I strike at the grey wolf and we run" must read as go in at least 2 of 3. If D1 still loses the order, it goes to the coordinator as an exception.

**The final wording passes every mark (24 Dec; build `82f1dffb`; `20261224-035035-397-stay-f`, `-035200-397-leaving-f`, `-035340-397-orders-f`).**

| Mark | Result | |
|---|---|---|
| D1 right labels of 128, and no label lost | 128 (old 116 and 121), none lost | pass |
| D2 leaving unasked | 0 items | pass |
| D3 leaving items, at least 12 of 14 | 14 | pass |
| D4 nobody taken out | 0 `stays` answers wrong | pass |
| D5 go lines lost, at most 1 | 0 of 5 | pass |
| "I strike at the grey wolf and we run" is go | 3 of 3 | pass |

These lines are seen: the wordings were tuned on them, so this is not a blind result. **A side effect of the new orders line:** the model sometimes writes an order for a hero the player did not name. For Fenn in "Ysolde brings her mace down on the ... bandit" that order was mostly Impossible before (6 of 7 answers on the old build); it is now a staff attack in 5 of 5. No label covers it.

**A fresh review of the branch (24 Dec, no model) found seven faults; all are fixed, each with a test.** (1) A forbidden act beside leaving was told as done; its reason is told now. (2) A fight won in the round the party leaves ended as Fled; it is won now, and the party stays where it is. (3) An act refused on its turn still cost the clean escape. (4) One failed call of the edge question could hinder the foe. (5) When nobody left, the page did not always say why. (6) With no exit named, an order of the model's own making, or the runner's own blow, kept the party in the fight. (7) A hidden caster had Advantage on every ray, and a spell with a save did not end the hiding. The runs above were made before these fixes. They change code's part only, no prompt and no question, but (6) changes when a hero is asked.

**Run again on the fixed code (24 Dec; build `6d0c6183`; `20261224-075536-397-stay-g`, `-075724-397-leaving-g`, `-075915-397-orders-g`): every mark passes with the same numbers.** D1 128 of 128 and none lost, D2 0, D3 14 of 14, D4 0 wrong, D5 0 of 5 lost, "I strike at the grey wolf and we run" is go 3 of 3. The lines are the same seen lines.

**A second review, after the merge (24 Dec, no model), found two faults; both are fixed, each with a test.** (1) A hero's own order to run by one exit beside a `Leave` by another kept the party here and cost the hero the turn. `Leave` is now everyone's exit, and a member with no order runs only when the party can leave that way. (2) With no exit named, a hero who only talked, or tried what the rules forbid, was said to stay though nobody had asked them. They are asked now. This asks the question a little more often; its words are the same.
