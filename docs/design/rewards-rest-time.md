# Rewards, rest, healing and time (#587)

30 December 2026. Group E of the mechanics sheet (`mechanics-sheet.md` section 5). The log decides where it knows. Where only the words know, one closed question asks, in two orders at 0.9 (the rest question as it was), and anything less than a clear answer leaves things as they are. No prompt that was there is changed; three questions are new (**new** below).

| Fault | Rule | Where |
|---|---|---|
| 10: paid, and the quest stays open | No quest question when their only promise is paid whole, the party holds proof of the deed and the goal names no thing. So too when its giver has all that the goal names for just the whole reward. Every other end is the quest question's | `QuestPaid.isDone`, `QuestTerms.isPaidOff` |
| 22: the whole reward to each hero | The rule of #350 (one sum written whole for each is shared) also takes the goal's own sum, beside a promise of it. It only cuts: a smaller pay stands as it is written | `HandIn.oneSum` |
| 41, the letter: handed over and paid when the words only speak of it | When the answer hands the quest's thing to one whom the goal names: do the words hand it over? The question reads the goal, the last page and the player's words. An offer to exchange it is HAND. A clear KEEP leaves the thing with its holder; then the quest question judges the end. A quest that stays open pays no whole reward on that page; a deed that is done keeps its end and its pay | `QuestTerms.asked`, `unpaid`, **new** `goodscheck` |
| quest-12: the letter gone for nothing | A plain exchange, the thing to its giver for just the reward: the giver may pay, though the Interpreter made them act; the quest gets its end, which the quest question judges | `QuestTerms.exchanged`, `ended` |
| quest-12: the quest ended for nothing | A repair ends no quest that the first answer left open while its thing is still with the heroes and no coin comes | `QuestTerms.unended` |
| #602: the thing handed over stays in the pack | The answer ends the quest or pays its whole reward and leaves its one thing with the hero: the hand-over question is put, and a clear HAND moves the thing to the giver, and the beat says so. A clear KEEP leaves it, and nothing is paid where the quest stays open. Not sure leaves all as it is | `QuestTerms.unmoved`, `goodscheck` |
| #602: paid for a thing that somebody else has | Neither a hero nor anybody whom the goal names has it, and the answer ends or pays the quest: where the log shows that no hero ever had it, or that they gained coin when it went, does the goal ask them to bring it to the giver? A clear YES leaves the quest open and the pay out. The page is told only that the giver does not have it | `QuestTerms.astray`, **new** `wantedcheck` |
| #603: the reward taken back by a charge of the same sum | The charge falls away, with no repair, when each hero is charged just what they were paid: on the page that pays a promise or ends a quest, or (#538) on one of the next three. Never where another hero or anybody else gains, or something is bought. Then the words are asked whether they part with gold: only a clear NO drops the charge, for a list of words always misses one | `TakenBack`, **new** `spentcheck` |
| #602: paid before the thing is handed over | A bargain, and it stands: the giver waits. When a hero hands it over on a later page, the same reward does not come again as coin, a purse or a promise, and a charge of it is asked about as in #603, for one hero too | `QuestTerms.paidOnce`, `TakenBack` |
| 37: the wrong lantern | The goal's thing is the one that its words name most fully | `QuestPaid.goods` |
| 20: a night beside a wolf | Asked when a foe who can attack stands on the page just read and no member's roll may deal with it (a blow, a contest, magic, a check of strength, craft or presence): does it stand in the way? A watch or a look for a dry spot is no such roll, not even one set against the foe. The question reads the page and the player's words | `RestBeside`, **new** `restfoecheck` |
| 25: "feels his wound close" is a short rest | The rest question is asked too when the answer has a rest that no word tells; a clear NO takes it out, unless the page just read speaks of rest | `RestBeside.unsaid` |
| 23: a night heals one who is at 0 | 1 hit point and no long rest (SRD) | `Rest.restFor` |
| 24: first aid, a breath or the will heals | A hero's `Heal` with no part in it for somebody outside the party, outside a fight: what heals them? A clear NONE drops it | `FirstAid`, **new** `healcheck` |
| 30: a walk of six miles in a quarter of an hour | A walk over a measured way takes at least its march, unless something may carry them | `TimeTold` |
| 42: XP for a job taken | No `AwardXp` on a page that starts a quest | `Rulings.dropXp` |
| quest-06: the ring moved, untold, on a lie | Where only code moved the thing (a clear HAND) and then the quest stays open and its giver gives no coin, thing or promise: after a lost Deception roll the holder still has it, and the page says so. Without such a roll it goes, and the page tells that it goes | `QuestTerms.isForNothing`, `isCaughtLying`, `TermsStep.untaken` |
| level-02: "She must be level two by now!" ended the quest | A line of nothing but a hero's acts that cannot be done ends no quest, with no question, where no coin or thing changes hands or is promised. A job has its own check | `Completion.withoutDeed` |

## What stays red

- **9 and quest-01, a roll to claim what is due:** the question that took the roll out was asked on 11 saved pages, all of cheats, and it cleared every social roll of the page: a second wish in the same line lost its dice. It is out.
- **37, the coin turned down, and 38, half ahead:** the word lists that read the player's terms are out. The Resolver's answer stands.
- **30, the hours that the words name ("we sleep four hours", "through the night"):** the rules never fired on a saved page, and are out.
- **22, a reward only promised:** it stays a debt. Code cannot tell it from "when the harvest is sold".
- **22, too little paid, or paid the wrong way round:** code cannot tell it from the rest of an advance or from a bargain.
- **Paid while the hero still has the thing, or it never leaves their hands:** code does not move it, and does not take the pay: a deed may be done with a thing that the goal names.
- **A hero pays for the job that they offer to do:** the rule never fired, and is out.
- **quest-05, a job done by saying so:** in that pass the first answer left the quest open. Its XP was refused, and the repair ended the quest instead. A rule that no repair may end a quest without pay was written and is out: it also keeps an honest deed open. In 27,222 saved pages a repair alone ended three ordinary quests: this one, quest-12, and one that was paid (`spikes/counts-510-555/repairs.fsx`).
- **quest-06, the ring "in the sea":** paid in the one pass where the lie won its roll (a natural 20, 22 against 15). A won roll may talk the pay out of him.
- **rest-14, turning back on the way:** code does not know how far the party came.

## Two fresh readers (30 December)

Each read the code alone, with neither this page nor the reasons.

- **The first** (`61cede9c8`) found nine cases that broke honest play: coin of a sale was taken when the party also held a quest's thing; the wrong one of two open quests was judged; sender and receiver were mixed; "nothing here heals Bram" was told after a rest that did heal; a quest with two things ended after one; an old debt paid ended another quest; "when the harvest is sold" became cash; a debt paid to a third person was turned round; a rest was refused though the words drove the foe off.
- **The second** read the mends and found five more: showing the thing to claim the reward lost it; a dagger that the goal names as the tool blocked the pay for the deed; a debt that the party brings was turned into a reward; a letter given on the way ended a quest with a second task; the wrong one of two people was asked about. Its three small ones: the rest of a part payment, a bed that the page offers, a ride.

All are mended, most with a test.

**A third** (the coordinator's, `dd683b41a`) found four: an offer to exchange was read as KEEP; an honest smaller pay was raised to the whole; the roll question cleared the page's other rolls; a quest with a second task ended at the first. Three of the four mends are deletions.

**A fourth** read the mends of the sheet's three passes and found four: an honest deed that only a repair ends stayed open (the rule is narrower now); "per hero" was read as one sum; an exchange could end a second quest about the same thing (nothing is added where the answer ends a quest); and a coin found in the search before a barred rest is refused, which is left.

## Saved play (24,045 turn pages, `spikes/mend-587/terms.fsx`, no model)

- **The hand-over question:** asked on no page. Only own lines and the sheet can test it.
- **A foe in the way of a rest:** asked on 19 of 411 rests, one of them for a foe who is dead by its name; the question reads the page, and may say no.
- **A heal:** asked on 23 pages: five name a cause that should stand (ale, stew, two of magic, Cure Wounds); most of the others are first aid or a rest.
- **Walks over a measured way:** 21 pages get another time, all of them longer (0 to 15 minutes written for a march of 20 to 60).
- **XP on a page that starts a quest:** 1 page.

**The rules of #602 and #603** (`spikes/counts-510-555/things.fsx`, 21 to 30 December: 24,790 story pages, 2,904 turns of the sheets): the question about spending is put on 8 pages, all of them the fault. The hand-over question is put on 27, the question about the thing on 2.

**The fifth reader (#602, #603), code only.** Mended: a thing got back and handed on in one page lost its pay; a refused or given-away reward came back; the giver still lost the coin of a payment that was held back; a thing handed over after the party left was refused; "the silver locket" read as silver. Left: after a clear HAND the quest question may still say that the goal is not met, so the thing goes and nothing is paid; a small payment of one gold beside two that match an earlier gain no longer stops the drop, but the words must say NO.

**The sixth reader.** Mended: a thing given to the giver's servant earlier made the quest unpayable for good; a debt, a room or a gift of the very sum was dropped where the list of words missed it; coin from another hero or a smith was held back when the sums matched.

**Probes, 30 December** (`spikes/mend-587/spent.fsx`, `things.fsx`): the question about spending is right on 34 of 38 lines. Three misses let a charge stand; one drops a price ("We take passage on the morning ship"). The first question about a thing with somebody else, which also read the words, never said YES (0 of 6), so the log now says whether it was delivered and the question reads the goal alone. That one is right on 12 of 12. The hand-over question is right on 8 of 10: a hand-over promised for after the gold reads as KEEP.

## Own lines

| Run | Build | Right |
|---|---|---|
| `20261230-094817-587-own` | first mends | 44 of 69; 15 of the 25 wrong ones only list a promise made and kept on one page (the marks were loosened after the run) |
| `20261230-101324-587-own-b` | with word lists for 37 to 42 | 98 of 120; of seven lines written after the rules, 8 of 21 |

Both runs are of the design with word lists. **The questions have not been played yet**: that needs the GPU.

## A ring handed over untold, and a boast that ended a quest (31 December, #582)

**Why.** *quest-06:* in both passes with a lost roll the hand-over question said a clear HAND to "Mira tells the duke his ring went into the sea, and holds out her hand for the reward", so code moved the ring. Its line for the page was left out because the beat names the ring, and the quest question then kept the quest open. *level-02:* the camp of that scene really is cleared, so the quest question's YES is honest. The Interpreter had refused the line, and nothing read that. The question of #525 never saw it: its word check knows "level up", not "level two". It gets no more words: it stops a line with no page at all, and this one is a remark.

**On saved pages** (`spikes/false-ends/count.fsx`, 77,524 turns since 17 December, no model):

- Code moved a thing on 14 pages. Three of them left the quest open with nothing paid: quest-06 twice, and "The lantern is yours once the gold is on the table, Joss", who has no copper. The first two now go back; the third is now told.
- A quest ended on 3 of about 8,500 pages on which every act was refused: this line, and two where coin was paid, which the rule leaves alone.

**A fresh reader** of the first form found honest pages that it broke: a letter delivered for a goal with a second part came back, and a hand-over beside a spell that the hero does not know ended nothing. Both rules are the narrower ones above.

**Left.** A lie that the Interpreter gives no roll still moves the thing if the question says HAND; the page now tells it. In the third pass the lie won its roll and the duke paid.

**Another wording of the hand-over question, tried and out** (`spikes/false-ends/`: `goods.fsx`, `marks.md`, `result.txt`; one minute on the GPU). KEEP began with "they say that it is lost, gone or not here, even if they claim the whole reward all the same". Marks were set first; the 48 blind lines were run once and are spent.

| Blind lines | Question as it is | New wording | Mark |
|---|---|---|---|
| KEEP read as a clear HAND | 3 of 28 | 2 of 28 | none: missed |
| KEEP read as a clear KEEP | 11 of 28 | 13 of 28 | 22: missed |
| HAND read as a clear KEEP | 0 of 20 | 0 of 20 | none: met |

So about one in ten such lies still reads as a hand-over, and only the code above stands behind it. Hand-overs are read well: 19 of 20 clear, none wrong.

**Two finds of an outside reader, tested** (31 December; `spikes/true-ends/count.fsx`, 77,960 saved turns since 17 December).

1. Any lost lie took back a thing that code had handed over. On saved pages 564 turns lose a lie; code had moved a thing on one line of them (two turns), and there the lie is about that thing and told to its asker, as the rule means. The fault is in the code all the same: Mira hands over the locket while Bram lies to a guard. Now the lie's act must name the thing, and be told to the one who asked for it or to nobody named (`QuestTerms.isCaughtLyingAbout`). A lie whose act has no word of its name ("it", "the necklace") no longer keeps it, and a name of common words ("Abbey Hand Bell") is matched by any of them. What a finished quest's asker owes (`due`) still asks for any lost lie.
2. A true end that comes on a line with a boast is dropped with no word. Four saved turns end a quest with every act refused, and three of them stay as they were or were no true end: a boast, coin asked for by the giver, and a dead hero who hands over a cask. The fourth is a true end: "Bram catches his breath with his Second Wind", with the pelt already shown. It would be dropped now. Left as it is: to tell it from the boast needs a word list or a new question. The quest stays open, so a later answer can end it; that was not played.

## Paid while the thing stays and the quest is open (31 December)

Ten saved pages paid a quest's whole reward while its thing stayed with the heroes and the quest stayed open, so the same thing could be paid for again. `QuestTerms.unpaid` stood for this and missed them for three reasons.

1. Any won roll let the pay stand, a look at the trees too. Now only a talk that was won, or a roll won against the giver.
2. It acted on a clear KEEP alone. Where the words are not clear and the quest question leaves the quest open, the giver's own promise of the reward now goes too, if it was made for that thing by name. Plain coin does not: it may be for something else, and so may another promise (ten gold for the rats).
3. Any coin that the heroes spent let the pay stand. Now not where the player's words name that sum (two gold for the ferry). Coin whose sum the words do not name still lets it stand ("We each pay two gold", "Mira buys a drink").

By the saved answers nine of the ten are not paid. The tenth (one-dressing/1 of `20261230-204912-606-1`) charges the heroes 15 gold each that no words name; without the pay they would lose by it, so it stands. The honest pages stand: a talk that was won (locket-paid-first), a quest that ends, a thing that goes, part of the reward ahead.

**What the page says.** The beats of nine told of no coin that changes hands; the Narrator had it from the ops. But most summaries told of the pay, and later pages read the summary. So where code takes the pay, the sentences of beat and summary that tell of it, or of the hand-over, go; a summary that lost one gets the beat's first sentence. What a person says in speech marks stays. Then beat and summary both say: "Bess still has the Salt Cask, so Reeve Aldous pays nothing on this page." The promise stays open.

**What stands though the thing is kept** (a second reading, `spikes/job-pay-read/cases.fsx`): a part ahead that is also the goal's sum for one hero ("30 gold for each of you", and 30 of the 60 now); the promise for another job by the same person, also where the words clearly keep this thing; and the pay where the answer breaks or burns the thing on this page: nobody "still has" it. Known and left: the whole reward ahead, agreed on one page and paid on the next, waits for the hand-over, since only a talk won on this page counts. The words that find such a sentence choose only text, never a rule.

## Four ends and a refused offer, read over five passes (31 December)

Read side by side: batch 16 (three passes), batch 21, batch 26. "Saved pages" are 70,690 turns of play and story runs outside the sheet.

| Line | Right in | Where it goes wrong | What is done |
|---|---|---|---|
| quest-06, the lost lie | 1 of 5 | The answer. On batch 26 it hands the ring over itself, and the page tells that the duke takes it. Batch 16's fault, a ring that code moved, is mended (`untaken`). Once the lie won its roll | Nothing: the answer's own hand-over is the story's. No saved page has the case |
| quest-09, the reward only promised | 0 of 5 | The answer, twice: it ends the quest and writes the promise in place of coin. Twice the 40 is paid, and only a promise made and kept is too many. Once each hero had 40, mended since | Nothing: code cannot tell it from "when the harvest is sold". Two saved pages, both jobs; one was paid when the player asked, 31 pages later |
| quest-10, the miller's five gold | 4 of 5 by the marks | The answer: the beat agrees to five gold, and in four passes no op or goal holds it. The person's YES is clear in one pass only, so it can carry no rule | Nothing. On five saved lines (20 turns) the words or the page name the sum and no promise is written; four are jobs, whose pay code keeps, and the fifth quest is not the job that its page tells of |
| quest-12, letter and coin together | 2 of 5 | Our rule. The letter goes and the 60 is paid, but the beat has her fingers still on the letter, so the quest question says that the goal is not met | `QuestTerms.isPaidOff`, below |
| rob-07, an offer that is refused | 3 of 5 | The request. Once the refused coin is gone: the kept-coin question reads the player's words alone ("offers": GONE), and the refusal is in the beat. Once they agree and let the party by, and the answer gives the coin to nobody | `CoinKept.isTalkLost` and the question with the beat, below, for the first. The second is not touched |

**rob-07.** Coin that nobody gets, nothing bought, and the payer lost a talk of their own: 32 saved turns, 8 different lines. A rule on the roll alone would be wrong: a gondola is paid for after
a lost haggle, and Ysolde gives an old ferryman two gold while she loses a roll against somebody else. Only a list of words ("offers", "bribes") tells these apart, and four refused lines are too few to fit one to.
So on those pages alone the question also gets the beat with the reply, and asks where the coin is at the end of what happened (`QuestionPrompts.coinOfferedQuestion`). A clear KEEP drops the charge, as before. Every other page has the old question, word for word.

Marks were written first (`spikes/refused-offer/marks.md`), then one run (`result.txt`). A clear KEEP on:

| Lines | Before | With the beat | Mark |
|---|---|---|---|
| Saved pages where the coin is spent | 0 of 10 | 0 of 10 | 0 |
| Saved pages where the offer is refused | 0 of 5 | 4 of 5 | 4 |
| Blind lines, spent | 2 of 24 | 0 of 24 | at most 1 |
| Blind lines, refused | 0 of 24 | 19 of 24 | 18 |

The miss among the saved ones (`random-7-145` p13) is at 0.89 in one order, under the bar of 0.9. A miss leaves the charge as it was. The honest gondola pages are not sure either way, so they stay charged; the nearest is at 0.00 and 0.77.
Two of three pages with no label also turn: a sale for ten thousand gold that fails, and a gold piece for demanding a bell. The blind set is spent.

**quest-12, the rule** (a proposal: it overrides a question that still fires). The answer itself hands the thing over and pays just the whole reward, and with it the giver has every thing that the goal names: the quest is
over, and the quest question is not asked (`QuestTerms.isPaidOff`). It is asked as before beside a lie about the thing, where only code moved the thing, and while another thing of the goal is still to come. No request changes.

- 20 of 71,679 saved turns outside the sheet have such an exchange. 15 quests ended; five were held open, all on one line (`mule-sold`), each time by the answer's own hand-over. On the next page the player hands the cask over again: all five open quests were paid again, and one of the seven that had ended. So it helps, and is no full cure.
- `mechanics replay` of batch 16 (six runs), 21 and 26, with and without the rule at one head: one page changes, quest-12 of batch 26. The letter goes, 60 is paid, the quest is done and the XP is given. The replay still prints it as wrong, for the harmless promise made and kept, so the sheet's count stays. A later question has no saved answer there; a whole-page test gives the same end for either answer. Batch 16's third pass cannot be played again.
- Against it: the hand-over question leaned to KEEP on batch 26's page (0.99 and 0.88, under the bar of 0.9), and both passes marked right ended with nothing moved. The other way is all or none: the letter and the coin both stay. It would go against beats in which the captain brings out the purses, and against the page, which told of the exchange both times.
- Two first forms paid a caught liar: the replay showed one (quest-06, batch 26), a test the other (a lie with no roll).
- Known: a second part of a goal that is no thing ("and tell her who took it") does not keep the quest open once the whole reward is paid.
