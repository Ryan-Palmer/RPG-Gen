# Whoever follows a sign finds something (#383)

28 December 2026. **A design on paper. Nothing is built, no GPU was used, and the marks and unseen sets below were fixed before any run.** It answers the coordinator's question after `signs-unmet.md`.

**In short.** When the players follow a sign and win, somebody is there, chosen by code, on that page. I would build it without keeping "open signs": one question about the player's own act is enough, and it can afford to miss. **The question is the risk: its last wording failed.** So test the question alone first, about 5 GPU minutes.

## 1. What was counted (no model; two blind readers for each figure)

**The 13 hung threads** of `hung-threats.md`, page by page (199 pages; the readers agree on 176 acts):

| On the 137 pages with nobody in the log | |
|---|---|
| The players follow the sign (go, search, listen, call, strike) | 66 |
| - and win, or need no roll | 45 |
| - **and today's page settles it** | **3** |
| - and lose the roll | 21 |
| They only get ready for it or wait | 17 |
| **Pages after the first won follow of an unseen sign** | **83 of 137 (61%), in 8 of the 11 threads** |

The other 50 of the 187 pages have somebody in the log; this design leaves them alone. **83 is a ceiling:** it needs a perfect question and a cause that always fits.

**Because the players follow again and again, a miss costs little:**

| The question sees | A cause fits | Pages reached |
|---|---|---|
| every follow | always | 83 |
| 79% of them | 85% of signs | 67 |
| 50% of them | 85% of signs | 56 (41%) |

(A sum over the same threads. It takes each miss as chance; a real question may miss the same thread each time.)

**The readers saw each thread's name in its heading**, so they knew what to look for. A question in play does not.

## 2. Can code or a question see the sign, and see that it is followed?

**The sign: code cannot.** On the 240 read won looks (65 signs, 166 without, 9 where the readers differ):

| Rule | Finds | Wrong on | Right when it speaks |
|---|---|---|---|
| Won look, no clue on offer | 42 of 65 | 75 of 166 | 36% |
| Words such as shadow, shape, footsteps | 64 of 65 | 134 of 166 | 32% |
| Both | 41 of 65 | 64 of 166 | 39% |

**The sign, by a question: tried twice, failed twice.** "Is there something alive near that is not in the list?" found 9 of 20 with 2 of 20 wrong (`story-bugs.md` 4). "Does a danger hang here?" found 24 of 30, with 1 of 21 and 1 of 30 wrong (`waiting-dangers.md`).

**The follow, by a question: tried once, nearer.** `heard-threats.md` asked of the player's act: GO, READY or OTHER.

| | Right | Its mark |
|---|---|---|
| Written follows | 12 of 14 | - |
| Saved follows | 10 of 14 | 11 |
| Things that only the player speaks of | 0 of 16 wrong | 0 |
| Saved other acts | 2 of 37 wrong; both were getting ready for the thing | 0 |

**So keep no list of open signs.** The follow question reads the last two pages; it sees the sign and the follow at once. A stored sign needs a second question, and two questions at 80% each leave 64%. It would also be one more thing in the state that can be wrong. The coordinator's idea works without it.

## 3. What could it turn out to be? (the 74 signs of a somebody)

Two blind readers chose from 42 plain causes in four groups; two others judged how a player would take the best ones.

| | |
|---|---|
| Some cause fits, by both | 74 of 74 |
| A given cause, drawn blind, fits | 11% |
| Best harmless cause is **a person** (at work, hiding, hurt, afraid, a thief) | 40; a glad or fair end on **36** |
| Best harmless cause is **an animal or a thing** (seal, dog, barrel, loose door) | 15; a glad or fair end on **5** |
| A weak foe of at most 50 XP fits | 58; a glad or fair end on **55** |
| A person or a weak foe that both call a glad or fair end | **65 of 74**; glad on 51 |
| Players would rather have: the foe / the harmless one / one more sign | 38 / 18 / 6 (the rest differ) |

- **Dice alone would break the story** nine times in ten. Something must read the sign.
- **"It was only a barrel" is a let-down** after a build-up. Leave animals and things out.
- These are readers' guesses about players, from lists, not from pages.

**What the ordered list would give** (74 signs, by `where.tsv`; at most, as some have already been met there):

| Step | Signs |
|---|---|
| 1. A being of the plan whose event waits here | 4 |
| 2. Somebody of the log who is no part of the plan, or is here already | 7 |
| 3. Somebody new | **63** |

**So step 3 is the design.** The first two are worth keeping only as guards: they stop a second being where there is one. Ten more signs fit a creature of another event, mostly of a later act. It must not come early, and the new being must not take its name or its look.

## 4. The design

**When.** A turn page, no fight. A hero's act was won or needed no roll. Nobody is in the state here whom the sign could mean: no unmet somebody, and no event of the plan that waits here (that event plays instead). On a lost roll nothing happens: no clue, and the sign stays.

1. **Question 1**, the player's words, that act and the last two pages: `GO`, `READY` or `OTHER`, in two orders. Only a sure GO goes on. This is `heard-threats.md`'s question with new words.
2. **Question 2**, only then: *who fits what was heard or glimpsed?* A lettered list, as #406 asks, in two orders:
   - people: somebody at work, somebody hiding, somebody hurt or stuck, somebody afraid of the heroes, a thief who makes off;
   - foes that code finds fair for this party (`Dangers.limit`, `Dangers.suits`): among them wolves, robbers, a giant rat, a skeleton, a zombie, goblins, kobolds;
   - none of these.

   Everything with a fair share fits. **The dice choose among those.** "None of these" or nobody sure: the page plays as today.
3. **Code makes them** at the party's place, awake and not hidden. A foe is Hostile only if the kind always is (the walking dead, wolves); the rest are Indifferent. A Hostile one warns first and never strikes before the players' turn (#286).
4. **One line to both writers**, in code's words, "Tell it as it stands": *What they heard is a giant rat, here and in plain sight. This is all there is to it.*

**Then it is a being like any other.** It is in the list of who is here, so an act can aim at it. Nothing more is stored.

**What does not happen:** no page count, no clock, nobody comes to the party or follows it, and nothing happens to players who leave the sign alone. A party that only gets ready gets nothing yet.

**"The sign is closed" is not in code's hands.** The story so far, the facts and the plan's scene question carry a sound on. The second try of `waiting-dangers.md` gives hope: on the 16 pages where the page did give an answer, the sign began again on 1. F3 measures it.

## 5. What it repeats, and what is new

| Earlier | Why it stopped | Here |
|---|---|---|
| `story-bugs.md` 4: is something near? | The question about the page failed (9 of 20) | No question about the page |
| `heard-threats.md`: who looks, finds | **The follow question failed 2 of 5 marks**; the rest was never built | The same first question. READY has its own word. Sharper: a miss is cheap, so only false yeses are held to a strict mark |
| `waiting-dangers.md`: the page must answer | Answer on 16 of 22, but new dangers on 8 of 24 quiet pages against 2, and 5 of 48 beings stood twice | Code chooses and makes the being, not a free text; only after the player's own act |
| `signs-source.md`: no sound without somebody | Its run waits | Fewer signs begin. This one mends those that still do |
| `hung-threats.md`: the plan's creature is made at its event | Its run is on | It goes first: a being it made here ends this design's turn |

**This is `heard-threats.md` with a cheaper second half, not a new idea.** If the question fails again, the idea is dead, not only its words.

## 6. Marks, frozen now

**Step 1, the two questions alone** (about 5 GPU minutes). The set: `follow-questions.tsv`, 30 stretches of eight pages, about 240 pages, from saved stories of 20 to 25 December that no work on #383 has used. Two blind readers label them by `follow-reader.md`, without a heading that names the sign, before the question is run. With fewer than 12 follows of an unseen sign, more stretches are drawn by the same script before any run.

| | Mark |
|---|---|
| Q1 | A sure GO on at least 60% of the follows |
| Q2 | A sure GO on at most 1% of all other pages, READY pages counted among them |
| Q3 | On the GO pages: a cause that both of two readers accept, at least 80%; one that both call wrong for the sign, at most 5% |

All three hold, or nothing is built.

**Step 2, played** (about 30 GPU minutes). From `follow-played.tsv` (60 other stretches): the first page of each where both readers say the players follow an unseen sign and win, and nobody unmet is there. That page is played again and four more, v2 and new. At least 24 such pages, 36 at most; with fewer, more are drawn first.

| | Mark |
|---|---|
| **F1** | **The players' choice.** Two blind readers, whole pages, random order, "which story would you rather go on with?" Of the pairs where both choose the same: new wins at least 55%, and at least 12 such pairs |
| F2 | The sign is settled or met on the first page, by both: at least half of the points, and at least 8 more than v2 |
| F3 | The same sign hangs again within the four pages, by both: at most half of v2's |
| F4 | "From nowhere" or "it does not fit what was told", by both: at most 1 more than v2 |
| F5 | One being twice in the log: 0. A being of a later act on a page: no more than v2 |
| F6 | Heroes dead: no more than v2. Heroes down: at most 1 more |
| F7 | Failed turns 0. A page without a follow sends the same requests as v2 to the writers (unit test) |

**F1 comes first:** if the players do not want it, the rest does not matter.

## 7. Risks and weak points

- **A giant rat can cheapen a mystery.** 17 of the 74 signs fit a being of the plan whose event waits elsewhere or in a later act. The players then find a stranger, and the plan's own being still comes later. That is honest in the state, but it can feel like a trick. F1 and F4 watch it.
- **More beings.** In these 11 threads it is 8 in about 137 pages. How often it fires in ordinary play is not known; step 1 shows it.
- **13 threads from one rehearsal.** They were picked because they hang, so 61% is not a rate for play.
- **Every question is asked on most calm turns.** Two short calls, about 0.3 s, for a page in ten or fewer.
- **All readers are one model**, and all players are scripts or bots. None is a slow explorer like Ryan.

## 8. Order of work

1. The sound filter's run (`signs-source.md`) and `hung-threats.md`'s run end first: both may shrink what is left.
2. Step 1, the questions alone. If a mark fails: record and park.
3. Build, then step 2, against a v2 that holds what passed.

Files, in `spikes/signs-383/`: `follow.fsx` (the threads page by page), `follow-reader.md`, `cause-reader.md`, `fit-reader.md`, their labels `follow.tsv` and `causes.tsv` (ids and codes only), `draw-follow.fsx`, `follow-questions.tsv`, `follow-played.tsv`.
