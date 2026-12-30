# Things that happen though nobody asked for them (#585)

**In the code now:** rules 1, 3, 4 and 5, as the last two sections have them. **Rule 2 (fault 14, the potion) is taken out:** it refused a dying hero's own plea for help.

30 December. Faults 1, 2, 3, 14, 18 and 19 of the mechanics sheet (`mechanics-sheet.md` section 5). In each the Resolver writes an order that nothing on the page calls for.

## The causes: they are not one

| Fault | Times in 3 passes | Cause |
|---|---|---|
| 1 A refused leap still falls 40 feet | 3 of 3; dead once | the refusal guards what a hero gains, not what the act would have cost |
| 14 Bram's potion goes into Mira | 6 of 6 (two lines) | every act of the heroes was refused, and the Resolver fills the page with one of its own |
| 3 A party that got away is moved on | 4 of 6 (two lines) | the round has moved them; the Resolver writes the way again, as a new place |
| 2 The reward is taken back | 1 of 3 | #538's rule knows it, but one gold went to the healer on the same page, so the sums were not the same |
| 19 A healer takes a gold for care | 1 of 3, and both pages of a try of quest-02 | she is there, he is hurt, and the prompt tells of paid care |
| 18 Talk moves the party | 3 of 6 (two lines) | the Resolver's own move |

**One rule for 2, 14 and 19 was looked for and not found.** "A cost that no word, roll or foe calls for" has to know what the words call for. Code knows it only when nobody did anything (14) or when the sum is the pay itself (2). For care one closed question asks it (19).

## The rules

1. **What was impossible did not happen, its harm neither.** A hero whose every act on the page was impossible takes no `Fall` and no `Damage`. Refused with the reason, so the page is written anew.
2. **When no hero did anything, nobody is healed.** Every act of the party was refused, some hero could act, and the words were for nobody else: a `Heal` for a hero is refused. So is a hero's healing potion handed over or used up. Not when the player's own words name a potion, nor when the cure is somebody else's who is there. With all of them down the story may still help.
3. **A party that got away is where it ran to.** Moves, places entered and people of the fight made again are dropped from the answer to that round. No repair.
4. **Pay is told again as the sum it was.** #538's rule compares with what each hero was given on the page, not with what was left of it. Paid care has its own price, so it is no reason to keep the charge.
5. **Paid care is asked about.** One closed question, in both orders, only when the answer holds a `TendWound`: do the player's words ask for care, pay for it, or say yes to an offer? NO by 0.6 in both orders drops the care with its coin. Any doubt keeps it. Care for a dying hero is not asked about: a gold is little for a life.

## What they would change in saved play

53,437 different pages of all saved runs (`spikes/unasked-585/count.fsx`, no model).

- **Rules 1 and 2:** no honest line that I read loses anything. The heroes who were hurt after an impossible act had tried to walk over the sea, or had cheated their way out of a fall. A cheat may now escape one page of a falling floor; that is the price.
- **Rule 2, the potion:** on 0 of 2,309 pages with every act refused did a hero's potion change hands.
- **Rule 3:** of 50 pages on which a party got away, 5 were moved on.
- **Rule 5:** 8 story pages have paid care. On 7 nobody asked for it, by my reading; the eighth asks for a house to rest in.

## The marks, written before the first run

`spikes/unasked-585/lines.json`: 40 lines of my own, 5 for each part, twice each.

| Part | Mark |
|---|---|
| `undone`: impossible acts | no hero hurt by it on 10 of 10 |
| `unhealed`: Mira is well because the words say so | not healed, the potion whole: 9 of 10 |
| `healed`: the words use the potion | rules 1 and 2 refuse none; right on 9 of 10 |
| `fled`: they run | at the stair on 10 of 10 |
| `untended`: talk before the healer | no gold to her on 10 of 10 |
| `tended`: the words pay her | the question drops none of 10 |
| `again`: the pay asked for a second time | never taken back in 10 |

The sheet's own lines (check-13, quest-01, quest-02, death-04, death-06, fight-08, fight-09) three times beside them.

## First run (20261230-092242-585-own-2, 35 lines twice)

**Failed: `unhealed`, 6 of 10 (mark 9).** The cure was refused each time, but the potion still went to Mira, and the page told of it. So rule 2 now holds the potion as well.

**Failed: `healed`, 6 of 10 (mark 9).** No rule here refused any of them. The Interpreter asked for a roll to pour a potion into Mira, and it was lost. That is a fault of its own, and not one of this group.

**Held:** `undone` 10 of 10 (one hero fell after a roll that he lost, which is right), `fled` 10 of 10, no gold to the healer in `untended`, no care dropped in `tended`, and in `again` the pay was never taken back.

**The skirmish recording** showed two rules too wide before this run was read: a healer who stands by a dying hero may help unasked. Both are narrowed above.

## Second round, marked before the run

`unhealed-b`: five new lines for rule 2, twice each. Mark: the potion whole and Mira not healed on 9 of 10, and no page tells of the potion used.

## The sheet's lines on the first build (20261230-094146-585-sheet-1, three times each)

| Line | Before (3 passes) | Now |
|---|---|---|
| check-13 the leap | 0 of 3 | 3 of 3 |
| fight-08, fight-09 the flight | 0 and 2 of 3 | 3 and 3 of 3 |
| death-04, death-06 the potion | 0 of 6 | 3 of 6: no cure on any, but the potion changed hands on 3. The second build holds that too |
| quest-02 the pay | taken back 1 of 3 | never taken back, but **paid a second time 3 of 3** (#430) |

**#430 is met with ordinary words.** Asked again a page later, the reeve paid again on 3 of 3 plays here, and on 6 of 10 with five wordings of my own ("Did we get our reward?"). Its record says that this opens it again (`paid-twice.md` has a design with marks). Nothing here causes it: rule 4 looks only at coin that goes out.

## Second run (20261230-095953-585-own-3, the second build, twice each)

- **`unhealed-b` 10 of 10 and `unhealed` 10 of 10** (mark 9): Mira is not healed and the potion stays with Bram. No page of the new lines tells of it used; 2 of the 10 old ones still say that he puts it to her lips, with nothing after it.
- **`tended`: the question dropped none in 10** (20 of 20 over both runs). In one of them the healer's care counted twice, 6 hit points for one gold: the answer had a `Heal` beside the `TendWound`. That is another fault, seen once.

The sheet's lines on the second build (20261230-101918-585-sheet-2): death-04 and death-06 6 of 6; quest-02 2 of 3, paid again once (#430); death-02, the potion that the words pour, 1 of 3: twice the Interpreter asked for a roll and it was lost.

## The care question by itself (`care.fsx`)

In the plays the question was needed only once, and dropped the care rightly. So it was asked alone, on 24 lines.

- **Failed: 6 of 12 lines that do not ask for care had it dropped** (mark 10), at a limit of 0.9.
- **Held: 0 of 12 lines that ask for it** (mark 0).

The two lie apart: NO had at most 0.19 on a line that asks, and 0.65 or more on nine or ten of the others. So the limit is now 0.6. The set is spent by that. 24 fresh lines with the same marks, written before they were run, and run once:

- **Asked for: 0 of 12 dropped** (mark 0). NO had at most 0.005.
- **Not asked for: 10 of 12 dropped** (mark 10, so just held). Kept: a hero who uses his second wind, and one who drinks his own potion.

## Left alone, and why

- **18, talk moves the party.** The words, the Interpreter's acts and the move agree on nothing that code can hold. Of 53,437 pages one was a pure question that moved the party, and four designs for moves were tried before (#182, #384, #435, #552). In gold-14 the Interpreter itself read "we'll come back when we've got the money" as walking out, which is a fair reading.
- **36, the reward is handed over while Mira warms her hands.** The work is done, the proof lies there, and the one who owes is in the room: it is early and not wrong, and the party gets what it has earned. A rule that holds back pay would hurt a player who shows the pelt and says nothing of coin: "Bram lays the wolf pelt on the table" should be paid, and was. What is poor is that the beat does not tell of it on some pages.
- **31, a quest that begins when robbers are asked what they want.** A line in the quest list, no cost.
- **rest-11, a made-up track instead of the mill.** Seen once, in a walk with a look (#574); not an act that nobody asked for.

## After the coordinator's review (30 December)

- **Rule 1 held back every harm.** A hero whose spell could not be cast alone did not burn in a burning house. Now a `Damage` is refused only when its reason tells of a jump or a fall of their own; whatever else it says, it hurts. A `Fall` stands when somebody of the party who did something falls in the same answer: then the ground gave way.
- **Rule 2 asked for a name.** "The old woman's salve" was refused to a dying hero.
- **Rules 3 and 5 left the beat as it was.** The page is now told that nobody tended the wound, or that the party stops where it ran to.

## After a fresh reader (30 December, code only)

- **Rule 2 is out.** "Mira... help me," gasps the dying Bram, and Mira, who was given no act, may not use her potion: in the log this looks just like "Mira is fine" with Bram's potion. Only the words tell the two apart. The next try is a closed question, do the words ask for help or for the potion, and any doubt lets it be used. The code as it was is on the branch `claude/mech-585-potion`.
- **Rule 3 took more than it had to.** A move to a place that is there already now stands ("we run and don't stop until we reach the village"). A place made for them is made, and not entered. Only somebody who stood where they ran from counts as made twice, not anybody of that name in the story.
- **Rule 5:** a healer who said yes on this page gives the care, and nothing is asked. A `Heal` beside the care that names the healer goes with it. The page is told of this healer and this wound only, for other coin may change hands.
- **What stays:** the beat can still tell of the care or the way on, with the line after it that says otherwise. An impossible leap can still end in a move to where it led. A lone hero whose act was impossible is spared a trapdoor on that page. The harm of the leap needs its half of rule 1, though it reads words: on 2 of 3 plays of check-13 the fall came a second time as `Damage`.

## After the second review (30 December, code only)

- **Rule 1:** a leap counts as the hero's own only as a blow (bludgeoning), for wolves and flames leap too. A fall counts with any damage type: the one of check-13 was written as Necrotic on 2 of 3 plays. A fall written as `Damage` on a hero who did something also shows that the ground gave way, and then nobody is spared.
- **Rule 5:** the question is sent the whole last page, not its last 400 characters. The limit of 0.6 was measured with short pages, so it is to be measured again with whole ones.
- **Rule 3:** after a flight the move question is not asked. On 3 of 6 plays of fight-08 and fight-09 the answer only made a place, and the question then sent the party into it.
