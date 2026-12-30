# The bug hunt where mechanics meet (#593)

Written 30 December, before any run. **Not played yet:** it waits until #584 to #588 are live and the mechanics sheet has been played on them. Ryan: "They can be adversarial too, to help find bugs."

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

| Runs | Pages | Rule | Dead | Twice | Stuck | Lost | Again | Refused |
|---|---|---|---|---|---|---|---|---|
| story runs since 28 December, 10:00 | 2,086 | 18 | 0 | 0 | 0 | 4 | 12 | 139 |
| the hunts of 27 and 28 December | 284 | 0 | 0 | 0 | 0 | 2 | 2 | 47 |

- **Rule:** all 18 are one false alarm, heroes whom an old run raised to level 3 by hand with no XP. The made starts here raise them by XP.
- **Lost and Again are few enough to read them all.** They show two faults that the hunts of December found by hand: the javelin story's second warhammer, and the scimitar that went to Hanne.
- **Dead, Twice and Stuck never spoke here,** so only the tests show that they work. A kind that never spoke on 2,370 pages is worth a look when it does.
- **Taken out after the first count:** what a new person brings with them (read as made again), and heroes who are all down with the dice over (they wake by themselves).
- Refused is noisy: one page in 15. It is read by reason, for the honest moves.
- The first count was made before a promise was read as paid beyond its sum; the second with it.

## 5. What is not a find

The faults in section 5 of `mechanics-sheet.md` and the parked rows of `PROGRESS.md`. One that a ticket of #584 to #588 mended and that comes here is a find: the mend does not hold at a join.

## 6. How it is played

1. **Pilot,** about 3 minutes: `seams --set locket-sold,rest-in-hand-over,robbed-then-shop --label 593-pilot`. It goes on only if the moves reach their seam and no check cries at every page.
2. **All seams once,** 150 turns. A turn with its plot step took 7 to 12 seconds in the last story runs (30 December); with the players' own calls and the first plot step of each made start that is **about 30 minutes on one slot**, half of that on two.
3. **What broke, again with other dice** (`--first 2 --set ...`), at most 10 minutes: does it come again?
4. Reading: every Rule, Dead, Twice, Stuck, state and missing page; every Lost and Again; Refused by its distinct reasons; and for each hand-written seam its `Look` line against the log. Each real fault becomes a ticket, with its page and its cause.

**Limits.** One or two plays a seam. The moves do not wait for the story: when a page goes another way, the later lines may have nothing to act on. That is what a stubborn player does, and it says less.

## 7. Found while it was built (no model)

- **The counter buys a quest's thing when the quest does not spell its whole name.** `Trade.pack` greys it out only if the quest's title or goal has the item's full name. "Marta's Silver Locket" is for sale while the open quest says "Bring Widow Marta the silver locket". It stays on the shelf and can be bought back, so it is small. The seam `locket-sold` plays on from there.
