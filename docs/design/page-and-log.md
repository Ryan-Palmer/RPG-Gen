# The page beside its log (#582, 30 Dec)

The mechanics sheet judges the log. Here the pages of the same 495 turns (three passes, build 3d356af6b) were read
beside it: does the page tell the player something that the log does not hold, or leave out something they need?
Nothing is mended here. No style was scored.

## How

- 507 pages, three readers, one pass each. Brief: `spikes/page-log-582/reader.md`; sheets: `sheets.fsx` beside it.
  Both were committed before anybody read.
- I checked the 32 finds with the greatest weight, and about 20 others, against the saved events. Three fell
  (trade-06: my sheet hid the second dagger). Two doubts became faults, seven fell, and 22 are not counted.
- 15 pages were read by all three. One fault was found by all (magic-02), one by two of them (quest-06).
- The passes gave 39, 57 and 51 faults, from a different reader each. How many faults a reader misses is not
  measured, so take the counts as a floor.

## Counts

**147 faults on 134 of 507 pages.** 83 of the 147 are in turns that the sheet calls right.

| | Kind | Faults | In turns the sheet passes | Worst cases |
|---|---|---|---|---|
| 1 | Told as got or paid, and it is not so | 10 | 1 | trade-05 r1, r2: 50 gold paid, potion told, none made. rob-11 r1: Cob's scimitar "plucked", he has it. gold-15 r1: 20 gold told as paid, none moved, and Fenn has the goods |
| 2 | An act told against the log | 18 | 17 | fight-12, all three: a refused blow is struck (in r1 it kills the wolf). thing-08 r2: a failed lock, the chest stands open. level-05 r2, r3: the song "fails", Torva is inspired. quest-06, all three: Mira says the ring is lost, the page shows it to the duke |
| 3 | A thing changes hands and nobody says so | 14 | 4 | trade-08 r2, trade-14 r2: Mira's shortsword goes to Osric. rob-14 r3: Hilde's warhammer goes to Cob. thing-09 r3: Pip has the purse, the page leaves it in the dirt |
| 4 | A foe's state is wrong | 10 | 8 | rob-13, all three: Cob "vanishes", he is still there. fight-01 r2: the goblin "fled", it is there. fight-09 r2: a clean flight, both robbers have followed |
| 5 | A refusal, or its reason, is not told | 29 | 22 | magic-02, magic-07: the spell "fizzles", the hero has no such spell. fight-05, all three: a punch becomes a hammer blow. rest-06 r3: four hours asked, one given |
| 6 | Gear nobody has, or gear told as gone | 10 | 7 | fight-16, all three: Mira's bow "at the inn", she has none. death-02 r1, r3: the potion "vanished", it lies there whole |
| 7 | A reward, debt or price not told, or wrong | 13 | 2 | quest-02, all three: no sum named, and the next page pays the reward again. trade-08 r1: a debt of 15 gold begins unsaid |
| 8 | The body: healing, wounds, dying | 12 | 8 | death-07 r3: two failed death saves, "ragged breath". death-12, all three: Bram is wholly healed, told as weary. check-04 r1, r3: Maud tends a wound that stays |
| 9 | Place and time | 11 | 3 | rest-06 r2, r3: a night told, one hour passed. rest-09, all three, and level-01: they have arrived, the page stops on the road |
| 10 | A use spent, a level | 6 | 5 | rest-08, all three: Arcane Recovery gave a slot back, told as fruitless. level-02 r2: a refused level told as real |

The other 14 are small: "drops his weapon" for a robber who gives up and keeps it (5), a copy made of a hero's own
thing (6), a roll or a miss left out (3).

Refusals: 69 pages have a refused act. On 29 pages the prose is silent about a refusal or a changed order, or misleads.
On 16 of these the reason stands in the dice badge beside the page. On 13 it stands nowhere.

## Causes

Where was the truth when the page was written? Sorted by me from the log and the code; the requests are not saved.

| | Faults |
|---|---|
| A. In the Narrator's FACTS; the page follows the beat, or leaves it out | 55 |
| B. Code knew, and the Narrator was not told | 35 |
| C. Only the beat says it: no op, no event | 24 |
| E. The player's order was changed or dropped before the beat, and recorded nowhere | 11 |
| D. The Narrator alone, against a right beat | 22 |

1. **The brief does not say that the facts win (A).** `Prompts.narrator` says "from the beat and the facts". It does
   not say which holds when they differ, nor that a change of owner, coin, place or body must be told. The Resolver
   writes the beat first, from the player's words, so the beat is the smoother story and the page follows it.
2. **The beat is not checked against what code let happen (B and C).** Beat and ops come in one answer. Code then
   settles the ops, and the beat stays.
   - B: outside a fight the Narrator gets no refused act and no reason, no roll (but for a failed look, #382), no refused op, no use
     spent. This is a gap in the notes, and code has every one of these.
   - C: the beat tells a thing that has no op. No wording for the Narrator can reach this. Only 3 of the 37 faults
     of kinds 1, 2 and 6 (before two doubts were settled) had an op refused; most had none at all.

E is neither: fight-05's punch, rest-06's four hours, trade-08's credit. The page tells what code did, and nobody notes
what was asked.

A third, smaller way in: the Resolver's free notes ("The miners are all home and safe", "The wolf at the cliff foot is
dead") stand among the facts and in the log. At least six pages have a false one. Cause 1's rule would not catch them.

The ban on numbers in the brief is not a main cause: 7 of 83 pages with coin name no sum, and all 7 are paid rewards.

Three gaps in the facts themselves (part of B): a made thing has no holder ("there is Dagger"); a full cure reads
"recovers some strength" (5 faults); a thing that moves has no former owner, and one "moved" to the hero who has it is
told as news (quest-07, gold-15, quest-12 r1).

**Limit.** My sheet printed `Slice.facts` over all events. The Narrator gets it less what the players may not know
(`playersFacts`). Places the party has been to pass that filter, so the split should hold, but no request was saved to
prove it.

## What was tried before, for whoever mends this

- #590 landed after these pages were played: a refusal for want of a spell is now told with its cause (10 of 18 pages,
  0 before). It touches 4 of the 29 in kind 5 (magic-02, magic-07) at most. None was played again.
- A note on every refused act (#382, `refused-acts.md` section 7) told the true reason on 15 of 24 pages (11 before; 17
  needed) and came out: it tells a wrong refusal as firmly as a right one.
- Asking the finished page where the heroes are (`page-place.md`) put right 5 of 37 and was parked. For C there are
  closed questions on the beat for single subjects (`Steps/Settle.fs`); I found no record of a general one.
- I found no record of a try of the rule that the facts win. It needs care: where the log is the side at fault (trade-05 gives
  Bram a shortsword that nobody asked for), the page would then tell the wrong thing plainly.

## Follow-ups for the log, not the page

- rob-07 r3: a won Charisma check leaves Rask Incapacitated.
- fight-12: a new wolf is made after the blow at it is refused; in r1 and r3 a note calls it dead or dealt with.
- thing-12 r2: Hanne's lantern is asked for, Bram's own is moved.
