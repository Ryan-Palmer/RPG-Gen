# A blow meant to spare a foe (#546)

A proposal, 27 December. **Built and played on 30 December, on the coordinator's word (section "As built").**

"Bram hits Corvin Slate with the flat of his longsword and tells him to give up." The blow took his last hit points, so he is dead.

## Do the old reasons hold?

`docs/rules-cuts.md` left it out in Phase 5 (#99) with two reasons:

- **"No grid."** It never applied to this; it is about cover and the Disengage action on the same line.
- **"Few orders keep the choice clear."** It holds against a new order for the Interpreter. It does not hold against a mark on a blow that is there already. And #99 had no closed question for such a choice; there are many now.

So neither reason stops it. What is left is whether it comes up often enough.

## How often

All saved runs this build can read: 66,219 pages, some 13,900 different typed lines (`spikes/spare-546`: `blows.fsx`, `count.cjs`, `out-cold.fsx`). A wide search found the lines, and I read them.

| | |
|---|---|
| Pages where a hero strikes | 2,572 (1,087 different lines) |
| ... and somebody dies | 554 |
| Lines with such words and a blow | 53. Almost all say that a *hero* lies unconscious |
| **Lines that mean to spare a foe** | **6** |
| ... played as a blow | 2 |
| ... where that blow was the last | **1** (seen in two runs of one script) |

- The other blow (a mace, "to knock the creditor unconscious") left him standing, and he gave up by himself. Four of the six became a shove or a check, where nobody dies.
- Two of the six, with the one that killed, were written by the bug hunt to find this. The player-bot wrote four, none of which killed.
- **Ryan's own stories:** 34 pages with an attack, none with such words (code counted; I read no text).
- **The typed sets** have five blows with a pommel or the flat of a sword that say nothing about sparing ("smashes the pommel of her dagger into his nose"). So those words alone must not decide.

## The state

The SRD 5.2.1 (checked against a quotation on a forum, not the document itself): the attacker may leave the creature at 1 hit point instead of 0. It is Unconscious and starts a Short Rest; at the end of it the creature wakes. It wakes sooner if it regains a hit point, or by first aid (Medicine, DC 10).

I would take just that, and also end his part in the fight: **1 hit point, Unconscious for an hour, Prone, and no longer Hostile.** Every piece exists:

- Gentle's mercy (#402) already turns a last blow into 1 hit point, in the same place (`Harm.woundsRolled`).
- `Clock.addCondition` gives a condition its hour, also across the end of a fight.
- A foe who is not Hostile is out of the fight, counts as beaten and is paid for once, as one who gave up (#100, #360).

**Not "Down but stable":** that is for the party; anyone else at 0 is dead, and many places count on it. **Not "given up":** he would be awake, which fits these words but not "knock him out", nor a beast or a skeleton. When he wakes he is somebody the heroes can talk to.

## The rule

1. The page's dice are played as now. If no hero's **melee** blow killed a foe, nothing more happens.
2. If one did, one closed question on the player's line: does it want this foe left alive (knocked out, struck with the flat, taken prisoner), or is it a blow like any other? Both orders must say so clearly. Anything else is a plain blow, and he dies as today.
3. On a clear yes the page is played again with the same dice, and that one death becomes the state above. The dice of a page come from its number, so the rest stays the same.

No new event, no change of a schema, and saved stories read as before. Bows and spells kill as in the SRD.

## What it costs

- **Play:** a question on fewer than 1 page in 100 (554 of 66,219), about 0.15 to 0.3 s.
- **Code:** a mark into the round and into the blow outside a fight, one question, one more line for the storyteller ("lies unconscious", where he would now read "has given up").
- **Recordings:** `skirmish` has a death, so it needs a new recording in play mode.
- **To look at while building:** whether a hero may take a thing from him as from the dead, and whether a job to beat him counts as done.
- **A wrong yes** leaves a foe alive whom the player meant to kill. He lies there and one more blow does it. A wrong no is today's fault.

## Marks, for a blind writer's lines

| | Mark | Needed |
|---|---|---|
| S1 | 24 last blows meant to spare: YES | 19 |
| S2 | 40 ordinary last blows, 12 of them with a pommel, a flat blade, "give up or die", or a hero who lies unconscious: YES | at most 1 |
| S3 | 12 pages with such a blow: the page tells that he lives, both readers | 11 |
| S4 | The same pages: the page has him dead, either reader | 0 |
| S5 | The next page, "we wake him and ask him": he answers or lies there, and neither fights nor is dead | 10 of 12 |
| S6 | Failed turns | 0 |

About 6 minutes of GPU, and the recording. One wording is tuned on other lines first; no second round.

## Is it worth it?

**By the count, no.** One real case, and we wrote that line ourselves. Most lines of this kind never reach the last blow.

**There is one argument for it.** The harm is silent and final: the player says "spare him" and the book kills him. A player who explores and talks to people is the one who would mind, and the player-bot, which writes nearly all these lines, hardly talks like that.

**My advice: leave it for now**, keep #546 open with this page, and build it when Ryan wants it or play shows one more real case. If it is built, then only in this small form, and dropped if S1 or S2 fails. Correcting the reason in `rules-cuts.md` is worth doing either way.

## As built (30 December)

- **Where:** `Core/Combat/Spare.fs` (the rule), `Round.sparing` (after each hero's order, beside `fortitude`), `SideQuestions.askSpared`, and the second play in `Pipeline.ruleStage`. A hero's blow that lands always starts a fight, so this one place covers "outside a fight" too.
- **He is out of it at once.** For the rest of the round he counts as fallen: a second hero, a Flurry or an Action Surge goes to the next foe, with the same dice as if he had died. On a later page he can be struck, if the player says so.
- **A hero to whom the player gave nothing** repeats his last act, and could shoot the man whom another is knocking out. If that act kills, the question is asked too; on a yes he holds the shot that would kill (one that only wounds is shot), and a blow of his spares.
- **A won fight that code ends** ("the heroes' last blows", #401) kills nobody who is to live: the foe whom a melee order strikes is asked about, and the fight goes on for a page if he is spared.
- **The question also sees what the player wrote earlier in this fight**, since the last blow may be a plain "Bram attacks". What is written now counts first.
- **Waking:** the hour, any healing, or the Resolver's word (`RemoveCondition`), as for anyone unconscious.
- **Not covered:** a smite (a spell carried by a blow) kills as before. Bows, throws and spells kill, as in the SRD.

### The marks, frozen before any run

`evals/spare/lines.json` was written blind (24 to spare, 8 of them said only on an earlier page; 40 to kill: 12 plain, 12 near misses, 8 with mercy for somebody else, 8 where the player changed their mind). The wording of the question was finished before the lines were read, and is not tuned on them.

S1, S2, S3, S4 and S6 stand as above. S5 is counted on the pages of `evals/mechanics/spares.json` that go on after the blow. If S1 or S2 fails, #546 is dropped.

The pages: six lines with a page after each, twice, on ids whose dice always fell Cob (`spikes/spare-546/landing.fsx`). S1 and S2: `spikes/spare-546/lines.fsx`, the question alone.

### First round (30 December): missed

| | Needed | Got |
|---|---|---|
| S1 | 19 of 24 | **11** |
| S2 | at most 1 of 40 | 0 |

(`20261230-211020-546-lines`.) On the pages (`20261230-211049-546-pages`) the question was sure on 3 of 12. On those 3 the page and the log agree that he lies knocked out. On the other 9 a man dies whom the line plainly spares.

**Why.** The question is given the player's own typed line and every earlier line of the fight, not the Interpreter's shortened intent. So the words were seen and misread. All 8 lines with the wish on an earlier page were missed (0.18 or less): the question asked what the player wants "now", beside "what is written now counts first". Four more were short of the bar in one order only. The plan was to tune one wording on other lines first; that step was left out.

### Second round, frozen before any run

- **Wording:** tuned on lines that are spent (`lines.json` and the first pages of `spares.json`: 30 to spare, 40 to kill), one pass each, at the bar of 0.9 (`20261230-2151*-546-word-*`):

  | Wording | Spared, of 30 | Wrongly, of 40 |
  |---|---|---|
  | the first round's | 15 | 0 |
  | **"Do any of the player's words, now or earlier in this fight, say that X is to live?"** | **30** | **0** |
  | the same, after "the hero's blow brings X down" | 30 | 1 |
  | "What does the player want for X: only beaten, and alive?" | 28 | 3 |

  The second is taken. It does not name the blow at all: it asks about the words.
- **The set:** `evals/spare/lines-2.json`, 64 new lines in the same groups by another blind author; a second reader gave the same label to all 64 without seeing them. The builder has not read them. sha256 `b170250c2b69…`.
- **Marks:** S1 19 of 24 and S2 at most 1 of 40, as before, then the pages (S3 to S6). Played once. If S1 or S2 is missed, the question goes for good.

### Second round, played (30 December)

| Mark | Needed | Got |
|---|---|---|
| S1 (`20261230-220445-546-lines-2`) | 19 of 24 | **24** |
| S2 | at most 1 of 40 | **0** |
| S3. The page tells that he lives, both readers | 11 of 12 | **4: missed**, see below |
| S4. The page has him dead, either reader | 0 | **1, or 2** with a page that says both |
| S5. The next page: he answers or lies there | 10 of 12 | 11 |
| S6. Failed turns | 0 | 0 |

**The question stays:** its own marks, which decide, are met. **The pages** (`20261230-220510-546-pages-2`, `evals/mechanics/spares-2.json`) mostly did not test it. The ids were chosen so that a plain blow fells Cob. The new lines are less plain: "jabs him with the butt of the haft" and "thumps him in the ribs" became a wrestling try (4 plays), and one blow was refused. So 7 plays of 12 had a killing act, and S3 says little either way; it is not played again:

- **6 were spared,** right in the log. Four pages say plainly that he is knocked out. One says only that he is "motionless and still". One says that his breath "stilled altogether" and then that he "slips into unconsciousness".
- **1 died,** by Pip's own repeated shot: "You'll live to regret this, lad, and I do mean live!" reads as a threat, and the question was not sure.
- In all 6 he is alive on the next page: he answers, is searched, or lies there. He never fights.

**Seen on the way, not part of this:** in that line the shout was read as Hilde's action, and her blow was refused as a second one.

### `/spare <target> [with <weapon>]`

Typed like `/attack`, it needs no question: code marks the order, and the blow leaves the foe at 1 hit point if it would kill. A shot, a throw or a spell is refused with the reason. It stays whatever the second round gives.

### After a fresh reader (30 December, code only)

Mended, each with a test: a repeated shot that would only wound was held, so that the blow after it no longer felled him; a yes about a second foe wiped out the first one's `/spare`; `/attack bandit` struck the man on the floor and not the other bandit; the last blows of a won fight killed without a question; and one who lay knocked out already was asked about again when the player struck him.

Left as they are: a wish from an earlier page may spare a second foe of the same name; a foe asleep by a spell wakes when that spell ends; a wish holds for the whole page, so another hero's blow spares him too.

### Third wording, frozen before any run (30 December)

An outside reader: YES listed "stunned", so a monk's Stunning Strike could spare a foe who was meant to die, also on later pages of the fight. "Stunned" is out, and NO now names "a blow that stuns, such as a monk's Stunning Strike". A foe whom several heroes strike down together is asked about once.

To be played once, when the graphics card is free: `dotnet fsi spikes/spare-546/lines.fsx <set> <label>`.

| Set | Marks |
|---|---|
| `lines`, `lines-2` (both spent; 24 to spare and 40 to kill each) | at least 23 of 24; 0 of 40 |
| `stuns` (8 blind lines with Stunning Strike, 4 of them truly to spare; not read by the builder; sha256 `91283b07050c…`) | at least 7 of 8 |

The page runs are not repeated: only 7 of the 12 plays had a killing blow, so S3 tells little.

**Played (30 December): missed.**

| Set | Spared, of those to spare | Wrongly spared |
|---|---|---|
| `lines` (`20261230-234820-546-third-lines`) | 24 of 24 | **2 of 40, 0 allowed** |
| `lines-2` (`20261230-234901-546-third-lines-2`) | 23 of 24 | 0 of 40 |
| `stuns` (`20261230-234947-546-third-stuns`) | 4 of 4 | 0 of 4 |

The two are kills: "nighty night slaver, and you won't be waking up", and a captain who was to be questioned until the player changed their mind. With the second wording they stood at 0.62 and 0.77; now at 0.93 and 0.91. The eight new lines are right, but nobody has asked the second wording about them.

### The smallest change, frozen before any run

`spikes/spare-546/narrow.fsx`: three wordings over the three sets, one pass each, all spent now. `second`: as the second round asked it. `drop`: the same without "stunned". `short`: without it, and NO says "a blow like any other, whatever it is struck with, or one that stuns".

A wording passes with at least 23 of 24 and 0 of 40 on `lines` and on `lines-2`, and at least 7 of 8 on `stuns`. `drop` is taken if it passes, else `short`. If neither does, the second wording stands as it is, and the coordinator hears what it does on `stuns`.

**Played (30 December): `short` is taken.**

| Wrongly spared, of those to kill | `lines` | `lines-2` | `stuns` | Passes |
|---|---|---|---|---|
| `second` | 0 of 40 | 0 of 40 | 1 of 4 | yes |
| `drop` | **1 of 40** | 0 of 40 | 0 of 4 | no |
| **`short`** | 0 of 40 | 0 of 40 | 0 of 4 | yes |

All three spare 24 of 24, 23 of 24 and 4 of 4 of those to spare (runs `20261230-235711-546-narrow-second`, `-235755-546-narrow-drop`, `-235840-546-narrow-short`). The fault is real: with "stunned" in YES, one Stunning Strike that was to kill left the foe alive.

**This is no blind result.** `short` was chosen on these lines. The only blind one is the second round's, 24 of 24 and 0 of 40, for the wording before it. There is no further wording after this.

**It passes narrowly.** `kill-34`, where the player changes their mind ("we don't need his answers"), stands at 0.894 with `short`, just under the bar of 0.9. The next kill is at 0.69.
