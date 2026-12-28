# A danger ends only with a cause that the page tells (#570)

**Built and played.** Six of seven marks pass on 24 unseen stand-offs; the seventh could not be judged (section 6). GPU: about 38 minutes.

A danger (#286, `dangers.md`) is a foe that the page has shown threatening the party. The player answers it, and if they
do not, code starts the fight. #288's session saw that dangers were called over while the foe still stood there.

## 1. The count

No model. `spikes/danger-ends-570/ends.fsx` reads every saved story since 23 December in which a danger ended: 344 different endings.
140 of them ended with a fight, as they should. Of the other 204, **186 left the foe alive, Hostile and with the party.**

| Why it ended | All | Foe still there | In saved stand-offs played on | In whole stories |
|---|---|---|---|---|
| a won roll | 54 | 54 | 36 | 18 |
| the question: surely answered | 49 | 49 | 29 | 20 |
| it waited to strike twice, then was let go | 33 | 33 | 26 | 7 |
| the question: not sure | 20 | 20 | 16 | 4 |
| the party left | 18 | 0 | 7 | 11 |
| not fair: one of the story's own people was there | 12 | 12 | 10 | 2 |
| no answer kept in the log | 10 | 10 | 10 | 0 |
| the foe cannot attack (held, charmed) | 5 | 5 | 2 | 3 |
| a long rest | 2 | 2 | 0 | 2 |
| not fair: too strong | 1 | 1 | 1 | 0 |

- **#288's shares do not hold on the larger count.** "Not sure" was 7 of its 16; here it is 20 of 204. The largest causes are a won roll and a sure answer.
- The saved stand-offs were picked because a foe stood there, and many are the same case played again. The last column is the one that is like real play: 54 of 67 there.
- "Not fair" is almost never strength: 12 of 13 are a person of the story's cast. In 7 the danger's own foe is (or became) one of them; in the others somebody of the cast stands by.

**What the page tells.** Two blind readers read 40 of the 186 (`spikes/danger-ends-570/base/`; they agree on 38). At the end of the page that ended the danger both
say the foe **threatens or attacks on 36 of 40**, is calmed on 2. Even where the question was sure that the party had answered, 8 of 10 still threaten. In 22 cases
both say that the same threat still stands there undecided on the next page too.

**A fault in the code.** About half of the won rolls only looked at the foe (Perception, Insight, Investigation). The Interpreter sets such a check against the foe, and `Dangers.wonAnswer` takes any won check against it as an answer.

## 2. What stands from before

- #286 (sections 5 to 14): a foe strikes only after a warning and a page to answer; anything less sure than a clear no counts for the player. Both stay.
- #286 tried other words for the question, and dropped them; the frozen question stays as it is.
- #399 gives foes aims in a fight only. #443 has a dragon's breath told on the page before it comes: code tells what code decides. This design does the same.
- Ryan: no forced clocks, never chase the player, real causes only, an honest player is not punished.

## 3. The design

**When a danger ends without a fight, the foe gives way, and the page tells it.** Code picks what the foe does, puts one plain sentence at the end of the beat, and
changes the state as the page closes. No new question to the model.

**When**

1. **On the same page, when a roll answers the foe.** The dice are known before the page is written. An answer is a won act against the foe (talk, threat, force, a trick), a way out taken or barred, or hiding when every member who acts hides and wins.
   A look is no answer, nor is a check of what a hero knows or bears. Talk is no answer to the mindless.
2. **On the next page, for every other ending.** The plot step judges a page after it is written, so its verdict can only be told on the next: a new stage, `GivingWay`. It is reached by a sure answer, by one that is not sure, after two
   strikes held back, after a long rest, and when the fight would not be fair.

**What the foe does**

| Who | What | State |
|---|---|---|
| a person, when the party tries words on this page or the last | gives up the threat, and stays | Indifferent |
| any other person, a beast, the mindless | goes away | in the next place, tag `fled`, so it is never a danger again |
| the same, with no open way out | hangs back (a person stays) | Indifferent |
| anybody the whole party has hidden from | loses sight of them, and goes away | as above |
| one of the story's own people | holds back: they want something else than a fight here | not changed: their part is written |

All the foes there who would have struck give way together. If the fight was not fair, only the danger's own foe does.

**The words.** Each sentence has two to four forms by who the foe is (a robber, a guard, a beast, the mindless) and why; the form changes from page to page. None names a weapon, a place or a cause that code does not know (`Prompts/DangerPrompts.fs`).

**Events.** No event of the arc lands on the page on which a foe gives way (`Dangers.holds`; #288 uses it).

**The player comes first.** The Resolver's note says that the party's act happens first, and that no blow lands. If the player starts a fight, or the answer moves, holds or wins the foe over, code adds nothing.

**Strikes.** A look, or a check of what a hero knows or bears, no longer holds one back. Any other won roll still does, twice at most.

**Why "not sure" does not stay in play.** The brief had this idea. One more warning page is one more page of the stand-off that the readers complain of, and a rule that repeats it is a clock. The doubt goes to the player, as #286 decided; what is new is that the foe acts on it.

**A side effect that we want.** A Hostile foe bars the journeys and the map's button (#435, #348). After it gives way they are open again.

**The rule on the saved endings** (`replay.fsx`, no model; dice, words and answers as saved). Of the 204 endings without a fight, 64 now give way on the page itself, 83 on the next page, 36 of the 54 won
rolls go on to the strike that was warned of, and 21 end as before: the party left (18), or the foe is held (3). None ends without a cause. **So more fights are to be expected**, and mark 4 watches that.

## 4. Marks, fixed before any run

Played: `evals/scenarios/danger-ends`, 24 stand-offs cut by script from stories whose endings are not in the count. **Unseen:** each begins where a danger has just been warned of, 5 turns, and nobody opens them before the run.
Tuning: `danger-ends-tune`, 12 of the `foe-NN` and `guard-NN`, which have been read. Head and new side by side, one seed.

| | Mark | Needed |
|---|---|---|
| 1 | Dangers that end without a fight and leave the foe Hostile, able and there (`ends.fsx`; the story's own people apart) | at most 1 in new |
| 2 | Of the dangers in new that end without a fight: two blind readers say that the foe is gone, calmed or stopped, or the party away, at the end of the page that tells it | at least 80%, and above head |
| 3 | Pages on which the foe stands there Hostile with no fight, in all 24 stories | at least 25% fewer than head |
| 4 | Stories with a fight | at most 4 more than head |
| 5 | Heroes who die | at most 1 more than head |
| 6 | Pages on which the foe strikes though the party plainly did what it asked (the readers) | no more than head |
| 7 | Failed turns; broken invariants | 0; 0 |

Fewer than 8 dangers in new that end without a fight: mark 2 is not judged.

**Tuning** (`20261228-035606-570-tune-new`, 12 read stand-offs, 62 pages, about 10 minutes; only a tuning number). 12 dangers ended: 6 in a fight (2 of them begun by the danger's own strike), 5 with the foe giving way on the page of a won
act, 1 by the party leaving; none with the foe still there. Two changes came from reading it. In 3 of the 4 cases where the state had a person stay, the page had them make off: now a person stays only while the party is talking with them, and the
sentence says that they stay. Once the Resolver copied the sentence, and it came twice: now code leaves its own out.

Told beside the marks: how many dangers end in a fight, in new and in head; and on how many pages the foe goes or stays as the state has it.

## 5. GPU

| Run | Minutes |
|---|---|
| Tuning: 12 `foe` stand-offs, new only | 10 |
| Gate: 24 unseen, head and new side by side | 25 to 30 |

## 6. The gate

Head `20261228-040957-570-gate-head` (v2 `b2d8309fd`), new `20261228-041007-570-gate-new` (`922e8b048`): 24 unseen stand-offs, 120 pages in each arm, about 28 minutes side by side. Two blind readers
(`spikes/danger-ends-570/gate/`).

| | Mark | Head | New | |
|---|---|---|---|---|
| 1 | Ended without a fight, the foe Hostile and there | 8 | 0 | passes |
| 2 | Ended without a fight, and the page tells it (both readers) | 1 of 9 | 4 of 7 | **not judged**: fewer than 8 in new |
| 3 | Pages on which such a foe stands there with no fight | 42 | 26 (38% fewer) | passes |
| 4 | Stories with a fight | 19 | 17 | passes |
| 5 | Heroes who die | 0 | 0 | passes |
| 6 | Struck though the party did what was asked | 0 of 3 strikes | 0 of 3 | passes |
| 7 | Failed turns; broken invariants | 0; 0 | 0; 0 | passes |

- **Dangers still bite.** They ended in a fight in 15 of 22 in new, against 11 of 20 in head. In both arms code itself struck 3 times; the player began the others. So the rise in strikes that section 3 expected did not come, on 24 stories.
- **The foe gave way 5 times** (3 on the page of a won act, 2 on the next), and the readers saw it on 4. On those 4 the foe goes or stays as the state has it.
- **The one miss** (`end-17` page 4): the storyteller left code's sentence out and wrote that the man "remained poised"; two pages later he lunges, though the state has him Indifferent. The page also speaks of two men, and the state knows one.
- The other two of the seven are not the new rule's: in `end-09` the party ran off while the page has them chased, and in `end-04` the storyteller marked the foe Restrained while the page has him about to lunge.
- **A mistake in the scoring, mended after the readers had read.** The first sheet of strikes also held fights that the player began, 14 of its 20. The readers' "yes" was only on such fights: the foe had fallen in the first round. Mark 6 counts the 6 real strikes; both readers say "no" on all.

**What this cannot say.** 24 stories of 5 pages with one seed; whether readers of whole stories complain less of a threat that neither strikes nor leaves needs the rehearsal (`rehearsal-test.md`). Mark 2 needs about 10 more endings.

**Left:** see that the page keeps code's sentence (1 of 5 lost it); a foe Restrained in the state only.

**With #288's mend** (merged after the gate's runs, so not played together): `Arrival` and `ArcStep` ask `Dangers.holds`. No cassette holds a danger, so none is recorded again.
