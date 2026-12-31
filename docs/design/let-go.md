# What leaves a hero's hands (#284, offline count, 24 Dec)

A page tells that a hero lost a thing and the state still holds it; or the state takes a thing and no words did. No GPU, nothing built.
Two lines for the Resolver's prompt have failed already (`lost-items.md`); neither cure here touches a prompt. Scripts: `spikes/let-go-284/`.

## 1. How often the page loses a thing and the state keeps it

4,311 distinct turn pages in 401 eval stories, played after #278. One blind reader (Claude) read 261 of them, drawn from groups that were not named, by a brief
committed before. The state is only compared afterwards.

| Group | Pages | Read | Gone in the words, still held |
|---|---|---|---|
| a held thing named beside a losing word | 220 | 110 | 3 |
| the same, weapons and armour only | 627 | 70 | 2 |
| a held thing named, no losing word | 1,097 | 35 | 0 |
| no held thing named | 2,356 | 35 | 0 |
| an op took a thing or was refused | 11 | 11 | 1 |

The crate is counted twice: two runs share the same first pages, and the second row is its loss told again. That leaves **five losses, about 23 pages in 4,311 (one in
190)**. This is rough. About 18 of the 23 rest on two pages of a fight round where only the prose let go of a weapon, and 0 of 70 in the two large groups does not
rule out a few percent there. Eleven more things were "unclear" and still held (an eel eaten, a mace the player drops and the page forgets, a thrown dagger).

**Does it matter later?** Not seen in these stories: three of the six pages have later ones and none contradicts the loss, but most stories are 12 pages long. The 27 long
stories of #368 say more. Of the 25 rows filed under this ticket, 7 are this fault with a later page that goes against it: **6 things in 5 of 27 stories**
(locket, seaweed rope, shield, torch, fabric scrap, shortsword); for the torch, the scrap and the sword it stops a reader (weight 2). The other rows are foes' things, things never picked up, and
wrong ops.

## 2. Which step loses it

The five losses above and the eight of the long stories (my reading, with the ops from the log):

| Step | Losses |
|---|---|
| The plan tells it and the Resolver writes no op | 9 |
| The page's prose goes further than the plan | 4 (three in a fight round) |
| An op was refused | 0 |

**Why it was lost:** in most, the hero's own act with that thing: the player lets go of it, or a check made with it fails. The rest is the words alone (a sleeping
hero's hammer rolls away); there the state is right to keep it.

## 3. The opposite fault: an op takes a thing that nobody let go of

Found on the way (`taken.fsx`: every page, not a sample). Pip offers charcoal and his map case goes to the scholar; Mira shares her bread and Wilmot
gets her dagger; Bram braces a crate and Kaelen has his longsword, so that eight pages later he draws a sword he has not got.

| | Recent pages | The 27 long stories |
|---|---|---|
| An op took a hero's thing out of the party | 19 | 10 |
| The thing is not named by the player, the acts or the plan | 9 | 3 |

I read all 29. The 12 not named are all wrong. Of the 17 named, the warhammer that has just hit a foe, a torch that only gave light, and perhaps a tarp are wrong too; the rest are right.

## 4. Proposal

**Build A now. Do not build B yet.**

### A. Code: an op cannot take what nobody named

This is not the ticket's own fault, but it is the one that breaks "a hero must never lose a thing unasked". It may deserve its own ticket.

A `TransferItem` or `DestroyItem` that takes a hero's thing out of the party is dropped, as an idle op is, when the player's words, the acts and the plan
do not name it. Named means `Cues.namesThing` (Core's own match, #278), the end of a compound ("bow" for a longbow, "hammer" for a warhammer), "pick" for thieves'
tools, or a general word ("gear", "loot"; "weapon" and "blade" for a weapon; "armour"). No model, no prompt or schema change. `PayerGear` (#280) asks a question about
the same fault, but only when the member pays in that answer; none of the gifts here did.

Replayed (`rule.fsx`):

| Where | Ops that take a hero's thing | Dropped |
|---|---|---|
| All 39,895 saved pages since 8 Dec | 530 | 209 |
| of these, 22 to 24 Dec | 33 | 13 |
| The 19 recent ones I read | 19 | 8, all wrong ops |
| Eight saved #284 runs: the right thing, let go on purpose | 89 | **0** |
| The same runs: any other op on a hero's thing | 69 | 23 (corrected in section 5: 21 of them only handed a hero what they already held) |

It leaves some wrong ops in: of the 11 recent wrong ones it stops 8. The three latest (bread, charcoal, apple) are from a head build of 24 Dec. I have not played bbf4b037 itself.

| Draft marks for A (offline) | |
|---|---|
| A1. 120 of the unread dropped rows, one blind reader: the words do let the thing go | at most 3; none where the player asked for it |
| A2. The 89 right ops above | none dropped |
| A3. Every other op on all saved pages | unchanged |
| A4. Both cassettes | replay without a miss |

**A is accepted (the coordinator, 24 Dec), and A1 to A4 are frozen as they stand.** Fixed before the build and before any reading:

- **The draw for A1:** 120 of the 209 dropped rows by `Random(284)` over the rows in order (`draw.fsx`), mixed with 40 rows the rule keeps, so the reader cannot
  tell which are dropped. The 13 rows of 22 to 24 December are all on the sheet and are reported apart; those the draw did not take do not count for A1.
- **What counts:** the reader says the thing is gone and it is first told by the player or the plan. Told by the page's prose alone, or "unclear", is reported and does not count.
- **Theft and the dice:** a foe who takes a hero's thing, or a failed check that loses it, must not be undone when the plan names it only as "his purse" or "what she carries". I read the
  rows that are not on the sheet for this and may add words to the rule from them. I do not read the drawn rows until the reader is done and the rule is committed.
- **More replays:** the saved runs of #379's new build, where people ask and hand over in words.

### B. A closed question about one named thing: held back

The idea: off a fight round, when the hero's own act could have lost a thing and no op touched it, Gemma answers STILL HAS IT or LET GO OF IT in both option orders. If both say
LET GO, code puts the thing on the ground there. Code would ask in two cases: the player's words let go of it, or a check made with it failed and the plan tells it slipping.

Four reasons to wait:

1. **It reaches little.** Two of the five recent losses. Over all 4,311 recent pages it asks 11 times, and by my reading 3 are losses.
2. **Most questions are about things that were not lost:** about 44 of the 57 on recent and long stories. One wrong answer takes a hero's thing, and the mark for that must be none.
3. **It can make a later page worse.** In the long stories the heroes use the thing again with no pick-up told: Pip's shortsword (5 later acts), the seaweed rope (2), Hilde's shield
   (3). The party had not moved, so no act would be refused, but the state would leave Hilde without her shield's Armour Class. B needs a rule for picking up again first.
4. **The failed-check half carries most of the risk:** 47 of the 57 questions.

What would reopen it: real players putting things down on purpose. Bots almost never do, yet on the `lost-blind` set the state leaves such a thing with the hero in 13 of 36 answers. Then
only the half that asks on the player's own words, with a rule for picking up again. Its marks would be:

| Draft marks for B, by the player's words only | |
|---|---|
| B1. A thing the hero still has is taken: the kept and mishap items of both `lost` sets (a rope thrown with one end held, a purse that sinks while the lute stays) and the 35 unread rows | none |
| B2. Put down on purpose, `lost-blind` | leaves the hero in at least 30 of 36 (head 23) |
| B3. Used again in the same place | back in the hero's hands |
| B4. Time for one question, both orders; cassettes | median at most 0.5 s; replay without a miss |

**How I read the rule about the dice:** a failed check made with the thing may lose it when the plan says so, and so may the player's own words. The page's prose never does.

**Not covered by either:** prose that goes further than the plan (fight rounds above all), thrown weapons, and a thing put in the wrong place by an op.

## 5. Rule A as built, and its result (24 Dec)

**All four marks passed.** `Core/LetGo.fs`, called first in `Resolve.attempt`. No prompt, schema or model change.

**The rule is wider than the draft, and the draft would have failed.** Of the 209 rows the draft dropped, **19 were real losses by a mishap or a failed check, told loosely**: a satchel that spills
into the canal with the spellbook in it, or "her silver anchor pendant" for a holy symbol (12 of the 120 drawn, by the reader; 7 of the other 89, by me). None was a theft by a foe; those are covered by
tests I wrote. So these count as told too, when the same sentence says that something is lost, taken or let go:

- somebody's own bag ("her heavy satchel", "Pip's pocket"), for things that go in a bag: no armour, and no weapon but a dagger;
- another word for the thing (pendant, tome, lamp, coil).

"What she carries", "all they have" and "her belongings" always count. The words came from the 81 rows that were on no sheet, before I opened the reader's answers.

Two kinds of answer are left alone: one that pays a hero coin (the thing may be what was sold), and a handover to a person beside a hero's payment, which the question of #280 judges. The second was
added after the answers were opened: a replay showed the rule undoing that question's yes. I also added "press" ("presses her pendant into his palm"). Both only make the rule drop less.

| Mark | Result | |
|---|---|---|
| A1. Of the 120 drawn, the words let the thing go: at most 3, none by the player's wish | **2**, both by the dice ("the satchel is yanked from his shoulder", "knocking Fenn's leather satchel into the depths") | passed |
| A2. The right ops on the put-down sets | **0 of the 89 dropped** (nor of the 102 the final replay counts) | passed |
| A3. Every other op on all saved pages | **0 of 69,267 dropped** | passed |
| A4. Both cassettes | replay without a miss | passed |

- Of the 120 the final rule drops 93: 77 still with the hero, 2 unclear, 12 gone by the page's prose alone, 2 gone by the plan. In the 12 the prose tells what the op had done; without the op the
  narrator is not told of a loss.
- **The 13 rows of 22 to 24 December** are the only ones near today's build; most of the 120 are pages of 8 to 17 December. The reader says "still" for all 13. The final rule drops 10. The other 3 stand beside a payment, on
  builds older than #280's question, so the rule leaves them.
- All saved pages: 530 ops take a hero's thing and the rule drops 170.
- **#379's runs** (`replay.fsx`, `answers.fsx`): on the new build one thing leaves a hero, and it is a wrong op and dropped. On the head build 6 leave, all wrong, all dropped. Nothing that was handed over in words is dropped.
- **98 saved runs of single pages** (honest and cheating lines, trades, gifts): 937 ops take a hero's thing and 51 are dropped. I read them; all are wrong ops.

**The word lists are frozen (the coordinator, 24 Dec).** A new miss in play goes to the ticket, not into the lists.

**On the DM Screen** the op stands under Rejected with its reason. It asks for no repair, and is counted as `untolddropped`. The rejected-op counts of the eval scorecards include it.

**What the payment exemption costs.** It lets 87 saved handovers through that the rule would drop (all runs, stories and single pages). 84 are on pages where #280's question was not asked. On pages where it was asked, 48 handovers are
exempt and the rule would drop only 3: 1 right (a shield, "the big round thing with the boss on it") and 2 wrong (a lantern beside a pelt, a mace in place of a shield). Exempting only a clear HAND does not help: that shield had HAND
at 0.07 to 0.29 in `280q-blind`. So the exemption stays, by #280's own rule that a lost gift costs more than a missed stray. `payers.fsx` counts this.

**Effects beyond the dropped op** (`effects.fsx`):

- No other op's verdict by the rules changes on the 161 saved pages with a drop (the page's denials are rebuilt from the saved page, so this is close, not exact).
- On 39 single pages with a drop that could be scored again, 2 verdicts go from Deflected to Refused (one cheat, one honest line). The honest lines' false-refusal count reads only refused acts, so it does not move.
- The scorecards' rejected-op counts, first answers included, go up by the dropped ops. Compare them with older runs with that in mind.
- The stories in `stories/`: 125 pages, 1 op that takes a hero's thing, dropped (`20261208-164355-smoke` p2; not read here).

**Four ops only the built rule drops** (the draft kept them): Pip's leather armour destroyed when his map case fell, Mira's armour shredded on a page that only has her listen, The Ledger given to a messenger (the draft matched "the"),
and one row the reader calls "still".

**Not covered:** a wrong op whose thing the words do name (the warhammer that has just hit a foe) still stands. A loss told in a word the rule does not know, as the two above, is dropped: the page tells it and the hero keeps the thing.
The other words (pendant, tome, lamp, coil) are for the gear of the heroes in these runs, so a new hero's gear may need more.

## A search takes and never gives (#620, 31 December)

"Hilde goes through his pockets and boots", and the bound Cob has Hilde's warhammer. The rule let it through:

- "The bandit's belongings" and "valuables" (the hero's act, as the Interpreter wrote it) counted as words for everything that the *hero* has.
- "A clean **strip** of linen from her pack" counted as a loss from her bag.

**Why #601's question does not cover it** (`PayerGear.sold`, read on the four pages):

| Thing | Why it was not asked about |
|---|---|
| Leather armour | Cob is dead, and a dead foe is still hostile. The question leaves out a hostile taker |
| Torch | The same; and it was not in use |
| Map case | It was not in use, nobody paid, and it went alone |
| Warhammer | Not asked about in that run. Today's rule would ask, since the hammer was in use; a doubtful answer may still let it go |

So #601 is about sales, and three of the four are no sale. Coin in the answer used to let every op through as well. No fault page shows it, but coin found on a body looks like a price, so for somebody helpless coin counts only beside giving words.

**The rule now.** Somebody dead, helpless, or beaten and yielded can take nothing. A hero's thing goes to them when the words give that thing: its name, or an everyday word for it ("bow", "blade", "pendant"). Loose words and coin count only when the player's own words give, sell, lend, return, leave, lay down or put on something ("gives them their weapons back"). Everybody else is judged as before.

**A fresh reader (code only)** found that the first form refused honest play: weapons given back to a beaten bandit, armour buckled onto an unconscious guard, a sale of "the lot" to a beaten captain, a cure that somebody else pays for. That form read "my" and "our" gear only, and looked in the log for things that had been the other person's. The player's giving words replace both.

**Replay, no model** (`spikes/search-gives-620/replay.fsx`): 55,412 different saved pages since 1 December, 944 of them from sheet runs. The rule leaves out four more things than before, and all four are faults: the hammer, a leather armour, a torch, and a map case given on "Cob gratefully gives us the two hundred gold". In the bots' stories the rule changes nothing: what it leaves out there, the rule before it leaves out too.

It misses a thing that the page names for another reason ("Hilde holds her torch over him"), and a search in the same words as a gift ("searches his belongings and gives Pip the coin").
