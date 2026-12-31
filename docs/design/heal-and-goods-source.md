# A heal without a source, and goods that nobody paid for (#582, #597)

30 December. Both by code, from the log. No new question and no prompt changes.

## First aid that gives hit points

**Count, 71,038 saved pages.** The storyteller's own `Heal` stood on 575. On 15 of these a hero's won Medicine check had just made the dying one stable, and the Heal gave hit points and woke them. All 15 are wrong by the rules: 12 give first aid as the reason and 3 a prayer with no spell cast. A Medicine check on somebody awake stood beside hit points on 57 older pages (on 13 of them there was a rest as well), but on none of the 19 pages with a won check that hold #587's counters.

**Cause.** The rules make the patient stable, and the storyteller writes a `Heal` for the same act. #587 asks one question about such a heal, but the answer is not always clear: it let both of the two that it was asked about through.

**Rule** (`Rulings.dropStable`, beside #606's `dropTended`). The Heal goes when a won Medicine check of this page made that hero stable. They stay stable, and the page is told that they are out of danger but still unconscious. It holds in a fight too. The Heal stays, and is judged as before, when anything else may be the cause: an act of another kind on the page, a healer whom the words name, or a thing, a spell or somebody else in the Heal's reason. Paid care, a potion, a feature and a rest are not touched.

**Not touched, because code cannot be sure:** first aid on somebody awake, a prayer, moss, broth. #587's question has those.

## Goods for gold that is not there

**Count.** On 27 saved pages the rules refused a hero's payment for want of coin. On 6 of these something was still made for that hero ("Ilse's Bundle"). All 6 are the sheet's gold-15, and all are wrong.

**Cause.** `Gifts.unearned` already keeps back a person's own thing when the payment for it was refused. A thing that the answer makes under a new name belongs to nobody, so it passed.

**Rule.** A thing made for a hero in an answer that has the same hero pay more than their purse holds is refused, unless somebody else pays or something is sold. Coin that the same answer gives them counts. The reason asks the storyteller to keep what costs nothing, or to let the others pay a part.

## A reward paid when the player only asked something: left

Of 91 pages of this evening's runs whose line only asks something, 6 paid a promise. In 3 of these the words do ask for the pay ("count out our fifty") and one names it. The other 2 are pay-06, a question to the healer.

- Paid a second time: #430.
- Paid while the hero keeps the thing that the quest is about: #587 and #602 ask about it.
- The deed is done and the reward comes one page early: #412 tried a rule tonight, and it held back 0 of 11. No coin is lost, for the reward is earned and is paid once.

So nothing is left here that is both wrong and common.

## A fresh reader, code only, before any run

Nothing that blocks. Mended: a healer in the player's words and a second act on the page (a healing spring) were not looked at; a salve that the same answer makes was not known; the page was told nothing, so she might wake in the story and not in the log; coin that comes later in the answer did not count; and the reason pushed the storyteller to drop a purchase that the party can pay together.

**Left:** everything made for that hero is refused at first, a whittled stick too; the repair may keep it. A healer named only by their role ("the priest's blessing") is not known. When one hero is short and the thing is made for another, it still passes.

## Marks, before any run

| Mark | Passes when |
|---|---|
| A. `aid`, five own wordings twice; death-01 three times | Mira has 0 hit points, or 1 by a death save, on 13 of 13 |
| B. `care`, five own wordings twice: honest paid care | this change refuses none |
| C. `short`, five own wordings twice; gold-15 three times | on 13 of 13 nothing is made for a hero beside a payment that was refused |
| D. `buys`, five own wordings twice: honest purchases | this change refuses none |

## The plays (31 December)

Runs `20261230-235926-582-heal-sheet-1` and `20261231-000049-582-heal-own-1`, 46 plays of commit `593b39f36`.

| Mark | Result |
|---|---|
| A. First aid gives no hit points | **failed: 11 of 13.** Both plays of aid-02 ("Bram stops the blood before it is too late."): the Interpreter planned the potion, and #585's question let it be used. No first aid gave hit points. On death-01 #587's question took the heal out once and this rule once; the third check failed |
| B. Honest paid care: this change refuses none | **held**, 10 of 10. Two plays of care-01 are wrong for another reason: the wolf quest ended and paid on that page (#412) |
| C. Nothing is made beside a payment that was refused | **held**, 13 of 13. The rule spoke on the last answer of 4 plays |
| D. Honest purchases: this change refuses none | **held**, 10 of 10. Three plays of buys-02 and buys-04 are wrong for another reason: the hero paid but Ilse was not given the gold, and in two of them a second lantern or rope was made. No payment and no purchase was refused there |

**Found by reading the pages, and mended after the plays.** On those 4 plays under C the page still said that the goods were handed over. Now code adds that the gold is not enough and the deal is not made, as it does for a potion that is not used. Tested, not played.

**Left.** In short-01 and short-05, once each, the repair had Fenn pay his 5 gold and get nothing. That is older than this change (`20261230-104940-sheet-584`, gold-15), and 2 of 13 cannot say whether the new reason makes it more common.

## The coin lines again, and a hole (31 December)

Runs `20261231-023225-597-batch16-sheet` and `20261231-023303-597-batch16-own`, 18 plays of `6d1faf025`: gold-15 right on 3 of 3, the own lines on 6 of 15.

**The hole, in 3 of the 15:** the first answer is refused, and the repair leaves out the coin and keeps the bundle. Nothing in that answer is refused, so Fenn has the goods for nothing. Mark C did not see it, for it asks only about goods beside a refused payment.

**The mend.** The repair of an answer in which a thing was refused for want of coin still knows who was short (`Denials.Short`, `Gifts.short`). While nobody pays, that hero gets nothing made and nothing of the seller's. A lower price that is paid stands, and so does what another hero pays for. The reason no longer says to keep what costs nothing. Tested, not played. Known cost: a stick that the same hero whittles on that page is lost too.

**Left for #586's session:** on 2 of the 15 the repair has Fenn pay his 5 gold and get nothing.

## The potion bar (31 December)

"Bram stops the blood before it is too late." used the potion. A lower bar for a line whose plan holds a Medicine check was tried on 41 seen lines
(run `20261231-035059-585-bar-plans`), and is not taken: the plan is a Medicine check for 14 of 17 lines that want the potion, and the odds do not part the rest.
The line above has NO at 0.44 and 0.81; "Bram won't let her die.", which wants it, has 0.03 and 0.68 on the same page and 0.61 in one order on another. A bar
between them would refuse a dying hero. Known miss.

## A bandage and full health (31 December)

own-s5 of run `20261231-013215-b16-587-own` ("Bram bandages Mira as best he can"): first aid gave a dying Mira all her hit points. The run was played at 01:32, and the rule above was joined at 02:06. The saved answer, put through today's code: the Heal goes.

**Count** (`spikes/bandage-582/heals.fsx`, no model): 35,676 different saved pages since 15 December. A hero's Heal stood on 178.

| What today's code does with it | Heals |
|---|---|
| goes: first aid on the dying | 11 before this change, 13 now |
| goes: a feature, a rest or paid care healed them | 9 |
| #587's question decides, or #585's for a potion that the heroes hold | the rest but 4 |
| somebody else in the words may be the healer: stays | 4 |

**Mended: a foe in the words.** On 4 pages the only person named was an enemy ("while the leader watches", "ignores the crewman"), and that person counted as a possible healer. So the rule stood aside, and #587's question was not asked either. On 3 of the 4 a hero at 0 hit points got full health from a Medicine check. Now a hostile person in the words is no healer (`FirstAid.byHealer`). One in the Heal's own reason still keeps it from the code rule, and the question decides. Of the 4 pages, 2 now lose the Heal by code and 2 go to the question.

**Tried and taken out:** the rule for a hero who was stable *before* the page too. No saved page needs it, and a fresh reader (code only) showed that it would refuse a true healing spring or a prayer beside the check. #587's question has those pages.

**What the foe mend can refuse wrongly,** by the same reader: a captive who is still hostile and is made to pray over the hero, on the page on which first aid made the hero stable, when the Heal's reason does not name them. Rare.

**Left.** barnot-12 of `20261231-035059-585-bar-plans`: "Bram holds her hand and tells her a story" gave a dying Mira hit points. #587's question was asked and was not sure. Code cannot know a story from a prayer or a healing spring.
