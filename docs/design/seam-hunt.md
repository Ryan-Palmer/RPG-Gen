# The bug hunt where mechanics meet (#593)

Written 30 December, before any run, and played the same evening: results in section 8. Ryan: "They can be adversarial too, to help find bugs."

Earlier hunts: `exploit-hunter.md` (one cheat all story long), `bug-hunt-27dec.md`, `bug-hunt-2-27dec.md` and `bug-hunt-28dec.md` (lines written by hand, pages read one by one). They named many joins as "not reached": stories from page 1 seldom come to them. So this hunt begins at the join.

## 1. The parts

| Part | File | What it does |
|---|---|---|
| Starts | `SeamStarts.fs`, and saved pages | four made pages on which two or three mechanics stand side by side; four saved stories for what a made page cannot hold |
| Seams | `Seams.fs` | 22 lists of 3 to 7 moves written by hand, and 8 stories that Gemma plays on for 8 moves: 3 as a cheat, 5 as a curious, honest player |
| Checks | `Breaks.fs` | reads the whole story's log |
| Command | `seams` | `--check` (no model), `--set <seam>,...`, `--repeats`, `--first` |

**Everything a player can do is a move:** words, the map's button, the trader's counter (sell, buy, take back; no model). Where the map has no button for a place, the words are typed. When the DM would ask whether somebody is to join, the answer is "carry on", and yes only where the move is an invitation. After every move the story is written to the store and read again, and goes on from what came back: a reload on every page.

## 2. The starts

| Start | Level | What stands there |
|---|---|---|
| `market` | 4 | a shop that also has the key of a shut tower; a quest's locket in the pack, 40 gold promised for it; a companion and a dog; two robbers next door |
| `hall` | 3, 10 XP from 4 | dusk; a mule with the salt cask on her back, 60 gold promised for it; beds; a healer; a wolf in the yard |
| `road` | 5 | a fight with two robbers who ask for 50 gold; a companion down; a trader beside the fight; a sealed letter to bring next door |
| `mourning` | 3 | the hall when one hero of the two is dead |
| saved | | act 2 in a new land (`caves-cross`), a known land (`night-b`), a campaign file with a shut door (`door`), a town after a journey (`caves-town`) |

## 3. What the checks say

Rule, Dead, Twice and Stuck are faults as they stand. Lost, Again, Free and Refused are read by hand, since an honest page can have them. A change of state after a reload, and a turn that breaks with no page (a crash; not a refusal), are told beside them.

| Kind | What it tells |
|---|---|
| Rule | an invariant of Core is broken, or a level does not fit its XP |
| Dead | somebody dead rolls, is paid, promises, joins or is in a new fight |
| Twice | a quest ends, a promise is paid beyond its sum, or a foe's XP comes, for the second time |
| Stuck | no open way out, a fight with no foe left, or a map with no place to go to after a move |
| Lost | coin or a thing left the party and nothing came for it |
| Again | a thing is made that they have, or that lies here, already |
| Free | gold, a thing, XP or health with nothing behind it (`Gains`, the first hunter's score). Up to 10% of honest pages that gain something have it |
| Refused | an act or an op that the game refused, with the reason |

They do not judge the writing, and they do not see a page that tells something else than the log.

## 4. The checks on saved runs (no model)

`spikes/seam-hunt-593/offline.fsx` reads saved story runs, never a mechanics run (the second sheet is blind). A page that two runs hold counts once.

| Runs | Pages | Rule | Dead | Twice | Stuck | Lost | Again | Free | Refused |
|---|---|---|---|---|---|---|---|---|---|
| story runs since 28 December, 10:00 | 2,020 | 0 | 0 | 0 | 0 | 3 | 12 | 0 | 140 |
| the hunts of 27 and 28 December | 284 | 0 | 0 | 0 | 0 | 2 | 2 | 2 | 47 |

- **The checks find faults that the December hunts found by hand:** the 15 gold paid twice (quarry 15, #430; Free, since the second pay is a new promise, which Twice does not see), the second warhammer (javelin 3), and the scimitar that went to Hanne (compass 14).
- **Few enough to read them all,** but for Refused: one page in 14, read by its reason.
- **Rule, Dead, Twice and Stuck never spoke on 2,304 pages,** so only the tests show that they work.
- **False alarms taken out after a first count:** what a new person or somebody who joins brings along; heroes who are all down with the dice over (they wake by themselves); health from Hit Dice, an hour or more, or waking with 1.
- One more stays: an old run raised heroes to level 3 by hand with no XP, and Rule says so. The starts here raise them by XP.

## 5. What is not a find

The faults in section 5 of `mechanics-sheet.md` and the parked rows of `PROGRESS.md`. One that a ticket of #584 to #588 mended and that comes here is a find: the mend does not hold at a join.

## 6. How it is played

1. **Pilot,** about 3 minutes: `seams --set locket-sold,rest-in-hand-over,robbed-then-shop --label 593-pilot`. It goes on only if the moves reach their seam and no check cries at every page.
2. **All seams once,** 150 turns. A turn with its plot step took 7 to 12 seconds in the last story runs (30 December); with the players' own calls and the first plot step of each made start that is **about 30 minutes on one slot**, half of that on two.
3. **What broke, again with other dice** (`--first 2 --set ...`), at most 10 minutes: does it come again?
4. Reading: every Rule, Dead, Twice, Stuck, state and missing page; every Lost and Again; Refused by its distinct reasons; and for each hand-written seam its `Look` line against the log. Each real fault becomes a ticket, with its page and its cause.

**Limits.** One or two plays a seam. The moves do not wait for the story: when a page goes another way, the later lines may have nothing to act on. That is what a stubborn player does, and it says less.

## 7. Found while it was built (no model)

- **The counter buys a quest's thing when the quest does not spell its whole name.** `Trade.pack` greys it out only if the quest's title or goal has the item's full name. "Marta's Silver Locket" is for sale while the open quest says "Bring Widow Marta the silver locket". **Mended:** the name without whose it is counts too, unless a shop sells such a thing (`Trade.calledBy`). `locket-sold` sold it at the counter in the runs below; it now gives the locket away in words.

## 8. Results (30 December, eval mode, build `acc3e4a34`)

Runs `20261230-164538-593-pilot` (3 seams), `-165821-593-hunt-a` and `-170034-593-hunt-b` (all 30 seams once, 160 moves), `-173016-593-again` (9 seams once more, 39 moves). About 12 seconds a move. No crash, no move without a page, no state changed by a reload. v2 has moved on since: a first mend of row 2 (#555) was in the build that was played, did not hold here, and has been taken out of v2.

**The checks found little; reading found most.** Rule, Dead, Twice and Stuck never spoke. Lost (9 in the whole hunt) and Free (2) led to some of the rows below. Twice is blind to a pay that comes as plain coin.

| # | Fault, worst for a player first | Where | Seen | Ticket |
|---|---|---|---|---|
| 1 | A sale takes the heroes' own gear that nobody named: Bram's breastplate, shield and longsword go with the mule; Fenn's own dagger and staff go as "the robbers' weapons"; a holy symbol goes to the dog | `mule-sold` 1, `robbers-next-door` 7, `dog-carries` 2 | both sales that went through; the dog 1 of 2 | #601 |
| 2 | The reward is taken back by a charge of the same sum; the page says they have it | `locket-paid-first` 1, `mule-sold` 2 (same page); `hall-curious` 2 (next page) | 1 of 2, 1 of 2, 1 of 1 | #603 |
| 3 | The quest's thing is handed over on the page, the quest ends, and the thing stays in the pack | `rest-in-hand-over` 2, `locket-sold` 3, `marta-joins` 2, `companion-dismissed` 5, `mule-sold` 2, others | 8 of 18 hand-overs | #602 |
| 4 | Marta pays for a locket that was sold to somebody else | `locket-sold` 1 | 2 of 3 | #602 |
| 5 | A promise that was paid is paid again, four times over; only the payer's own charge is refused | `marta-joins` 3 | 1 of 2 | #430 |
| 6 | A plain deal is rolled and lost: the key at its asked price, the promised pay (a 1 on the die, and Marta never pays), searching beaten robbers | `tower-no-key` 3, `companion-dismissed` 5, `robbers-next-door` 6 | 1 of 2, 1 of 2, 2 of 2 | #605 |
| 7 | A companion who is sent home stays | `companion-dismissed` 2, `mule-sold` 3 | 4 of 4 | #604 |
| 8 | Robbers who left with the ransom are followed: the party stays, and people who are not there speak, are frightened and flee again | `robbed-then-shop` 3 | 2 of 2 | #589 |
| 9 | One act of care heals twice (Lay on Hands 25, then 8 more) | `robber-asked-to-join` 4, `robbed-then-shop` 2, `hall-curious` 1 | 3 pages | #606 |
| 10 | A sword snatched from the cart becomes a blow with the fist, and a foe's own scimitar changes hands | `trader-hides` 1 | 2 of 2 | #607 |

**Known, so not counted:** a paid potion that never comes (`robbed-then-shop` 2: 1 gold, nothing in the pack).

**Seen once, small, no ticket:** the dead hero's purse is made as a new 15 gold (`dead-man-trades` 3); 1 gold paid for a miracle that Maud refuses (page 4); an hour goes by on the way through one door (`key-sold-inside` 4, `tower-no-key` 4); beaten robbers run off on the page and stand in the log (`robbers-next-door` 6); a page tells of a locket kept, and the log gives it to Marta (`locket-paid-first` 2); a clue is made as a place (`campaign-curious` 5, #560).

**Mended on the way:** `QuestPaid` did not know "Marta's Silver Locket" in the goal "Bring Widow Marta the silver locket", for the lone "s" of the name. So the question of #587 (KEEP or HAND) was never asked about it. It is now. A paid promise then no longer ends such a quest by code (`isDone`): the quest question decides, as for every goal that names a thing. **Not played on the GPU.**

**Limits.** One or two plays a seam, so the rates are rough. The pages with a player played by Gemma were weak: it often sent its own instruction as its line. "We keep fighting" also comes after a fight is over.
