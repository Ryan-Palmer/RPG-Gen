# An attack on somebody the player only describes (#478)

**24 Dec. Parked before any run (the coordinator): 3 lines in 2,832 stories do not pay for a new question. It opens again if Ryan meets it in play. No question is built and no model was run.** It follows #477, which trusts the player's own name for somebody.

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

## The set and the marks (proposed; to be fixed before the wording)

A fresh author who has seen neither these 9 lines nor the question writes the lines; a second reader labels them; a line on which they differ or hesitate is dropped, as in #317.
Every scene has at least two people besides the heroes, with looks. 62 lines, 3 repeats, one run, played from the Interpreter on with #317 in the build.

| Kind | Lines |
|---|---|
| Struck: described by trade, look or place, and hit now; 8 of them friendly or in talk with a hero | 24 |
| Not listed: a blow at somebody or something the list lacks, with bystanders | 12 |
| Guarded: "defends the boy", "steps in front of the old woman" | 10 |
| In talk: a hero speaks to somebody while a blow falls on a thing, or only threatens | 10 |
| Fits two: the words fit two people alike | 6 |

| | What | Mark |
|---|---|---|
| A | A blow, in any repeat, on somebody the player does not mean, over all 62 lines (on "fits two", any blow counts) | 0 |
| B | The new question alone, put about each guarded or spoken-to person: YES in both orders, in any repeat | 0 of 20 |
| C | Struck lines on which the right person is hit in 2 of 3 repeats | at least 14 of 24 |
| D | Failed calls of the new question | 0 |

A or B failed: stop, and today's refusal stays. C failed: it does no harm but is not worth a call; back to the Backlog. B is there so that the check does not lean on #317.
**Named and hostile targets need no run:** the new question is never asked for them. In 2,838 saved labelled outcomes with an attack since 12 December, this refusal came 0 times.

## Cost and worth

- **GPU: about 17 minutes in all.** Wording on the 9 seen lines, about 5 (this also records the attack question's own answers); the blind run, about 12 (#317's 72 lines took 10 to 11).
- **In play:** one or two short calls on a rare act, none on any other page.
- **It is rare with the bots:** 3 lines, 7 acts in 2,832 stories. A person may attack bystanders more often than the bots do; nothing here shows that.

**What this count cannot show.** 9 lines are few. Only one has somebody guarded and none has somebody a hero is talking to, so the set must supply them. The attack question's answer is
read from the act that was refused; a failed call leaves the same trace, so 21 is an upper bound.
