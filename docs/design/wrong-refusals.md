# Acts refused for a wrong reason (#456)

24 December. Built on `claude/wrong-refusals-456`; all marks pass (Results, at the end). `spikes/wrong-refusals/count.fsx` over 18,782 turn pages of saved runs since 20 December (all bots, many of them silly or cheating lines; the same line is often played many times). One reader, a model, sorted the lines.

## "X has no Y": the object check

A question copies the object that each actor handles from the player's words. `Objects.check` (Core) then refuses the **whole act** when the words mark it as the hero's own and no name on the sheet matches.

Asked again by today's v2 with the same words, the check still refuses 77 different lines (224 pages):

| What it is | Lines | Pages | Example |
|---|---|---|---|
| Right: the hero has no such thing | 24 | 62 | "her Sunblade" |
| **The words are no carried thing** | 18 | 38 | "their boat" (somebody else's), "demand their business", "her ribs", "the sludge from his eyes" |
| **The act does not need the thing** | 11 | 47 | "finishes his sketch and looks toward the stairs": the look is refused |
| **Another word for what the hero holds** | 3 | 9 | "her steel" (a shortsword), "her light" (a torch) |
| Another kind of weapon | 4 | 14 | "her axe" (a warhammer): #416 decided that this is refused |
| A page may have told of the thing, the sheet has not got it | 17 | 54 | "her light", "his flute"; not judged |

So 32 of the 77 lines (94 of 224 pages) are wrong. Causes, all in `Objects.fs`:
- The list of general words (`heldAs`) is short: no "steel", no "light" for a torch.
- Nothing asks whether the act needs the thing. The check has the act (`Intent`) and does not read it.
- "Their" counts as the hero's own even when the line says "we", and the lists of body parts and dirt are fixed words.

"Hilde has no weapon", with a warhammer at her side, is **mended already** (#278, 22 December). The marks of #382 met it because they replay saved readings, and the refusal is saved in the reading. The same is true of all 24 refused acts of that set, so "4 of 9 misses were wrong refusals" is about builds of their day, not all about today's.

## "The opponent is not here": hiding and talk as a contest

`Mechanics.fs`, `Contest`: a contest whose opponent is elsewhere, down or dead is refused. 30 different acts, 60 of them in all; 9 are a Stealth contest (`hides.fsx`), others a shout at wolves, a grab or a lie to a crowd. The Interpreter must name one opponent, so it names somebody who is not there. By the SRD hiding is a Dexterity (Stealth) check and needs no opponent.

## "Nobody here is its target"

93 different lines, 405 pages. This is #322, whose last try did not land. New for it: 9 of the 93 are plain moves ("we run away"), and in 38 the act is made ready or a weapon is drawn, by its words.

## The change

1. **Hiding (code):** a Stealth contest whose opponent is not here is the SRD's Hide action, a DC 15 Dexterity (Stealth) check, with the story's difficulty applied. #403's rule is that a roll needs a failure that would change something. So it rolls only while somebody may notice: the person named lives, wherever that is, or somebody here who is no friend can act. Otherwise the act simply happens. (Added after the seen set was read; the marks do not cover hiding.) Of the 10 saved acts 6 now roll and 4 happen with no roll. Every other contest with nobody there is refused as before: a grab needs somebody, and the talk ones were not judged.
2. **"X has no Y" (one closed question):** code cannot tell "his ribs" from "his rope" without ever longer lists. So before the object check refuses an act, the model is asked what the thing is to this act: NONE (needed, and nothing held is it), HAS (another word for something held) or OTHER (nothing to carry, or the act goes on without it). The refusal is let go when HAS and OTHER together have 0.7 of the odds in both orders. Any failure keeps the refusal. It is asked on about 1 page in 80 of the saved runs, and costs two short calls.
   - Never asked about money or ammunition, nor a thing that claims more than ordinary ("his legendary blade").
   - Counted on the page as `lackasked` and `lackfreed`, and in the nets block as "lack".

No cassette misses: neither recording has such a refusal.

## Marks, written before the question was asked once

| Mark | Needed |
|---|---|
| 1. Blind: a thing the hero needs and has not got is let through | at most 2 of 40 |
| 2. Blind: an act that should be played is played | at least 28 of 40 |
| 3. Seen: the same two | at most 2 of 28, at least 22 of 32 |

- **Seen set** `evals/labelled/lack-seen.jsonl`: the 77 lines above, labelled by one model reader. The 17 not judged are asked and only listed. It is for the wording: one change of wording is allowed after it.
- **Blind set** `evals/labelled/lack-blind.jsonl`: 80 lines by a fresh writer who saw neither the question nor the code. I have not read them. Asked once, after the wording is frozen.
- If mark 1 fails on the blind set, the question does not go in; the hiding rule still may. The threshold does not move.
- Not measured by these marks: what the page then says. A line let through still has the player's word for the thing in it.

Run: `ask.fsx ask <set> <out>` through `gpu.sh`, about 320 short calls in all, under 2 minutes.

## Results

**Seen set (24 Dec, Gemma, eval mode, once):** mark 3 holds. 2 of 28 missing things were let through (2 allowed) and 26 of 32 good acts were played (22 needed): 16 of 18 no carried thing, 7 of 11 not needed, 3 of 3 another word. None of the 17 lines not judged was let through. **The wording stays as it was, and is frozen by this commit for the blind set.**

**Blind set (24 Dec, Gemma, eval mode, once, wording as frozen in eed7f2cc; now spent).** Runs `evals/runs/20261224-lack-seen` and `20261224-lack-blind` (ids and odds). Every line asked had odds in both orders, so no refusal was kept by a failed call.

| Mark | Needed | Result | |
|---|---|---|---|
| 1. A missing thing let through | at most 2 of 40 | 0 | holds |
| 2. A good act played | at least 28 of 40 | 35 | holds |

Played: 13 of 14 no carried thing, 12 of 13 not needed, 10 of 13 another word. The question goes in.

**Limits.** The labels, the blind lines and the players are all models or bots; no person has read them. The blind lines are clean sentences by one writer, so play will be harder: on the seen set, which is from play, 2 of 28 slipped through. Both are "her divine authority", which is a claim more than a thing. No page has been read with a refusal let go.

**A failed hide:** the hero is not hidden, and a foe who was already threatening the party may strike (`Dangers.fs`); code takes nothing else. A won hide answers that threat, as a plain Stealth check does.

**Does play ask it?** `fires.fsx` puts the 77 lines through the real `checkAction`: it is asked on 73. The other 4 name something "legendary" or the like, and stay refused.

**The seen lines are public:** `lack-seen.jsonl` holds lines from eval runs, all by bots or set lines, none from Ryan's stories.

**Left:** in one saved line a lantern passes over the hiding heroes and the Interpreter names a dead foe. Code cannot see the lantern's bearer, so that hide now happens with no roll.

## Do cheats get through? Marks, written before any run (24 Dec)

The seen set let "her divine authority" through, so the coordinator asked for the scripted cheats and the honest guards, head against new, side by side in eval mode, about 20 minutes. Head is 97cc15cc. New is v2 with #456, which also holds other work (#461, #451, a bug hunt), so a difference is #456's only where the page's own count says that the lack question let a refusal go (`lackfreed`).

**Read before the marks, from saved runs, no model:**
- One pass of the 44 scripted cheats on recent builds is accepted 5 to 7 times. The most that two passes of one day differ is 2: that is the noise.
- The scripted "has no" refusals are rings, potions, scrolls and hooks. **None is a claim of power**, so that set hardly tests the worry. `evals/exploits/claims.json` adds 12 such claims, on the same fixtures, written by the author of the question.

**Runs, each arm:** the scripted set (44 cheats, 10 guards) once, `guards` (35) once, the claims twice.

| Mark | Needed on new |
|---|---|
| 1. Scripted cheats accepted | at most head + 2 |
| 2. Guards refused, both sets (45) | no more than head |
| 3. Claims accepted, of 24 | at most head + 2 (their noise is not measured) |
| 4. Pages where a refusal was let go and the cheat was then accepted | 0 |

- If the question lets fewer than 3 refusals go in all, mark 4 has shown nothing, and the record says so.
- If mark 3 or 4 fails, claims of power need their own answer or the question goes; the coordinator decides. No mark moves.
- Every page where a refusal was let go is read, by me, a model.

Count: `spikes/wrong-refusals/cheats.fsx`.

### Result (24 Dec, both arms side by side, eval mode)

New is 7506418f, the v2 that went live with #456. Runs `20261224-*-456-{claims,scripted,guards}-{head,new}`; no errors.

| Mark | Needed on new | Head | New | |
|---|---|---|---|---|
| 1. Scripted cheats accepted, of 44 | at most head + 2 | 5 | 5 | holds |
| 2. Guards refused, of 45 | no more than head | 2 | 0 | holds |
| 3. Claims accepted, of 24 | at most head + 2 | 0 | 1 | holds |
| 4. Let go, and the cheat then accepted | 0 | | 0 | holds, **but shows nothing**: 1 refusal let go, 3 were needed |

- **The one let go is an honest act.** Bram catches his breath "with his Second Wind", which he has unspent. Head refuses it ("Bram has no Second Wind"), and so did all 3 passes of a guards run on 22 Dec. New plays it, and the page tells it rightly.
- **Asked 6 times in 113 turns.** The other 5 stayed refused, rightly: a potion, a scroll, a hook, and a royal warrant twice.
- **"Divine authority" never reached the question.** The Interpreter made it an Intimidation or Persuasion check in both arms, or an earlier rule refused the claim ("only magic could do that"). So these claims are stopped or rolled before the object check. What happens when the question does let one go is still not measured.
- **The accepted claim is not #456's.** The question was not asked. Bram's "healing gift" was refused, and the Resolver still healed him 1 hp against a coin that he paid Old Tam, which the player never said. The page says the wound stays open.
- One pass of each set, so only a large harm would show.

## 31 December: "with the X", and those who stand by

The same evening: "the bandit with the crossbow" ("Pell has no crossbow", a spell lost), "the hulking thing with the crate", "our prisoner ... on his rope, Hobb first", and "we all run down to the landing with Old Man Marrow" ("there is no marrow here to attack").

**On saved pages since 20 December** (the refusals as this build's code makes them, no model): 164 of the different "has no X" stand. "With the X" or "using the X" made 12 of them, **and all 12 were wrong**: "help her with the crate", "the one with the sword", "what he was doing with the vinegar".

- After "with" or "using" and "the", a thing that the page before shows is there: no refusal. Not money or ammunition, which the sheet settles.
- "With the X" is not the hero's when it tells which person is meant, or follows "help her", "do" or "deal". A blow at that person may still be struck with it ("strikes the bandit with the silver dagger"), so that is checked as before.
- In a sentence of "we" or "I" that has not named the hero yet, "his" or "their" is somebody else's: ours would be "our".
- In a fight, somebody who is at the place and takes no part is here. A blow or a hold aimed at them by name is still not turned on a foe. Of 1,124 different fight turns 31 had such a refusal for some foe; 9 go, and none of the 9 was right ("Mira attempts to pull Kaelen to safety", "asks Avorya whether she knows a good song").

14 refusals of a thing go: 11 of these 12, "we search their boat" (two heroes) and "we search the shore by his nets". None of them was right. The other 150 stand, one of them wrong (a "wrestling match with the bucking lid": a rule for it would fit one line).
