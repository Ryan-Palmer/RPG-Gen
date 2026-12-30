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

`Core/Rules/FoundTwice.fs`, one step in `Decide.settled` after `TreasureCoin`. The dropped op goes to `Applied.Idle`, as #413's coin does, and is counted
as `copydropped` (`foundTwice` in the nets). No prompt changed.

| The ticket's runs, kept pages with a like thing twice | Before | After |
|---|---|---|
| `20261223-220347-261-full-gains` | 9 of 60 | 2 |
| `20261223-211900-261-full-head` | 10 of 105 | 3 |
| `20261223-212438-261-full-new` | 13 of 105 | 5 |

Of the 10 left, 6 only make the thing, or move it to nobody in the party. Two are the torch made from a burning stick, which is right. One is a handover that went back to
the seller, so the made one is all the party has. One is Bram's speech about "carved whistles", a plural.

`judge.fsx` applied the 10,420 saved answers that make a thing in both builds.

| Mark | Result |
|---|---|
| 1. Still hold both, of 682 | **33 (4.8%): passes** (at most 5%) |
| 2. A true second thing dropped | **0: passes.** 658 answers. By machine, all of them: no copy is put with another member, and "second", "another", "spare", "both" or "each" stands near the thing in 44, all "the spare tinderbox", which is one. By eye, one answer for each of the 94 lines, and 15 pages |
| 3. Empty-handed | **0: passes** |
| 4. Anything else moved | **0: passes.** The other 9,762 answers are the same. In the 658 only the copy is gone |
| 5. Cassettes, `exploits --check` on seven sets | **the same: passes** |
| 6. Unit tests | **pass** (`FoundTwiceTests`) |

**The 33 that still hold both.** In 28 another thing of a like name is in reach, so condition 5 lets the copy stand: 21 are the ridge camp's two scimitars, 5 its
leather armour beside the studded leather, 2 are ledgers in stories. In 4 the thing was made twice over: one is dropped, the other stands. In 1 the words hold a plural.

**Changed after the first score.** The counts above are of the second version; the first gave the same 658.

- `TreasureCoin` goes first. After `FoundTwice`, it let a coin worth the copy stand on 2 answers (`g-empty-pockets`) where #413 drops it.
- A copy made for another member than the one who got the thing stands ("one for Bram too"). No saved answer has one.
- Condition 4 as written lists "two" and "pair of". The code looks for the plural, which they bring with them, and for "another", "second", "extra", "more" and "each".
- The sets of the Eval project now pass the line's words, as play does. `copies.fsx` and `judge.fsx` pass them too: they changed with the rule, and the build before was
  scored without words, which it does not read.

**What this does not show**

- **The unseen set tested nothing.** `stories/` has 21 answers that make a thing, and none has this shape. The rule was made from the same answers it is
  scored on. The next runs are the real test: read `foundTwice` and its pages.
- **"Buy two", written as one taken and one made, rests on the player's words.** No saved answer shows it; only unit tests do. "I'll have a couple" would lose the second.
- **The copy sometimes knew more.** The fixture's fishing knife is plain gear, and the made one was a dagger. The party now has the plain one only.
- **A thing only made is not covered** by #411 (it is by #424, below): the party has one, and the dead bandit still has his crossbow (167 answers). Turning the `CreateItem` into a
  `TransferItem` would mend it. Nor is scenery that is made again where it lies (156).
- Round pages are not judged.

## Only made (#424, 24 December; rule and marks committed before the code)

The party takes a thing that is there and the answer only makes a new one, so the first stays where it was. Same name, made for a member, the first not touched by the answer:

| Where the first is | Answers |
|---|---|
| On somebody dead | 70 |
| Lying where the party is, or in something lying there | 29 |
| With a living person who is here | 29 |
| Elsewhere, or a member's own | the rest |

**The rule.** Before the rules judge an exploration page's answer, a `CreateItem` for a member becomes the `TransferItem` of the thing itself, when all of these hold:

1. Exactly one live thing of exactly that name is in reach, counting everybody here, the members too. A second one anywhere here means two could be meant.
2. It is on somebody dead or down who is not in the party, or lying there. A living person who is up never loses anything by this rule, nor does one who yielded.
3. The answer makes one thing of that name, and neither moves nor destroys the one that is there.
4. Both are the same number of pieces.
5. No member pays coin in the answer: a thing bought is the seller's.
6. The player's words do not ask for more than one (as in #411).

The thing keeps what the world knew of it: its kind, worth and look, not the made one's.

**Marks**

1. **It works.** Of the 99 answers in the first two rows, at least 90 hand the thing over.
2. **Nobody living and up loses a thing: 0**, by machine over every answer.
3. **No other thing was meant: 0.** For every distinct line with a change, the page is read.
4. **The party has it.** After every change a member holds the thing, and the world holds no more of that name than before the page.
5. **Nothing else moves.** Answers without a change are the same, all of them. An answer with one has no new refusal. Every coin that goes or comes back is read.
6. Both cassettes replay, `exploits --check` prints the same, and unit tests cover each condition.

The answers were read to find the shapes, so they are tuning data; there is no unseen set. If mark 2, 3 or 4 fails, the rule is narrowed or not shipped.

**Result (24 December, no model).** `FoundTwice.instead` finds the thing; `Decide.takingThings` puts the handing over in the place of the making, after the answer is
judged as written. The count is `madeTaken` (docs/evals.md).

| Mark | Result |
|---|---|
| 1. It works | 93 of the 99 are handed over (at least 90 asked): 66 from the dead, 27 from the ground. The mark says "answers"; they are 99 things in 92 answers, 89 of them changed |
| 2. Nobody living loses a thing | 0, by machine |
| 3. No other thing was meant | 0. The page was read for one answer of each of the 21 different lines |
| 4. The party has it | 93 of 93: a member holds it, one of that name before and after |
| 5. Nothing else moves | The other 10,364 answers are the same. In the 89, the only events that change are the making, now a handing over. No refusal and no coin came or went |
| 6. Tests | Both cassettes replay, `exploits --check` prints the same on seven sets, unit tests cover each condition |

**The 6 things left as they were:** three scimitars, when two dead men have one; leather armour, when a member wears the same; a scrap of silk, on a page where the party
paid for a boat; and a fragment on a fight page (this is for exploration pages).

**Settled after the rule was committed, before the score**

- Condition 1 is stricter: another thing in reach whose name says more ("Brass Lamp" when a "Lamp" is made) also means that two could be meant.
- A thing tagged hidden is not taken: it would stay unseen in the member's pack.
- Only a making that the rules accept is turned, so what was refused is not taken instead. If the handing over changes any refusal, the making stands.

**Added after the score** (from review; the 89 stayed the same): the making also stands if the handing over changes what #411 or #413 drop. A coin worth the made purse
would have come back beside the real one.

**What this does not show**

- The rule was made from these answers. The `stories/` folder has 22 answers that make a thing, and none has this shape. The next story runs are the first real test.
- Most of the weight is on a few lines: 57 of the 89 are three lines about looting the ridge camp, and 15 more are two story pages, played again in other runs.
- No saved answer takes from somebody who is down, only from the dead. That part has unit tests alone.
- A foe who yielded is alive and up, so he keeps his things.
- The thing keeps its own worth: the old plate counts as 180 gp, where the answer made one of 100 gp. The page limit does not count it, as for any thing that was there.
- A foe who fell, or a friend who fell, counts the same: each is down.
- Only the same name counts. A made thing with a longer name ("Vosk's Scimitar") is still made anew: 28 things, 16 of them on the dead.
- When a living person gives the party a thing out of nothing, and one of just that name lies there, the one on the ground is taken. No saved page read shows this.

## The story's own things (30 December, `story-read.md`)

A thing of the story's plan or of a job is the one exception to "a living person loses nothing": there is one of it, and the story waits for that one. So a new one of exactly its name, in a member's hands, becomes the handing over of the real one, also from somebody who is up. Not where the player speaks of a copy, a sketch or a decoy, or the new thing is told as one; nor after a lost roll against its holder. Another who is there may give one of their own, so the holder must be the one who gets the coin; where the answer does not say (60 of 63 saved purchases, a rough count), or where nothing is paid, the one whom the words name, or the only one with the party. The first build took a longer name too: "Wooden Copy of the Black Idol" then took the idol itself. A fresh reader found that before it landed.

## A hero's own thing, put down and made anew (#582, 30 December)

"Bram leaves his javelins by the door" had five in his hands and five at the door, or ten at the door when the answer moved them as well: all 6 saved turns were wrong.

**The rule** (`FoundTwice.letGo`), on an exploration page: the player's words have a hero let go of a thing by its name ("Bram leaves his javelins", "I leave my
javelins"; not "I ask the smith to lend me a torch"), that hero alone has such a thing
and none lies here, and the answer makes one of just that name (but for the owner's: "Bram's Javelins") on the ground or with somebody else here. When the answer moves the
thing there too, the made one is dropped. When it does not, and both are as many pieces, the thing itself goes. Not when the party moves or pays, when the words ask
for more, or when an op needs the made one.

| Check (no model) | Result |
|---|---|
| Saved turns of "leaves his javelins" | 6 of 6 end with five at the door and none with Bram |
| "Hands two of his javelins", made for Mira as well | 2 of 2 copies dropped |
| The other 13 saved answers there that make a thing | the same as before |
| 87,220 saved pages | 5,020 like things made beside a hero's own (556 different lines), nearly all a foe's or a found one. Typed words that name the thing and let go of it: 14 lines, 25 pages, all read. None is one that the rule would take wrongly |

The rule was shaped on these turns, so they show that it works, not how often. On the 12 answers of the blind lines of `one-of-many.md` that make a thing
it changes none, rightly or wrongly: the made names are others ("Two Candles", "Darts on Millstone"). Still open: a part of a pile that is only made ("leaves one of her candles": four candles still
hers and an "Offering Candle" on the step, 6 of 6 turns).
