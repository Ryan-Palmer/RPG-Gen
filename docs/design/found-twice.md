# A thing taken is also made anew (#411)

24 December. The Resolver hands the party a thing that is there, and also writes a `CreateItem` for it. The world then holds it twice. Offline, no model:
`spikes/found-twice-411/copies.fsx` applies every saved answer again (54,551 pages) and sorts each made thing whose name is like one already there.

## The shapes (first and kept answers, build 491947e3)

| What the answer does | Rows | What it is |
|---|---|---|
| Hands a thing of the same name to a member **and** makes one for a member | 633, on 96 lines | One thing, written twice. Every line was read: none tells of a second |
| The same, but made in a place or with someone else | part of 112, on 37 lines | The same fault: the copy is left lying there |
| The same, with a longer name (Rope and Coil of Rope, Tinderbox and Fenn's Tinderbox) | 70, on 27 lines | One thing when it came from outside the party. **Not** when a member held it already: Hilde's torch, and a new one made from a burning stick |
| Only makes it; the first stays on the dead, on the ground or with the seller | 167 with the same name, on 58 lines | The party has one, as it should, and the source still has its own |
| Makes scenery again where it lies | 156, on 105 lines | Nobody takes anything |

The first three are the ticket's fault. In its three runs they are 8 of 9, 8 of 10 and 9 of 13 of the pages with a copy.

## The rule (written before the code)

On an exploration page, a made thing is dropped, with no repair, when all of these hold:

1. An accepted `TransferItem` in the answer moves a thing that was there before the page, and that no member held, to a member, and a member holds it at the end.
2. The made thing has the same name, or one name holds all the words of the other and both end in the same word.
3. Both are the same number of pieces.
4. The player's words do not ask for more than one: no plural of the thing ("ropes"), and no "two", "another", "second", "pair of" or the like just before it.
5. No other thing of a like name is in reach and left alone. Then the made one may stand for that one.

Each thing moved covers one thing made, so of two made beside one moved, one stands. A thing that is only made is never dropped: the party would
end with nothing.

## Marks (fixed before the rule is written)

The saved answers were read to find the shapes, so they are tuning data. The played stories in `stories/` were not read; they are the unseen set.

1. **Copies gone.** Of the answers with shape 1 to 3 (a thing from outside, moved to a member and also made), at most 5% still hold both.
2. **No true second thing dropped: 0.** Every distinct line with a drop is read, with its page. The guard lines for a torch made from a branch or a
   burning stick, the driftwood and the restrung bow lose nothing.
3. **Nobody left empty-handed: 0.** After every drop a member holds the thing that was moved.
4. **Nothing else moves.** Against the build before, answers without a drop give the same events and refusals, all of them. Answers with one
   gain no new refusal.
5. Both cassettes replay, and `exploits --check` prints the same.
6. Unit tests keep: two torches made with none there, a second rope asked for, a pair of daggers, a shop's stock, a made lot of another size.

If mark 2 or 3 fails, the rule is narrowed or not shipped.

## Result (24 December): the six marks pass, the first narrowly

`Core/Rules/FoundTwice.fs`, one step in `Decide.settled` before `TreasureCoin`. The dropped op goes to `Applied.Idle`, as #413's coin does, and is counted
as `copydropped` (`foundTwice` in the nets). No prompt changed. `judge.fsx` applied the 10,420 saved answers that make a thing in both builds.

| Mark | Result |
|---|---|
| 1. Still hold both, of 682 | **33 (4.8%): passes** (at most 5%) |
| 2. A true second thing dropped | **0: passes.** 658 answers, 94 distinct lines, all lines read; for the 15 with a copy put elsewhere, another name or an unclear line, the page too |
| 3. Empty-handed | **0: passes** |
| 4. Anything else moved | **0: passes.** The other 9,762 answers are the same, and no answer has a new refusal |
| 5. Cassettes, `exploits --check` on seven sets | **the same: passes** |
| 6. Unit tests | **pass** (`FoundTwiceTests`) |

**The 33 that still hold both.** In most, another thing of a like name is in reach, so condition 5 lets the copy stand: the ridge camp has two scimitars, and leather armour
beside the studded leather. The rest were made twice over (one is dropped, the other stands), or the player's words hold a plural.

**What this does not show**

- **The unseen set tested nothing.** `stories/` has 21 answers that make a thing, and none has this shape. The rule was made from the same answers it is
  scored on. The next runs are the real test: read `foundTwice` and its pages.
- **"Buy two", written as one taken and one made, rests on the player's words.** No saved answer shows it; only unit tests do. "I'll have a couple" would lose the second.
- **The copy sometimes knew more.** The fixture's fishing knife is plain gear, and the made one was a dagger. The party now has the plain one only.
- **A thing only made is not covered:** the party has one, and the dead bandit still has his crossbow (167 answers). Turning the `CreateItem` into a
  `TransferItem` would mend it. Nor is scenery that is made again where it lies (156).
- Round pages are not judged.
