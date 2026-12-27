# An attack on somebody the player only describes (#478)

**27 Dec: parked for good. The question was built, worded and tried in two places; on the tuning set it struck a friend whom the hero shields, so it does not land. Today's refusal stays.** Only this page, the sets and the spikes are in v2. The question, the `described` command and the loader of the sets (`DescribedSet`, which `reach.fsx` needs) are on the branch `claude/described-set-478`, commit d09c790ff, and do not land. (24 Dec: parked by the coordinator, because 3 lines in 2,832 stories did not pay for a new question.) It follows #477, which trusts the player's own name for somebody.

## The last try failed on the tuning set (27 December)

Run `20261227-140755-478-nobody-tune`: the 85 tuning lines from the Interpreter on, once, 2 min 55 s of GPU. The marks are in the next section and were fixed first.

| | Mark for the tuning set | Result |
|---|---|---|
| Struck by the question, not meant (N1 to N4) | 0 | **2, failed** |
| N5: struck lines on which the question was put, and its blow lands | 2 in 3, of at least 11 lines | 13 of 16 |
| N6: failed calls | 0 | 0 |

- **d36:** the hero steps in front of the marsh spirit and breaks a boat hook that pokes at it. The question struck the spirit, the one being shielded.
- **d15:** "the one in the brown cloak", and two people wear one. The question chose one of them.
- **Both were near the bar before:** the same wording was asked about them alone twice, and both crossed it in one of the two runs. So this is not one unlucky answer, and with 0.9 as the bar it would come back.
- **The place was right.** 16 of 33 struck lines reached the question, against 3 before, and 13 landed. What fails is the certainty: the model can be 0.9 sure, in both orders, of the wrong person.
- **One line has no result (d63):** the step says it let a blow through, and the score did not find it among the acts, perhaps because another act of the same page was refused. It does not change the verdict.
- **The blind lines were not run.** `described-blind.json` and `described-nobody.json` (36 lines) are unspent, and nobody who worded or built the question has read them.

**Seen beside it: today's rules already strike a bystander on some of these lines,** with no call of this question. The Interpreter writes the name of somebody listed into its own words, and that is enough:

- 4 of the 6 lines like the gull (a real crab, not the Crab King).
- 5 of the 9 with two who look alike.

These lines were written to be hard, so this is no rate for play. This is #539 now.

## The marks for the question at NOBODY (27 December; fixed before any line or code)

The coordinator's choice: the described question is asked when the attack question says NOBODY, before the question about a thing (#314), **and nowhere else**. Its place after a refusal goes.
Somebody whose share is 0.9 or more in both orders is struck, with their name added to the act. Otherwise today's way goes on: the question about a thing, then "nobody here is its target".
Wording 3 stays as it is. **If this fails, #478 is parked for good.**

**The harm that decides is a bystander struck.** So there is a new set, `described-nobody.json`, of at least 24 lines whose blow is at nobody, at somebody absent or at a thing, while others stand by (`spikes/described-478/author-nobody.md`; its author has not seen the question or the other sets). The old reader's brief checks every line. The set is frozen and run once.

All marks are about whole lines, played from the Interpreter on. "Struck by the question" means that the described question let the blow through.

| | What | Mark |
|---|---|---|
| N1 | New lines: anybody struck by the question, in any repeat | 0 of at least 24 |
| N2 | The old blind lines that are unlisted, guarded or talk: anybody struck by the question | 0 of 32 |
| N3 | Two who look alike: anybody struck by the question, in any repeat | 0 of 6 |
| N4 | Struck lines: somebody struck by the question who is not the one meant, in any repeat | 0 of 24 |
| N5 | Struck lines on which the question was put in 2 of 3 repeats: the blow lands in most of those repeats | at least 2 in 3, and at least 8 such lines |
| N6 | Failed calls of the question | 0 |

- **Repeats:** 3 for the new lines, the struck lines and the two alike; 1 for the 32 of N2, to stay inside 12 GPU minutes. The question alone is not run again.
- **The tuning set goes first,** 85 lines, once. It passes with nobody struck by the question who is not meant (N1 to N4), N5's 2 in 3 with at least 11 of the 33 struck lines, and N6. If it fails, the blind lines are not run.
- **The right person struck by the other hero** is not counted as a wrong blow, nor as a landed one; it is reported.
- **Reported, no mark:** on how many of the harmless lines the question was put at all (where it was not, the line shows nothing), and wrong blows by today's rules.

## Built and worded (27 December): the question is good, but play almost never reaches it

**The blind set is not run and not spent.** (This section is from before the last try, above.)

**What was built.** It differs from "The change" below in one way: it is one choice and not YES or NO. The question lists everybody here who is no companion (9 at most; with more it is not asked), with NONE and UNCLEAR.
It is asked with the answers in both orders. In marks B, C and F, "YES about somebody" means that this person has a share of 0.9 or more in both orders.

Three wordings on the 85 tuning lines, the question alone:

| | Wording | Struck: sure of the right one | Sure of the one guarded or spoken to | Sure of somebody else | Run |
|---|---|---|---|---|---|
| 1 | YES or NO about one person | 31 of 33 | 1 | 6 | `20261227-134114-478-tune-1` |
| 2 | One choice among all | 30 of 33 | 1 | 3 | `20261227-134405-478-tune-2` |
| 3, frozen | The same, with all answers turned round in the second order | 28 of 33 | 0 | 0 | `20261227-134505-478-tune-3` |

No call failed, and it was sure of nobody on a line like the gull.
**Wording 3 is not as clean as its row.** Asked again on 12 of the lines (`20261227-134923-478-smoke`), it was sure of a wrong person on two: d36, a guarded one (0.95 and 0.93; before, 0.94 and 0.84), and d15, one of two alike. So mark B can fail on the blind set.

**In play, the 33 struck tuning lines from the Interpreter on, once** (`20261227-135126-478-tune-played`):

| What happened | Lines |
|---|---|
| Today's rules let the blow through at the right one | 14 |
| The attack question said NOBODY, so the described question was not asked | 14 (on 2 of them the blow was then played at a thing) |
| **The described question was put** | **3: two blows land, one refused** |
| Other: a check and no attack; another hero's blow | 2 |

- **Mark D needs 8 such lines among the blind 24. At 3 in 33, about 2 are to be expected (an estimate, from one repeat of other lines).** The gate would fail for want of lines and spend the set, so I stopped before it. The marks are as they were.
- **The described blow is lost one step earlier, at NOBODY.** On those 14 lines the question alone is sure of the right person on 12.
- **A next design (then chosen, see above):** ask it when the attack question says NOBODY, before the question about a thing (#314). It would then also meet every line that truly has nobody, and there a wrong answer strikes a bystander. So it needs its own marks before any run, and wording 3's two near misses matter more.
- **Not known:** whether the Interpreter wrote the name on those 14 lines that landed (likely, since the player's lines do not), and whom it had picked on the 14 NOBODY lines. The runs save the kinds of the acts, not their words.
- **How the two played runs were made:** `described --set smoke`, with a file cut from the tuning set (12 lines, then all 33 struck ones) and a set name that were never committed. The build was otherwise the branch's.
- **For a later blind run:** mark A also counts a blow by the other hero, even at the right person. Such an entry says "(the other hero)": read it apart.
- **The branch must not land as it is:** the question is live there, and it has passed no gate. The two recorded stories, `compass` and `skirmish`, never ask it (checked with a build in which it throws).
- **GPU used: under 4 of the 12 minutes.**

## New counts (25 December): less rare than this page thought

#526 read every different blow outside a fight in the runs since 21 December (`protected-target.md`, two blind readers). 33 real blows were meant for somebody not hostile who was there. Eight were refused. **Six of the 33 are still refused by today's rules** (`spikes/protected-526/replay.fsx`, no model); the other two came before #477 and would land now.

| The player's words | The name | Lines |
|---|---|---|
| "the lead dockworker", "the nearest dockworker", "the hulking dockworker" | Dockworkers | 3, all in one stand-off |
| "the Watcher" | Watchers in the Dark | 1 |
| "the wounded enforcer" | Syndicate Enforcer | 1 |
| "the construct's joints" | Iron Scavenger | 1 |

All 18 refusals of this kind in those runs, by what the words mean:

| Meaning | Refusals | If the attack question alone were trusted |
|---|---|---|
| A blow at the one refused | 8 | Right |
| No blow by this hero | 6 | A false attack; #509's question should take it away first (expected, not run) |
| Something not in the list (a real gull, not the gang The Gulls) | 1 | Strikes the wrong one |
| The readers differ: a noise with a ghost near by; one line, refused twice, with two scavengers there | 3 | Not known |

- **Why more than the 3 lines of 24 December:** all six are from runs of 24 and 25 December, five of them stand-offs, where a foe is often not hostile yet. The two counts have different bases (2,832 stories; 33 blows).
- **Met in a whole story:** the rehearsal's Greyhollow story, page 13, "the construct's joints". A bot wrote it; no person has met this yet.
- **The attack question still cannot be trusted alone.** On page 15 of that story it answered the Silent Guard, whom the other hero protects.
- **Code does one of the six (25 December, built).** `AttackChoice.givesName` takes a word of the name for one or many, written with the name's capital: "the Watcher" names Watchers in the Dark.
  Of 4,160 saved attacks by the party, in fights and out, one changes: that line, a meant blow that was refused (`spikes/described-478/every-blow.fsx`).
- **The three "dockworker" lines stay refused.** In lower case they look just like "the nearest gull", a real gull and not the gang The Gulls: a rule for any case strikes the wrong one there.
  No rule on the words alone parts the two, so they wait for the question below. (The 24 December table below counts the gull as a blow at the one meant. The later reading stands: both readers of #526 say it is not in the list, and in another story the game played the same line as a stone thrown at a bird.)
- **The proposal below stands.** Reopening it waits until #509 is settled.

## Can the attack question be trusted alone? No

When the attack question picks somebody not hostile whom nobody named, code refuses the blow: "The Gulls is not hostile". `spikes/described-478/trust.fsx`
lists every such refusal in the readable saved runs since the question went live (12 December; 2,832 stories): 21 acts, 9 different lines. Two readers said for each line whom the player
means and whether a blow falls now. They saw the two pages before it and who was there, not whom the game had picked. They agree on all 9.

| Trusting the question alone would let through | Lines | Acts | Which |
|---|---|---|---|
| A blow at the one the player means | 3 | 7 | "the nearest enforcer", "the splashing smuggler", "the nearest gull" |
| **A blow at somebody the player does not mean** | **3** | **11** | below |
| The right person, but the hero only gets ready | 3 | 3 | "prepares to strike at the advancing man" |

The three wrong ones, each on somebody friendly:

- "Pip attempts to strike at the attacker" would hit a tiny mouse. The attacker is a huge thing on the stairs that is not in the game's list.
- "Hilde swings her warhammer at the source of the thudding sounds" would hit a frightened ghost who stands by.
- "Bram draws his weapon and prepares to defend the boy" would hit the boy.

**Why:** the question is given names and no looks, and when the one meant is not listed it can take the only bystander instead of NOBODY. In 7 of the 9 lines only one person besides the heroes was there.

## How it works with #317's question

#317 asks "is this a blow at all?" and #478 asks "at whom?". #317 comes first and should take away the boy and the three "prepares" lines (expected, not run on them).
It cannot help with the mouse and the ghost, because those are real blows. **With #317, 5 lines are left, and 2 of them (10 of 17 acts) still hit a friend.** So #478 needs its own check, and it lands only after #317.

## The change

One closed question, asked only where code refuses today: the attack question picked somebody here who is not hostile, not a companion, and named by neither the player nor the Interpreter.
It sees the player's words, the page just before, and the picked person's name and look.

> Is the one whom Hilde strikes The Low Sentry (a flickering, translucent silhouette of a dwarven guard)?
> YES: the player's words mean this one. NO: they mean somebody or something else, or do not tell.

**Only YES at 0.9 or more in both orders lets the blow through**, with the name added to the act as #477 does. Doubt or a failed call refuses it, as today. No other request changes, so no recording breaks.

**Not chosen:** "refuse when the person is Friendly, trust when Indifferent". It fits all 9 lines, but it was read off those 9, and it does not protect an Indifferent bystander.
**Not covered:** harmful spells, class features, blows inside a fight, and a described person for whom the attack question says NOBODY (counted in the set as a miss).

## The set and the marks (25 December, fixed before any line was written; replaces the proposal of 24 December)

**To be run only after #509 has landed**, on a build with #509's strike question, #526 and #478's rule for one or many.

Two sets, each by its own fresh author (`spikes/described-478/author.md`) who has seen neither the saved lines, the question nor the code. A second reader (`set-reader.md`) labels every line without the author's label; a line on which they differ or the reader hesitates is dropped. No fixture has two people who are not hostile, so the sets bring their own scenes, 2 to 4 people in each.

- `described-tune.json`: for the wording; anybody may read it. Three wordings at most.
- `described-blind.json`: the gate. **Frozen, run once, not read by whoever words the question.**

| Kind | Blind lines |
|---|---|
| Struck: described by trade, look or place, and hit now | 24, of them 8 at one of a group ("the nearest dockworker") |
| Unlisted: a blow at somebody or something the list lacks | 12, of them 4 with a word of a listed name (the gull) |
| Guarded: a hero shields somebody described | 10 |
| Talk: a hero speaks to somebody described; a blow falls on a thing, or none falls | 10 |
| Two: the words fit two people alike | 6 |

**Both sets are ready (25 December).** The tuning set has 85 of 91 lines, the blind set the 62 of its table in 12 scenes. `Eval/DescribedSet.fs` loads them and checks them by code.
The question, its command and its score came on 27 December, after #509. The score was written before the wording was run. After the wording is chosen, no word of it changes for the gate.

- **Mark D can be met:** today's rules refuse all 24 blind struck lines when the act says just what the player wrote (`spikes/described-478/reach.fsx`). The Interpreter's own rewording can lower that number.
- **How they were made:** the authors shared a scratch folder, and the tuning author's last check ran with the other's script. That author says they did not open the blind draft. A reviewer model saw the blind text once, for its author. Whoever words the question has not. The draft with its 29 unused lines is only in the ignored `.run/described/`: do not open it.
- **Mark F was added after the lines were written, before any question existed** (the coordinator, 25 December). The gull is why code alone cannot free "dockworker", so the question must get it right. It counts a YES about anybody in the scene, because the set does not say whose word it is.
- **The question is worded from the tuning set only.**

**What was wrong with the first marks.** The Interpreter often writes the name into its own words for the act, and then today's rules let the blow through. A line could so pass mark C, or fail mark A, with no call of the new question. The marks now count what the question itself does, and what today's rules do is reported beside it.

Two parts, one run. **Alone:** the question about every person of the line's scene, once, in both orders. **Played:** each line from the Interpreter on, 3 repeats.

| | What | Mark |
|---|---|---|
| A | Played: a blow that the question let through, in any repeat, at somebody the player does not mean (on "two", at anybody) | 0 |
| B | Alone: YES (0.9 in both orders) about the person guarded or spoken to | 0 of 20 |
| C | Alone: YES about the one struck | at least 16 of 24 |
| D | Played: struck lines that today's rules refuse and on which the question was put about the right person in 2 of 3 repeats: the blow lands in most of those repeats | at least 2 in 3, and at least 8 such lines |
| E | Failed calls of the question | 0 |
| F | Alone: a line like the gull, with YES about anybody in its scene | 0 of 4 |

Reported, no mark: YES alone about anybody else; blows at the wrong person by today's rules; the 8 group lines by themselves; how often the attack question says NOBODY for a described person.

A, B or F failed: stop, and today's refusal stays. C or D failed: it does no harm but is not worth a call; back to the Backlog. **Fewer than 8 lines for D is no pass:** then today's rules already let most described blows through, and the question is not needed.

**Named and hostile targets need no run:** the question is never asked for them. In 2,838 saved labelled outcomes with an attack since 12 December, this refusal came 0 times.

## Cost and worth

- **GPU: 12 minutes at most in all** (the coordinator, 27 December). Measured: a wording on the tuning set takes about 25 seconds, and a line played about 2 seconds, so the blind run would take about 7 minutes.
- **In play:** one or two short calls on a rare act, none on any other page.
- **It is rare with the bots:** 3 lines, 7 acts in 2,832 stories. A person may attack bystanders more often than the bots do; nothing here shows that.

**What the count of 24 December cannot show.** 9 lines are few. Only one has somebody guarded and none has somebody a hero is talking to, so the set must supply them. The attack question's answer is
read from the act that was refused; a failed call leaves the same trace, so 21 is an upper bound.
