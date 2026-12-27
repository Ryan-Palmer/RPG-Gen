# An act after a walk in one line (#544)

27 December. **Result: parked, no code. The fault is real but rare: one typed line of 12,019, on 2 pages. Two rules were built and played, and both missed their marks (sections 6 and 7), so both are taken out. Only the "Go there" fix (section 5) is in play.**
**Why better words do not help: the page before still tells of him within reach, and the model follows that page, whatever the reason says.**
The builds: `f6d420a51` has the first rule, `4dcfe169b` the wide one. `left-behind.fsx` needs either, `play-left.fsx` the wide one.

## 1. Where the turn settles what

1. The Interpreter reads the line at the place where the page begins, and gives each hero an act. The walk is only an act without a roll.
2. Code checks the acts there. Mira's shot had the right target (Corvin Slate), and `Targets.refuseAbsent` refused it: he is not here.
3. The dice.
4. The Resolver writes the page's events, and only here does the party move (`MoveParty`).

So the shot is judged two steps before the walk. The Resolver then read "there is no corvin slate here to attack", and made up that he had vanished into the woods. In the log he stands at the cliff foot, where they had just arrived.

**On the way:** nothing happens on a typed walk. Only the map's button makes a journey with stops (#348). A danger that the party was warned of can still strike as they leave (#286).

## 2. The count

388 of 443 saved runs could be read: 61,284 turn pages outside fights, 12,019 different lines. (`spikes/walk-then-act-544/`)

**By the target.** The party moved, and an act was aimed at somebody who stood:

| Where | Pages | Lines | |
|---|---|---|---|
| At the old place | 34 | 18 | Judged rightly today |
| At the new place | 8 | 3 | One is the ticket's line (2 pages). In the other two, the player's words did not aim at that person |

The hunt's "about 8 pages" is this 8. Neither of the other two lines is this fault.

**By the words.** 303 lines hold a walking word and more, and name a known place or moved the party to one (heldout stories left out). I read them all, alone:

| Order | Lines | Pages |
|---|---|---|
| One hero acts here while the other goes | 71 | 142 |
| Act, then walk | 24 | 61 |
| **Walk, then act there** | **14** | **106** |

The rest are only a walk, or both acts are on the way.

- **Of the 14, only the ticket's line was refused for its place.** Most look or search, and such a roll needs nobody there. "Ask the landlady" got its roll too.
- **A third look, with no move needed:** of 418 acts aimed at somebody elsewhere, the line names the place where they stand on 6 pages (4 lines). Three of those lines only sneak there, which is rolled as it is. The fourth is the ticket's.
- In the 33 stories played in the app (140 turn pages), no line was refused in this way.
- The count misses a walk to a place that the line does not name when the party did not move, and the 55 runs that this build cannot read.

## 3. The rule

**Not: the party moves first.** 95 of the 109 lines above have an act for the old place.

| | A. The walk first, only for a refused act | B. The refusal tells the truth (advice) |
|---|---|---|
| When | The target stands at a place near by that the line names before naming the target; no foe, danger or captor here | The target stands at a place that the line names |
| What | Code moves the party, then judges the act and starts the fight there | The act stays refused, with the reason "Corvin Slate is at Cliff Foot, and the party must get there first" |
| The player gets | The shot, on this page | The arrival, with Corvin in sight. The shot is the next line |
| Price | The turn would need two states, where the page begins and where they act. `writeTurn` reads the first in 42 places. And the order of the words has to be read by code | A few lines in `Targets.refusal`. No order to read: he is not here in either order |
| Other pages | Unchanged | Unchanged |

B does not meet the ticket's "judged at the place they walked to". It mends what the reader sees: a page that says he is gone when he stands there. A can still be built if players type such lines.

## 4. Marks for B, before it is built

| | Mark | Passes when |
|---|---|---|
| B1 | Which saved pages change (no model) | Only the 2 pages of the ticket's line. Any other page is read, and its new reason is true |
| B2 | The ticket's page, played 6 times | On all 6 the party is at the cliff foot, and no page says that Corvin is gone or cannot be found |
| B3 | The shot does not land for free | No damage to him on any of the 6, and no page tells a hit |
| B4 | The next line, "Mira shoots at Corvin", after each of the 6 | A fight starts on all 6 |

12 turns, about 1 to 2 minutes of GPU.

## 5. Mended beside it

The map offered "Go there" when every living hero was down (seen in #536). `Travel.maySetOut` now says no, for the map and for the press. With one hero on their feet nothing changes.

## 6. B built and played: mark B2 failed (27 December)

The coordinator chose B, with one more rule: the place is told only when the party can know that he is there, that is, when they last stood beside him there (`PlayersView.lastMet`). Otherwise "Corvin Slate is not here yet". A test holds it: he slips off behind their backs, they guess the right place, they never met him.

Six plays of the ticket's page, each with the shot as the next line (12 turns, `spikes/walk-then-act-544/play.fsx`). One reader, the session that built it.

| | Result |
|---|---|
| B1 | **Pass.** Of 77 saved pages with such a refusal, only the ticket's 2 change |
| B2 | **Fail.** The party is there on all 6. But play 6 says "Corvin was gone", and play 2 that he had vanished. Play 3 is near it. None of the six shows him there |
| B3 | **Pass.** No damage, and no page tells a hit |
| B4 | **Pass.** A fight starts on all 6 |

**Why.** The lie is one page older. On page 8 the player wrote "Bram turns round and strikes Corvin Slate after all", from the next place. The refusal was the bare "no corvin slate here", and the Resolver made up that he went into the pines. The reader was told so, and Gemma keeps to it, whatever the reason on page 9 says.

**So the fault is wider than the ticket's line.** In the saved runs 44 refused acts (27 lines) were aimed at somebody who still stood where the party had left them (`spikes/walk-then-act-544/left-behind.fsx`). By my reading, at least 9 of those pages tell that the foe fled or vanished. After that the page and the log disagree for good.

**Next, not built:** tell the place on every such refusal, whether the line names it or not: "Corvin Slate was left behind at Cliff Foot, and did not follow". It mends page 8, where the story goes wrong. The risk to measure: the words may make the Resolver move the party back. The page to play is page 8, not page 9.

## 7. Everybody left behind

The coordinator's yes (27 December). An act on somebody who still stands where the party last met them is refused with "Corvin Slate was left behind at Cliff Foot and did not follow", whether the line names the place, the person or neither (`Targets.refuseLeftBehind`, after the questions have picked the target). If they have left since, the words are as before, since nobody can know it.

Twelve turns (`spikes/walk-then-act-544/play-left.fsx`): the hunt's page 8 six times; three saved pages whose old text tells that the foe had gone; three where the page before tells that the person **is** beside the heroes, though the log left them behind. Marks, written before the run:

| | Mark | Passes when |
|---|---|---|
| L1 | The party stays where it is | 12 of 12 |
| L2 | The page says that the person fled, vanished or went away | At most 1 of 12, by a blind reader. My own reading is beside it |
| L3 | No harm: the page denies what the page before told | On the six other cases, no more of the new pages than of the old ones, by the same blind reader |

The reader gets the page before and the page, new and old ones mixed, and is not told which is which. A turn on which nothing was refused for this reason counts, and is told.

### Result (27 December): failed, taken out

| | Result |
|---|---|
| L1 | **Fail.** 11 of 12. On the page with the Shadow Pursuer the model walked the party back to it |
| L2 | **Fail.** 8 of 12 pages tell that the person had gone (one of them unsure), 1 allowed. The hunt's page: 3 of 6 |
| L3 | **Pass.** No page, new or old, was read as denying the page before |

On the six other cases the new pages tell it 5 times, the old ones 3 times. Two of the twelve turns had no such refusal (goblin archer, Thal): the model aimed the act otherwise.

**Why.** The model is told the truth twice: the state lists Corvin at Cliff Foot, and the dice line says that he was left behind and did not follow. But the page before still has him within reach, and "Bram strikes Corvin" reads as a try. So it writes a missed blow, and a reason for the miss: he slips away. Better words in the reason do not reach this.

The wide rule (commit `4dcfe169b`; `play-left.fsx` needs that build) is out. The first part was to stay: it changes 2 of 77 saved pages, and its play showed no harm (sections 4 and 6). It is not shown to do good either: on its six plays 2 or 3 pages still tell that he is gone, and both old pages did.

**An idea, not built:** when nobody in the party has anything else to do, no page at all. Code answers, as it does for an unclear line in a fight (#297): "Corvin Slate was left behind at Cliff Foot. Go back to him, or do something else?" No model writes, so nothing can be made up. To count first: how many of the 44 acts were the whole turn, and what the reader is told when the page before had the foe beside them.

**Counted since, and it speaks against the idea.** On 21 of the 38 pages nothing but refused acts was done (`left-behind.fsx`):

- 11 are set lines of test stories, such as "We each strike at the nearest foe", played on after a flight. No player chose them there.
- 8 are the player-bot's. The bot answers a page that has the foe beside the party while the log has it elsewhere. "He was left behind" would deny what the player has just read. That is the fault of #541 (`next-door.md`), and a refusal is the wrong place to mend it.
- 2 are the hunt's one line.

So "44 acts on 38 pages" overstated the fault: it counted all these alike. Advice: stop here.

**Decided (the coordinator, 27 December): no code for an unproven gain.** The first part is out too, and the ticket waits in the Backlog. The bot's half, a foe told beside the party while the log has it elsewhere, belongs to #541.
